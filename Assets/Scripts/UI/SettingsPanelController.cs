using System.Collections.Generic;
using System.Linq;
using ProjectMayham.Audio;
using ProjectMayham.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization.Settings;

namespace ProjectMayham.UI
{
    public class SettingsPanelController : MonoBehaviour
    {
        private const string ResolutionKey = "Settings.ResolutionIndex";

        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider effectsVolumeSlider;
        [SerializeField] private TMP_Text masterVolumeValue;
        [SerializeField] private TMP_Text musicVolumeValue;
        [SerializeField] private TMP_Text effectsVolumeValue;
        [SerializeField] private TMP_Dropdown languageDropdown;
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private Button closeButton;

        private readonly List<Resolution> _resolutions = new List<Resolution>();
        private UnityEngine.UI.Button fieldCuesButton;

        private void Awake()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(OnCloseClicked);
                BuildFieldCuesRow();
                ApplyTheme((RectTransform)closeButton.transform.parent);
            }
            if (masterVolumeSlider != null) masterVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
            if (effectsVolumeSlider != null) effectsVolumeSlider.onValueChanged.AddListener(OnEffectsVolumeChanged);
            if (languageDropdown != null) languageDropdown.onValueChanged.AddListener(OnLanguageChanged);
            if (resolutionDropdown != null) resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);
        }

        private void OnEnable()
        {
            LoadVolumeSettings();
            PopulateLanguageOptions();
            PopulateResolutionOptions();
            RefreshFieldCues();
        }

        private void BuildFieldCuesRow()
        {
            var close = (RectTransform)closeButton.transform;
            var panel = (RectTransform)close.parent;
            var layout = panel.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            const float rowHeight = 48f;
            fieldCuesButton = UIKit.MakeButton(panel, string.Empty, ToggleFieldCues, 25f);
            fieldCuesButton.gameObject.name = "FieldTextCues";
            fieldCuesButton.transform.SetSiblingIndex(close.GetSiblingIndex());
            fieldCuesButton.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = rowHeight;
            panel.sizeDelta += Vector2.up * (rowHeight + layout.spacing);
        }

        private void ApplyTheme(RectTransform panel)
        {
            if (panel.TryGetComponent<UnityEngine.UI.Image>(out var surface))
                OfficeTheme.Frame(surface, OfficeTheme.Panel);
            if (transform.Find("DimBackground") is RectTransform dim &&
                dim.TryGetComponent<UnityEngine.UI.Image>(out var dimImage))
                dimImage.color = UIKit.Dim;

            foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            {
                bool heading = label.name is "AudioHeading" or "DisplayHeading" or "SettingsTitleText";
                OfficeTheme.Type(label, heading || label.name == "Value");
                label.color = heading ? OfficeTheme.Steel : OfficeTheme.Text;
            }

            var title = panel.Find("SettingsTitleText")?.GetComponent<TMP_Text>();
            if (title != null)
                OfficeTheme.Header(panel, 90f, title);
            OfficeTheme.DressButton(closeButton);

            foreach (var image in panel.GetComponentsInChildren<UnityEngine.UI.Image>(true))
            {
                switch (image.name)
                {
                    case "Divider":
                        image.color = OfficeTheme.Edge;
                        break;
                    case "Background":
                    case "Item Background":
                        image.color = OfficeTheme.Ink;
                        break;
                    case "Template":
                        image.color = OfficeTheme.Panel;
                        break;
                    case "Fill":
                    case "Handle":
                    case "Item Checkmark":
                        image.color = OfficeTheme.Steel;
                        break;
                    case "Arrow":
                        image.enabled = false;
                        for (int step = 0; step < 3; step++)
                        {
                            var pixelRow = UIKit.Panel(image.transform, "ArrowStep", OfficeTheme.Text);
                            pixelRow.raycastTarget = false;
                            UIKit.Place(pixelRow.rectTransform, new Vector2(0.5f, 0.5f),
                                new Vector2(0f, 3f - step * 3f), new Vector2(15f - step * 5f, 3f));
                        }
                        break;
                }
            }

            foreach (var dropdown in panel.GetComponentsInChildren<TMP_Dropdown>(true))
            {
                if (dropdown.targetGraphic is not UnityEngine.UI.Image face) continue;
                face.sprite = null;
                face.type = UnityEngine.UI.Image.Type.Simple;
                face.color = Color.white;
                var colors = dropdown.colors;
                colors.normalColor = OfficeTheme.Button;
                colors.highlightedColor = colors.selectedColor = OfficeTheme.Hover;
                colors.pressedColor = OfficeTheme.Ink;
                colors.disabledColor = UIKit.ButtonDisabled;
                dropdown.colors = colors;
            }
        }

        private void ToggleFieldCues()
        {
            FieldHUD.TextCues = !FieldHUD.TextCues;
            PlayerPrefs.Save();
            RefreshFieldCues();
        }

        private void RefreshFieldCues()
        {
            if (fieldCuesButton == null) return;
            UIKit.SetButtonText(fieldCuesButton, FieldHUD.TextCues ? "Текстовые сигналы · вкл." : "Текстовые сигналы · выкл.");
        }

        private void LoadVolumeSettings()
        {
            float master = Mathf.Clamp01(PlayerPrefs.GetFloat(GameAudio.MasterVolumeKey, 1f));
            float music = Mathf.Clamp01(PlayerPrefs.GetFloat(GameAudio.MusicVolumeKey, 1f));
            float effects = Mathf.Clamp01(PlayerPrefs.GetFloat(GameAudio.EffectsVolumeKey, 1f));

            if (masterVolumeSlider != null) masterVolumeSlider.SetValueWithoutNotify(master);
            if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(music);
            if (effectsVolumeSlider != null) effectsVolumeSlider.SetValueWithoutNotify(effects);
            SetVolumeText(masterVolumeValue, master);
            SetVolumeText(musicVolumeValue, music);
            SetVolumeText(effectsVolumeValue, effects);

            AudioListener.volume = master;
        }

        private void PopulateLanguageOptions()
        {
            if (languageDropdown == null) return;

            languageDropdown.ClearOptions();
            languageDropdown.AddOptions(new List<string> { "Русский", "English" });

            var locale = LocalizationSettings.SelectedLocale;
            languageDropdown.SetValueWithoutNotify(locale?.Identifier.Code == GameText.English ? 1 : 0);
        }

        private void PopulateResolutionOptions()
        {
            if (resolutionDropdown == null) return;

            _resolutions.Clear();
            _resolutions.AddRange(Screen.resolutions
                .GroupBy(r => new { r.width, r.height })
                .Select(g => g.Last()));

            resolutionDropdown.ClearOptions();
            resolutionDropdown.AddOptions(_resolutions.Select(r => $"{r.width} x {r.height}").ToList());

            int currentIndex = _resolutions.FindIndex(r => r.width == Screen.width && r.height == Screen.height);
            if (currentIndex < 0) currentIndex = PlayerPrefs.GetInt(ResolutionKey, 0);
            currentIndex = Mathf.Clamp(currentIndex, 0, Mathf.Max(0, _resolutions.Count - 1));

            resolutionDropdown.SetValueWithoutNotify(currentIndex);
        }

        public void OnMasterVolumeChanged(float value)
        {
            AudioListener.volume = value;
            PlayerPrefs.SetFloat(GameAudio.MasterVolumeKey, value);
            SetVolumeText(masterVolumeValue, value);
        }

        public void OnMusicVolumeChanged(float value)
        {
            PlayerPrefs.SetFloat(GameAudio.MusicVolumeKey, value);
            SetVolumeText(musicVolumeValue, value);
        }

        public void OnEffectsVolumeChanged(float value)
        {
            GameAudio.SetEffectsVolume(value);
            SetVolumeText(effectsVolumeValue, value);
        }

        private static void SetVolumeText(TMP_Text label, float value)
        {
            if (label != null) label.SetText("{0}%", Mathf.RoundToInt(value * 100f));
        }

        public void OnLanguageChanged(int index)
        {
            if (index < 0 || index > 1) return;

            string code = index == 0 ? GameText.Russian : GameText.English;
            var locale = LocalizationSettings.AvailableLocales.GetLocale(code);
            if (locale == null) return;

            LocalizationSettings.SelectedLocale = locale;
            PlayerPrefs.SetString(GameText.LocalePreference, code);
            PlayerPrefs.Save();
            RefreshFieldCues();
        }

        public void OnResolutionChanged(int index)
        {
            if (index < 0 || index >= _resolutions.Count) return;

            Resolution resolution = _resolutions[index];
            Screen.SetResolution(resolution.width, resolution.height, Screen.fullScreenMode);
            PlayerPrefs.SetInt(ResolutionKey, index);
        }

        public void OnCloseClicked()
        {
            PlayerPrefs.Save();
            gameObject.SetActive(false);
        }
    }
}
