using System;
using ProjectMayham.Core;
using ProjectMayham.Localization;
using ProjectMayham.Player;
using ProjectMayham.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace ProjectMayham.UI
{
    internal sealed class ReactionWindow : ModalWindow
    {
        private const float SweepSeconds = 1.65f;
        private const float ResultSeconds = 0.55f;
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);

        private GameObject actor;
        private MonoBehaviour target;
        private PlayerController controller;
        private PlayerStats stats;
        private Action complete;
        private Action onMiss;
        private bool circular;
        private bool moveReleased;
        private float duration;
        private float progress;
        private float untilCheck;
        private float sweep;
        private float feedback;
        private float greatStart;
        private float goodStart;
        private int checkFrame;
        private bool checking;
        private bool hasChecked;

        private TMP_Text title;
        private TMP_Text status;
        private RectTransform fill;
        private ReactionTrack track;
        private UnityEngine.UI.Button stop;

        protected override int SortingOrder => 210;
        protected override bool PausesGame => false;

        public static void Begin(GameObject actor, MonoBehaviour target, float seconds, bool circular,
            Action complete, Action onMiss = null)
        {
            if (actor == null || target == null || ModalState.IsOpen) return;

            var window = Get<ReactionWindow>();
            window.controller = actor.GetComponent<PlayerController>();
            window.stats = actor.GetComponent<PlayerStats>();
            if ((window.controller != null && window.controller.MovementLocked)
                || (window.stats != null && window.stats.IsDead)) return;

            window.actor = actor;
            window.target = target;
            window.circular = circular;
            window.complete = complete;
            window.onMiss = onMiss;
            window.duration = Mathf.Max(0.5f, seconds);
            window.progress = 0f;
            window.untilCheck = window.duration * Random.Range(0.24f, 0.44f);
            window.feedback = 0f;
            window.checking = false;
            window.hasChecked = false;
            window.moveReleased = false;
            window.Show();
        }

        protected override void Build(Canvas canvas)
        {
            var surface = UIKit.Panel(canvas.transform, "ReactionPanel", UIKit.PanelColor);
            OfficeTheme.Frame(surface, OfficeTheme.Panel);
            var panel = surface.rectTransform;
            UIKit.Place(panel, Center, new Vector2(0f, -208f), new Vector2(442f, 386f));

            title = AddLabel(panel, "Title", 29f, new Vector2(0f, 165f));
            OfficeTheme.Header(panel, 55f, title);
            var progressBar = UIKit.Panel(panel, "Progress", OfficeTheme.Ink).rectTransform;
            UIKit.Place(progressBar, Center, new Vector2(0f, 125f), new Vector2(378f, 8f));
            fill = UIKit.Panel(progressBar, "Fill", UIKit.Accent).rectTransform;
            UIKit.Stretch(fill);

            track = UIKit.Rect("ReactionTrack", panel).gameObject.AddComponent<ReactionTrack>();
            track.raycastTarget = false;
            status = AddLabel(panel, "Status", 22f, new Vector2(0f, -90f));
            stop = UIKit.MakeButton(panel, "Пробел · Стоп", StopPointer, 21f);
            // The button is clicked by a pointer. Space is handled by the reaction window.
            stop.navigation = new Navigation { mode = Navigation.Mode.None };
            UIKit.Place((RectTransform)stop.transform, Center, new Vector2(0f, -131f), new Vector2(205f, 37f));
            var cancel = UIKit.MakeButton(panel, "Esc · Отмена", Close, 18f);
            cancel.navigation = new Navigation { mode = Navigation.Mode.None };
            UIKit.Place((RectTransform)cancel.transform, Center, new Vector2(0f, -170f), new Vector2(190f, 30f));
        }

        private static TMP_Text AddLabel(Transform parent, string name, float size, Vector2 position)
        {
            var label = UIKit.Label(parent, string.Empty, size, TextAlignmentOptions.Center);
            label.gameObject.name = name;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Place(label.rectTransform, Center, position, new Vector2(418f, Mathf.Max(36f, size * 1.52f)));
            return label;
        }

        protected override void OnOpened()
        {
            title.text = GameText.Translate(circular ? "Вскрытие замка" : "Справляю нужду");
            UIKit.Place(track.rectTransform, Center, new Vector2(0f, 18f),
                circular ? new Vector2(198f, 198f) : new Vector2(372f, 74f));
            track.gameObject.SetActive(false);
            stop.interactable = false;
            UpdateProgress();
            ShowWaiting();

            if (actor.TryGetComponent<Rigidbody2D>(out var body)) body.linearVelocity = Vector2.zero;
            if (controller != null)
            {
                controller.MovementLocked = true;
                var origin = (Vector2)actor.transform.position;
                var point = (Vector2)target.transform.position;
                controller.LookAt = origin + Delta(origin, point);
            }

            if (stats == null) return;
            stats.Damaged += OnDamaged;
            stats.Died += Close;
        }

        protected override void OnClosed()
        {
            if (controller != null)
            {
                controller.MovementLocked = false;
                controller.LookAt = null;
            }

            if (stats != null)
            {
                stats.Damaged -= OnDamaged;
                stats.Died -= Close;
            }

            actor = null;
            target = null;
            controller = null;
            stats = null;
            complete = null;
            onMiss = null;
        }

        protected override void Update()
        {
            base.Update();
            if (!IsOpen) return;
            if (actor == null || !actor.activeInHierarchy || target == null || !target.isActiveAndEnabled
                || Delta(actor.transform.position, target.transform.position).sqrMagnitude > 6.25f)
            {
                Close();
                return;
            }

            if (controller == null || controller.MoveInput.sqrMagnitude < 0.01f) moveReleased = true;
            else if (moveReleased)
            {
                Close();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            progress = Mathf.Min(1f, progress + dt / duration);

            if (checking)
            {
                if (Keyboard.current?.spaceKey.wasPressedThisFrame == true) StopPointer();
                if (checking)
                {
                    sweep = Mathf.Min(1f, sweep + dt / SweepSeconds);
                    track.SetPosition(sweep);
                    if (sweep >= 1f) Resolve(false);
                }
            }
            else if (feedback > 0f)
            {
                feedback -= dt;
                if (feedback <= 0f)
                {
                    track.gameObject.SetActive(false);
                    ShowWaiting();
                }
            }
            else if (!hasChecked || progress < 1f)
            {
                untilCheck -= dt;
                if (untilCheck <= 0f) StartCheck();
            }

            UpdateProgress();
            if (progress < 1f || !hasChecked || checking || feedback > 0f) return;
            var finish = complete;
            Close();
            finish?.Invoke();
        }

        private void StartCheck()
        {
            // Randomize both zones without overlap. Either the green or the orange zone can come first.
            float first = Random.Range(0.11f, 0.37f);
            float second = Random.Range(0.55f, 0.77f);
            bool greatFirst = Random.value < 0.5f;
            greatStart = greatFirst ? first : second;
            goodStart = greatFirst ? second : first;
            sweep = 0f;
            checkFrame = Time.frameCount;
            checking = true;
            hasChecked = true;
            track.SetTrack(circular, greatStart, goodStart);
            track.SetPosition(sweep);
            track.gameObject.SetActive(true);
            status.text = GameText.Translate("Остановите указатель в цветной зоне");
            status.color = Color.white;
            stop.interactable = true;
        }

        private void StopPointer()
        {
            if (checking && checkFrame != Time.frameCount && Time.deltaTime > 0f) Resolve(true);
        }

        private void Resolve(bool pressed)
        {
            checking = false;
            feedback = ResultSeconds;
            untilCheck = circular ? Random.Range(1.05f, 2.15f) : float.PositiveInfinity;
            stop.interactable = false;

            if (pressed && sweep >= greatStart && sweep <= greatStart + ReactionTrack.GreatWidth)
            {
                progress = Mathf.Min(1f, progress + 0.18f);
                SetStatus("Полный успех", ReactionTrack.GreatColor);
            }
            else if (pressed && sweep >= goodStart && sweep <= goodStart + ReactionTrack.GoodWidth)
            {
                SetStatus("Успех", ReactionTrack.GoodColor);
            }
            else if (circular)
            {
                SetStatus("Чёрт! Замок громыхнул.", UIKit.Bad);
                onMiss?.Invoke();
            }
            else
            {
                progress = Mathf.Max(0f, progress - 0.22f);
                SetStatus("Провал · нужно больше времени", UIKit.Bad);
            }
        }

        private void SetStatus(string text, Color color)
        {
            status.text = GameText.Translate(text);
            status.color = color;
        }

        private void ShowWaiting() => SetStatus("Приготовьтесь нажать пробел", UIKit.Muted);
        private void UpdateProgress() => fill.anchorMax = new Vector2(progress, 1f);
        private void OnDamaged(float _) => Close();
        private static Vector2 Delta(Vector2 from, Vector2 to) =>
            WrapWorld.Active != null ? WrapWorld.Active.Delta(from, to) : to - from;
    }
}
