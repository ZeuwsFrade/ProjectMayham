using ProjectMayham.Localization;
using ProjectMayham.Interaction;
using ProjectMayham.Items;
using TMPro;
using UnityEngine;

namespace ProjectMayham.UI
{
    /// <summary>
    /// Shows "[E] ..." above the hotbar for the object the player is standing next to, the progress of an action
    /// that needs the key to be held and the reason why a climb did not start.
    /// </summary>
    public class InteractPrompt : MonoBehaviour
    {
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private TMP_Text label;
        [SerializeField] private string fullMessage = "Нет места в инвентаре";
        [SerializeField] private string tooHeavyMessage = "Слишком тяжело";

        private PlayerClimber climber;
        private string shown;

        private void Start()
        {
            if (interactor != null) climber = interactor.GetComponent<PlayerClimber>();
            OfficeTheme.Type(label, true);
            if (label != null)
            {
                label.color = OfficeTheme.Text;
                label.richText = true;
                label.raycastTarget = false;
            }
        }

        private void Update()
        {
            string text = BuildText();
            if (label == null || text == shown) return;
            shown = text;
            if (string.IsNullOrEmpty(text))
                label.text = string.Empty;
            else if (text.StartsWith("[E] "))
                label.text = "<mark=#56738C padding=\"7,7,5,5\"> E </mark>  " + Badge(text.Substring(4));
            else
                label.text = Badge(text);
        }

        private static string Badge(string text) => $"<mark=#1C2633F6 padding=\"9,9,5,5\">{text}</mark>";

        private string BuildText()
        {
            if (interactor == null) return string.Empty;
            if (climber != null && climber.Message.Length > 0) return GameText.Translate(climber.Message);

            var hold = interactor.HoldTarget;
            if (hold != null) return $"{GameText.Translate(hold.HoldLabel)}… {Mathf.RoundToInt(interactor.HoldProgress * 100f)}%";

            var current = interactor.Current;
            if (current == null) return string.Empty;

            string text = interactor.CurrentUsable ? $"[E] {GameText.Translate(current.Prompt)}" : BlockedMessage(current);
            if (current is IPromptHints hints && !string.IsNullOrEmpty(hints.Hints))
                text = string.IsNullOrEmpty(text) ? GameText.Translate(hints.Hints) : $"{text} · {GameText.Translate(hints.Hints)}";
            return text;
        }

        private string BlockedMessage(IInteractable current)
        {
            if (!(current is ItemPickup pickup)) return string.Empty;

            if (interactor.TryGetComponent<Inventory>(out var inventory)
                && inventory.HasRoomFor(pickup.Item) && !inventory.FitsByWeight(pickup.Item))
            {
                return GameText.Translate(tooHeavyMessage);
            }
            return GameText.Translate(fullMessage);
        }
    }
}
