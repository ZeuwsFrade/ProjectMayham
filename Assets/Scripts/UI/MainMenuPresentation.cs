using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectMayham.UI
{
    internal static class MainMenuPresentation
    {
        internal static void Apply(Transform canvas, GameObject settings, params Button[] buttons)
        {
            var background = canvas.Find("Background");
            if (background != null)
            {
                var previous = background.GetComponent<Image>();
                if (previous != null) previous.raycastTarget = false;
                var texture = LoadArt("OfficeBackdrop");
                if (texture != null)
                {
                    var art = Picture(background, "OfficeCorridor", texture);
                    var fit = art.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectRatio = (float)texture.width / texture.height;
                    fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                }
            }

            var menu = canvas.Find("MenuPanel") as RectTransform;
            var cabinet = canvas.Find("CharacterArtPanel") as RectTransform;
            var layout = UIKit.Rect("MenuComposition", canvas);
            UIKit.Stretch(layout);
            var scaler = layout.gameObject.AddComponent<AspectRatioFitter>();
            scaler.aspectRatio = 16f / 9f;
            scaler.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            if (settings != null && settings.transform.parent == canvas)
                settings.transform.SetAsLastSibling();

            var oldTitle = canvas.Find("TitleText");
            if (oldTitle != null) oldTitle.gameObject.SetActive(false);
            DisplayLine(layout, "PROJECT", OfficeTheme.Text, 0.665f, 0.797f);
            DisplayLine(layout, "MAYHAM", OfficeTheme.Steel, 0.540f, 0.672f);

            if (menu != null)
            {
                menu.SetParent(layout, false);
                var group = menu.GetComponent<VerticalLayoutGroup>();
                if (group != null) group.enabled = false;
                var fitter = menu.GetComponent<ContentSizeFitter>();
                if (fitter != null) fitter.enabled = false;
                Anchor(menu, 0.087f, 0.188f, 0.381f, 0.506f);
                for (int i = 0; i < buttons.Length; i++)
                {
                    var button = buttons[i];
                    if (button == null) continue;
                    Anchor((RectTransform)button.transform, 0f, 0.785f - i * 0.26f, 1f, 1f - i * 0.26f);
                    OfficeTheme.DressButton(button, i == 0);
                    var label = button.GetComponentInChildren<TMP_Text>();
                    if (label == null) continue;
                    Anchor(label.rectTransform, 0.047f, 0f, 0.955f, 1f);
                    label.alignment = TextAlignmentOptions.MidlineLeft;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 11f;
                    label.fontSizeMax = 34f;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.raycastTarget = false;
                }
            }

            if (cabinet != null)
            {
                cabinet.SetParent(layout, false);
                Anchor(cabinet, 0.495f, 0.16f, 0.952f, 0.865f);
                var placeholder = cabinet.Find("PlaceholderSpriteImage");
                if (placeholder != null) placeholder.gameObject.SetActive(false);
                cabinet.gameObject.AddComponent<TubeTelevision>().Build();
            }
        }

        private static void DisplayLine(Transform parent, string text, Color color, float bottom, float top)
        {
            var title = UIKit.Label(parent, string.Empty, 118f, TextAlignmentOptions.MidlineLeft, color);
            title.name = text;
            title.text = text;
            OfficeTheme.Type(title, true);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = true;
            title.fontSizeMin = 18f;
            title.fontSizeMax = 124f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            Anchor(title.rectTransform, 0.085f, bottom, 0.468f, top);
        }

        internal static Texture2D LoadArt(string name)
        {
            var texture = Resources.Load<Texture2D>("Interface/" + name);
            if (texture != null) texture.filterMode = FilterMode.Point;
            return texture;
        }

        internal static RawImage Picture(Transform parent, string name, Texture texture)
        {
            var image = UIKit.Rect(name, parent).gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            UIKit.Stretch(image.rectTransform);
            return image;
        }

        internal static void Anchor(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom);
            rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
