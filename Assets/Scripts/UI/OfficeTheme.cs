using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectMayham.UI
{
    internal static class OfficeTheme
    {
        internal static readonly Color32 Ink = new Color32(28, 38, 51, 255);
        internal static readonly Color32 Panel = new Color32(35, 51, 68, 255);
        internal static readonly Color32 Row = new Color32(41, 60, 80, 255);
        internal static readonly Color32 Button = new Color32(53, 75, 97, 255);
        internal static readonly Color32 Hover = new Color32(68, 94, 119, 255);
        internal static readonly Color32 Edge = new Color32(86, 115, 140, 255);
        internal static readonly Color32 Steel = new Color32(145, 180, 206, 255);
        internal static readonly Color32 Text = new Color32(213, 231, 242, 255);
        internal static readonly Color32 Muted = new Color32(167, 186, 201, 255);
        internal static readonly Color32 Amber = new Color32(230, 173, 99, 255);

        private static TMP_FontAsset mono;
        private static TMP_FontAsset sans;

        internal static void Type(TMP_Text label, bool terminal = false)
        {
            if (label == null) return;
            if (terminal && mono == null) mono = LoadFont("PlexMono");
            if (!terminal && sans == null) sans = LoadFont("PlexSans");
            var font = terminal ? mono : sans;
            if (font == null || label.font == font) return;
            label.font = font;
            label.fontSharedMaterial = font.material;
        }

        private static TMP_FontAsset LoadFont(string name)
        {
            var source = Resources.Load<Font>("Interface/" + name);
            return source != null ? TMP_FontAsset.CreateFontAsset(source) : null;
        }

        internal static void Frame(Image image, Color color, bool castsShadow = true)
        {
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = color;
            if (castsShadow)
            {
                var shadow = image.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color(0.04f, 0.07f, 0.11f, 0.8f);
                shadow.effectDistance = new Vector2(6f, -6f);
            }
            var border = image.GetComponent<Outline>();
            if (border == null) border = image.gameObject.AddComponent<Outline>();
            border.effectColor = Edge;
            border.effectDistance = new Vector2(2f, -2f);
        }

        internal static void Header(RectTransform panel, float height, TMP_Text title)
        {
            var strip = UIKit.Panel(panel, "SteelHeader", Steel);
            strip.raycastTarget = false;
            strip.rectTransform.anchorMin = new Vector2(0f, 1f);
            strip.rectTransform.anchorMax = Vector2.one;
            strip.rectTransform.offsetMin = new Vector2(0f, -height);
            strip.rectTransform.offsetMax = Vector2.zero;
            strip.transform.SetAsFirstSibling();
            if (panel.GetComponent<LayoutGroup>() != null)
                strip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Type(title, true);
            title.color = Ink;
            title.fontStyle |= FontStyles.Bold;
        }

        internal static void DressButton(UnityEngine.UI.Button button, bool primary = false)
        {
            if (button == null || button.targetGraphic is not Image image) return;
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = Color.white;

            var colors = button.colors;
            colors.normalColor = primary ? Steel : Button;
            colors.highlightedColor = primary ? Text : Hover;
            colors.selectedColor = primary ? Text : Hover;
            colors.pressedColor = primary ? new Color32(116, 154, 183, 255) : Row;
            colors.disabledColor = new Color32(47, 62, 77, 255);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.transition = Selectable.Transition.ColorTint;
            button.colors = colors;

            var label = button.GetComponentInChildren<TMP_Text>(true);
            Type(label, true);
            if (label != null) label.color = primary ? Ink : Text;

            var bevel = UIKit.Panel(image.transform, "ButtonBevel", primary ? Text : Edge);
            bevel.raycastTarget = false;
            bevel.rectTransform.anchorMin = new Vector2(0f, 1f);
            bevel.rectTransform.anchorMax = Vector2.one;
            bevel.rectTransform.offsetMin = new Vector2(1f, -2f);
            bevel.rectTransform.offsetMax = new Vector2(-1f, -1f);
            var baseEdge = UIKit.Panel(image.transform, "ButtonBase", Ink);
            baseEdge.raycastTarget = false;
            baseEdge.rectTransform.anchorMin = Vector2.zero;
            baseEdge.rectTransform.anchorMax = new Vector2(1f, 0f);
            baseEdge.rectTransform.offsetMin = Vector2.zero;
            baseEdge.rectTransform.offsetMax = new Vector2(0f, 3f);
        }
    }
}
