using UnityEngine;
using UnityEngine.UI;

namespace ProjectMayham.UI
{
    internal sealed class TubeTelevision : MonoBehaviour
    {
        private const float ChannelTime = 5.4f;
        private const float InterferenceTime = 0.38f;
        private const int NoiseFrames = 5;

        private readonly Texture2D[] channels = new Texture2D[3];
        private RawImage screen;
        private RawImage interference;
        private Texture2D noiseTexture;
        private int channel;
        private float time;

        internal void Build()
        {
            var frame = MainMenuPresentation.LoadArt("TelevisionFrame");
            for (int i = 0; i < channels.Length; i++)
                channels[i] = MainMenuPresentation.LoadArt("TelevisionPortrait" + (i + 1));

            var chassis = UIKit.Rect("Television", transform);
            var aspect = chassis.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectRatio = 384f / 280f;
            aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

            screen = MainMenuPresentation.Picture(chassis, "CathodeRayScreen", channels[0]);
            PlaceOnGlass(screen.rectTransform);
            noiseTexture = CreateNoise();
            interference = MainMenuPresentation.Picture(chassis, "SignalInterference", noiseTexture);
            PlaceOnGlass(interference.rectTransform);
            interference.enabled = false;
            MainMenuPresentation.Picture(chassis, "PixelCabinet", frame);
        }

        private static void PlaceOnGlass(RectTransform rect)
        {
            // Slight overlap beneath the cabinet keeps the rounded glass edge clean.
            MainMenuPresentation.Anchor(rect, 27f / 384f, 51f / 280f, 309f / 384f, 253f / 280f);
        }

        private void Update()
        {
            time += Time.unscaledDeltaTime;
            if (time >= ChannelTime)
            {
                channel = (channel + 1) % channels.Length;
                time = Mathf.Repeat(time, ChannelTime);
            }

            float progress = Mathf.InverseLerp(ChannelTime - InterferenceTime, ChannelTime, time);
            bool switching = progress > 0f;
            interference.enabled = switching;
            int visibleChannel = switching && progress >= 0.43f ? (channel + 1) % channels.Length : channel;
            screen.texture = channels[visibleChannel];
            if (!switching)
            {
                screen.uvRect = new Rect(0f, 0f, 1f, 1f);
                return;
            }

            float envelope = Mathf.Sin(progress * Mathf.PI);
            float frame = Mathf.Min(Mathf.Floor(progress * NoiseFrames), NoiseFrames - 1);
            float drift = (frame % 2f == 0f ? 1f : -1f) * envelope * 0.054f;
            screen.uvRect = new Rect(0.04f + drift, 0.02f * envelope, 0.92f, 1f);
            interference.uvRect = new Rect(0f, frame / NoiseFrames, 1f, 1f / NoiseFrames);
            interference.color = new Color(1f, 1f, 1f, envelope * 0.88f);
        }

        private static Texture2D CreateNoise()
        {
            const int width = 112;
            const int height = 80;
            var texture = new Texture2D(width, height * NoiseFrames, TextureFormat.RGBA32, false)
            {
                name = "Analog signal interference",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[width * height * NoiseFrames];
            var random = new System.Random(179);
            for (int frame = 0; frame < NoiseFrames; frame++)
            for (int y = 0; y < height; y++)
            {
                int roll = Mathf.Abs(y - (12 + frame * 14));
                for (int x = 0; x < width; x++)
                {
                    int signal = random.Next(32, 173);
                    if (roll < 4) signal = random.Next(72, 173);
                    byte opacity = (byte)(roll < 4 ? 235 : y % 3 == 0 ? 140 : 72);
                    pixels[x + (frame * height + y) * width] =
                        new Color32((byte)(signal * 0.82f), (byte)signal, (byte)(signal + 9), opacity);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnDestroy()
        {
            if (noiseTexture != null) Destroy(noiseTexture);
        }
    }
}
