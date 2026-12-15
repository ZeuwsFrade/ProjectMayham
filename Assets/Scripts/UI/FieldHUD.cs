using ProjectMayham.Core;
using ProjectMayham.Localization;
using ProjectMayham.Player;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectMayham.UI
{
    internal sealed class FieldHUD : MonoBehaviour
    {
        private const string TextCuesKey = "Settings.FieldHudTextCues";

        public const float CriticalHealth = 0.30f;
        public const float WoundedHealth = 0.70f;
        public const float WornWeapon = 0.25f;
        public const float NeedWarning = 0.60f;
        public const float NeedUrgent = 0.85f;

        private PlayerStats stats;
        private PlayerNeeds needs;
        private InventoryWindow inventory;
        private UnityEngine.UI.RawImage shading;
        private Texture2D shadingTexture;
        private TMP_Text thought;
        private float hit;
        private float thoughtUntil;
        private int thoughtPriority;
        private int hungerStage;
        private int thirstStage;
        private int natureStage;
        private bool shortOfBreath;
        private bool exhausted;
        private bool severelyWounded;
        private bool textCues;

        public static bool AppliesTo(Scene scene) =>
            scene.name is SceneLoader.Raid or SceneLoader.Tutorial or "TileTest" or "CombatTest";

        public static bool TextCues
        {
            get => PlayerPrefs.GetInt(TextCuesKey, 0) != 0;
            set => PlayerPrefs.SetInt(TextCuesKey, value ? 1 : 0);
        }

        private void Start()
        {
            stats = GetComponent<PlayerStats>();
            needs = stats.Needs;
            inventory = FindFirstObjectByType<InventoryWindow>(FindObjectsInactive.Include);

            var edgeCanvas = CreateCanvas("Condition shading", -1);
            shading = UIKit.Rect("Peripheral shading", edgeCanvas.transform).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            UIKit.Stretch(shading.rectTransform);
            shading.raycastTarget = false;
            shading.texture = shadingTexture = CreateShadingTexture();
            shading.color = Color.clear;
            shading.enabled = false;

            var thoughtCanvas = CreateCanvas("Condition thoughts", 41);
            thought = UIKit.Label(thoughtCanvas.transform, string.Empty, 25f, TextAlignmentOptions.Bottom,
                new Color(0.93f, 0.90f, 0.82f));
            thought.gameObject.name = "Condition thought";
            thought.fontStyle = FontStyles.Italic;
            thought.outlineWidth = 0.18f;
            UIKit.Place(thought.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 86f), new Vector2(680f, 42f));
            thought.enabled = false;

            stats.Damaged += OnDamaged;
        }

        private Canvas CreateCanvas(string name, int sortingOrder)
        {
            var canvas = UIKit.NewCanvas(name, sortingOrder, transform);
            canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false;
            return canvas;
        }

        private void OnDestroy()
        {
            if (stats != null) stats.Damaged -= OnDamaged;
            if (shadingTexture != null) Destroy(shadingTexture);
        }

        private void OnDamaged(float amount)
        {
            if (amount > 0f) hit = Mathf.Max(hit, Mathf.Clamp(amount / stats.MaxHealth * 1.5f, 0.10f, 0.48f));
        }

        private void LateUpdate()
        {
            float now = Time.unscaledTime;
            bool visible = !stats.IsDead && !SceneLoader.IsLoading && !ModalState.IsOpen &&
                           (inventory == null || !inventory.IsOpen);
            if (visible) UpdateThoughts();

            bool showThought = visible && now < thoughtUntil;
            thought.enabled = showThought;
            if (showThought)
            {
                var color = thought.color;
                color.a = Mathf.Clamp01((thoughtUntil - now) / 0.55f);
                thought.color = color;
            }

            hit = Mathf.MoveTowards(hit, 0f, Time.unscaledDeltaTime * 0.9f);
            float wound = Mathf.InverseLerp(CriticalHealth, 0.04f, stats.HealthFraction);
            float strain = stats.IsExhausted ? 0.14f : stats.IsShortOfBreath ? 0.09f : 0f;
            float opacity = Mathf.Max(wound * 0.40f, Mathf.Max(hit, strain));
            float alpha = Mathf.MoveTowards(shading.color.a, visible ? opacity : 0f, Time.unscaledDeltaTime * 2f);
            shading.enabled = visible && alpha > 0.005f;
            shading.color = new Color(wound > 0f || hit > 0f ? 0.18f : 0.025f, 0.015f, 0.018f, alpha);
        }

        private void UpdateThoughts()
        {
            bool captions = TextCues;
            bool captionsEnabled = captions && !textCues;
            textCues = captions;

            bool low = stats.IsShortOfBreath;
            bool spent = stats.IsExhausted;
            bool wounded = stats.HealthFraction <= CriticalHealth;
            if (captions)
            {
                if (wounded && (!severelyWounded || captionsEnabled)) ShowThought("Рана серьёзная. Нужен бинт.", 3);
                if (spent && (!exhausted || captionsEnabled)) ShowThought("Мне нужно отдышаться.", 4);
                else if ((exhausted || shortOfBreath) && !low) ShowThought("Дыхание выровнялось.", 2);
                else if (low && (!shortOfBreath || captionsEnabled)) ShowThought("Дыхание сбивается.", 2);
            }
            shortOfBreath = low;
            exhausted = spent;
            severelyWounded = wounded;

            UpdateNeed(ref natureStage, needs.NatureCall, needs.NatureThreshold, "Нужно найти туалет.", "Терпеть уже тяжело.", 2);
            UpdateNeed(ref thirstStage, needs.Thirst, NeedWarning, "Во рту пересохло.", "Очень хочется пить.", 1);
            UpdateNeed(ref hungerStage, needs.Hunger, NeedWarning, "Сводит живот от голода.", "От голода слабеют ноги.", 1);
        }

        private void UpdateNeed(ref int previous, float value, float warning, string thoughtText, string urgentText, int priority)
        {
            int stage = value >= Mathf.Max(warning, NeedUrgent) ? 2 : value >= warning ? 1 : 0;
            if (stage <= previous || ShowThought(stage == 2 ? urgentText : thoughtText, priority))
                previous = stage;
        }

        private bool ShowThought(string text, int priority)
        {
            float now = Time.unscaledTime;
            if (now < thoughtUntil && priority <= thoughtPriority) return false;
            thought.text = GameText.Translate(text);
            thoughtUntil = now + 3.0f;
            thoughtPriority = priority;
            return true;
        }

        private static Texture2D CreateShadingTexture()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Peripheral shading mask",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var offset = new Vector2(x, y) * (2f / (size - 1)) - Vector2.one;
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1.10f, offset.magnitude));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * edge));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }
    }
}
