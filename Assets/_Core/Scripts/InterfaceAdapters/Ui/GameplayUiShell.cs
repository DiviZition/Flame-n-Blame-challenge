using Flame_n_Blame_Challenge.Domain;
using Flame_n_Blame_Challenge.UseCases;
using PrimeTween;
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// Thin shell for the launch and the result window, drawn by UI Toolkit: it shows what the flow decided,
    /// tweens the window, the edge notification and the 5..1 countdown, and forwards clicks inward. It decides
    /// nothing (D-012): the state and `GameFlow.Grade` say what to show, the shell never computes a grade and
    /// keeps no timer (D-053). No Update() (the perf budget lives in TODO.md).
    ///
    /// The hands are one `UIDocument` and the named elements of `Launch.uxml`: labels are `label.text` writes,
    /// buttons are `Button.clicked`, visibility is `style.display`. PrimeTween has no VisualElement tweens for
    /// layout, so open/close is `Tween.Custom` over `style.opacity`, `style.scale` and `style.translate` — the
    /// house pattern, with no per-frame layout writes. Hover and press feel is USS pseudo-classes (`:hover`,
    /// `:active`), not pointer handlers: UI Toolkit reports the pointer fact to the Button itself (G-042).
    ///
    /// Every panel and element use is guarded: a domain reload destroys the panel with the scene, so the shell
    /// never caches a root across a reload and never touches an element that is not there (`Q` returns null,
    /// a destroyed panel returns a null root). All tweens stop in `Dispose()` and `OnDisable()`.
    ///
    /// Restart and Exit share the flow's one load door (`RequestRestart`), which lands on Briefing: WebGL cannot
    /// quit the application (D-007), so "exit" is the briefing window, and the door is the one the house already
    /// has (D-052). The same door is what ESC presses in Paused.
    public class GameplayUiShell : MonoBehaviour
    {
        [Tooltip("The UI Toolkit document: tree = Launch.uxml, panel = FirePanelSettings, screen-space overlay."),
            SerializeField]
        private UIDocument _document;

        [Tooltip("The whole visual language. Attached to the panel root in Construct: the UXML carries only the "
            + "tree, the theme is one file (FireTheme.uss)."), SerializeField]
        private StyleSheet _theme;

        [Tooltip("The task line the window shows: what the player is asked to do. The breaks are the line "
            + "spacing: USS has no line-height in Unity 6.6, so the lines are paragraphs."), SerializeField]
        private string _taskText = "We have a fire!\nPut it out before it eats\nthe whole building!";

        [Tooltip("The headline victory shows: any grade from C up is a win (D-059)."), SerializeField]
        private string _victoryHeadline = "Victory";

        [Tooltip("The headline defeat shows: F is the band below MinScore (D-059)."), SerializeField]
        private string _defeatHeadline = "Defeat";

        [Tooltip("The line victory shows under the letter."), SerializeField]
        private string _victoryCopy = "The house is out.";

        [Tooltip("The line defeat shows under the letter."), SerializeField]
        private string _defeatCopy = "The house burned down.";

        [Tooltip("Seconds the countdown runs, 5..1, before the window opens. A UI fact: GameFlow keeps no "
            + "timer (D-053)."), SerializeField]
        private float _countdownSeconds = 5f;

        [Tooltip("Seconds the window takes to open and to close."), SerializeField]
        private float _openDuration = 0.22f;

        [Tooltip("How far the window travels as it opens, in pixels."), SerializeField]
        private float _openOffset = 34f;

        [Tooltip("How far the notification starts beyond the edge it slides in from, in pixels."), SerializeField]
        private float _edgeOffset = 460f;

        [Tooltip("Seconds one pulse of the primary button's border glow takes (0.25 to 0.45 opacity, looping)."),
            SerializeField]
        private float _pulseDuration = 2f;

        // The two highlight colours the tweens write are read as code, not as USS variables: USS owns the static
        // look (FireTheme.uss), the shell owns only the movement. Ember is the countdown's rest colour, Flash is
        // the red it pops to on every new digit.
        private static readonly Color Ember = new Color(0.906f, 0.639f, 0.247f);
        private static readonly Color Flash = new Color(0.765f, 0.227f, 0.180f);

        private GameFlow _flow;

        private VisualElement _window;
        private VisualElement _resultWindow;
        private VisualElement _notification;

        private Label _taskLabel;
        private Label _resultHeadlineLabel;
        private Label _resultGradeLabel;
        private Label _resultCopyLabel;
        private Label _notificationText;
        private Label _countdownLabel;

        private Button _startButton;
        private Button _resumeButton;
        private Button _restartButton;
        private Button _exitButton;
        private Button _resultRestartButton;
        private Button _resultExitButton;

        // One open/close pair per window: the launch window and the result window can be animating at the same
        // moment (restart from the result lands on Briefing), so they never share a tween to stop.
        private Sequence _launchOpen;
        private Sequence _launchClose;
        private Sequence _resultOpen;
        private Sequence _resultClose;
        private Sequence _reveal;
        private Sequence _countdownPop;
        private Tween _pulse;

        private int _lastCount;

        /// Composition door, the house pattern (`PlayerMotor.Construct(player)`): the shell takes the flow,
        /// subscribes to its state, and wires every button to the flow's requests. The panel is attached by
        /// `UIDocument` on enable, so `rootVisualElement` is already valid when `Bootstrapper.Start` calls this.
        /// A null panel root means there is nothing to show, and the shell keeps no half-built state.
        public void Construct(GameFlow flow)
        {
            _flow = flow;

            VisualElement root = _document == null ? null : _document.rootVisualElement;
            if (root == null)
                return;

            root.styleSheets.Add(_theme);

            _window = root.Q<VisualElement>("launch-window");
            _resultWindow = root.Q<VisualElement>("result-window");
            _notification = root.Q<VisualElement>("notification");

            _taskLabel = root.Q<Label>("task-text");
            _resultHeadlineLabel = root.Q<Label>("result-headline");
            _resultGradeLabel = root.Q<Label>("grade-letter");
            _resultCopyLabel = root.Q<Label>("result-copy");
            _notificationText = root.Q<Label>("notification-text");
            _countdownLabel = root.Q<Label>("countdown-text");

            _startButton = root.Q<Button>("start-button");
            _resumeButton = root.Q<Button>("resume-button");
            _restartButton = root.Q<Button>("restart-button");
            _exitButton = root.Q<Button>("exit-button");
            _resultRestartButton = root.Q<Button>("result-restart-button");
            _resultExitButton = root.Q<Button>("result-exit-button");

            if (_window == null)
                return;

            Write(_taskLabel, _taskText);

            Wire(_startButton, flow.RequestStart);
            Wire(_resumeButton, flow.RequestResume);
            Wire(_restartButton, flow.RequestRestart);
            Wire(_exitButton, flow.RequestRestart);
            Wire(_resultRestartButton, flow.RequestRestart);
            Wire(_resultExitButton, flow.RequestRestart);

            flow.StateChanged += OnStateChanged;

            Pulse(_startButton);
            Pulse(_resultRestartButton);

            // The flow is born in Briefing, so the window opens once here and never re-plays the state.
            Show(flow.State);
        }

        public void Dispose()
        {
            UnsubscribeFromFlow();
            StopAllTweens();
        }

        private void OnDisable()
        {
            UnsubscribeFromFlow();
            StopAllTweens();
        }

        private void UnsubscribeFromFlow()
        {
            if (_flow == null)
                return;

            _flow.StateChanged -= OnStateChanged;
            _flow = null;
        }

        private void StopAllTweens()
        {
            _launchOpen.Stop();
            _launchClose.Stop();
            _resultOpen.Stop();
            _resultClose.Stop();
            _reveal.Stop();
            _countdownPop.Stop();
            _pulse.Stop();
        }

        private void OnStateChanged(GameFlowState state)
        {
            // Stopping the reveal is what makes a restart mid-countdown safe: the countdown is a tween the shell
            // owns, and the window it was going to open is no longer the window this state shows.
            _reveal.Stop();
            _countdownPop.Stop();

            if (state == GameFlowState.Result)
            {
                Reveal();
                return;
            }

            CloseResult();
            HideWindow(_notification);

            if (state == GameFlowState.Playing)
                Hide();
            else
                Show(state);
        }

        private void Show(GameFlowState state)
        {
            _launchClose.Stop();

            SetDisplay(_startButton, state == GameFlowState.Briefing);
            SetDisplay(_resumeButton, state == GameFlowState.Paused);
            SetDisplay(_restartButton, state == GameFlowState.Paused);
            SetDisplay(_exitButton, state == GameFlowState.Paused);

            _launchOpen = Open(_window, new Vector2(0f, _openOffset));
        }

        private void Hide()
        {
            _launchOpen.Stop();
            _launchClose = Close(_window, new Vector2(0f, _openOffset), () => HideWindow(_window));
        }

        /// The reveal the Result state plays: the headline at the edge of the screen, then 5..1, then the window.
        /// The countdown is a PrimeTween sequence driven by an `onUpdate` writer, so the shell has no Update()
        /// (D-004) and the flow keeps no timer (D-053). The number is written only when it changes — five string
        /// writes for the whole countdown, not one per frame.
        private void Reveal()
        {
            bool victory = _flow.Grade != ScoreGrade.F;

            Write(_notificationText, victory ? _victoryHeadline : _defeatHeadline);
            Write(_resultHeadlineLabel, victory ? _victoryHeadline : _defeatHeadline);
            Write(_resultCopyLabel, victory ? _victoryCopy : _defeatCopy);
            Write(_resultGradeLabel, _flow.Grade.ToString());

            if (_resultHeadlineLabel != null)
                _resultHeadlineLabel.style.color = victory ? Ember : Flash;

            _lastCount = 0;
            SetCountdown(_countdownSeconds);

            _reveal = Sequence.Create()
                .Group(Open(_notification, new Vector2(_edgeOffset, 0f)))
                .Chain(Tween.Custom(_countdownSeconds, 0.001f, _countdownSeconds, SetCountdown, Ease.Linear))
                .ChainCallback(() => HideWindow(_notification))
                .ChainCallback(OpenResult);
        }

        private void SetCountdown(float value)
        {
            if (_countdownLabel == null)
                return;

            int shown = Mathf.CeilToInt(value);
            if (shown == _lastCount)
                return;

            _lastCount = shown;
            _countdownLabel.text = shown.ToString();

            // The digit pops and flashes red on every change: one pop per digit, not per frame (D-004).
            _countdownLabel.style.color = Flash;
            _countdownPop.Stop();
            _countdownPop = Sequence.Create()
                .Group(Tween.Custom(1.15f, 1f, 0.16f, v => SetScale(_countdownLabel, v), Ease.OutQuad))
                .Group(Tween.Color(_countdownLabel, Ember, 0.3f, Ease.OutQuad));
        }

        private void OpenResult()
        {
            _resultClose.Stop();

            // The pair is centered by the row's own flex layout, so the shell only says which buttons are there.
            SetDisplay(_resultRestartButton, true);
            SetDisplay(_resultExitButton, true);

            _resultOpen = Open(_resultWindow, new Vector2(0f, _openOffset));
        }

        private void CloseResult()
        {
            SetDisplay(_resultRestartButton, false);
            SetDisplay(_resultExitButton, false);

            if (_resultWindow == null || _resultWindow.style.display.value == DisplayStyle.None)
                return;

            _resultClose = Close(_resultWindow, new Vector2(0f, _openOffset), () => HideWindow(_resultWindow));
        }

        /// One open for any window: the same three writes — opacity, scale and the travel. USS leaves every
        /// window at opacity 0 and the closed translate, so the open tween writes exactly the rest state.
        private Sequence Open(VisualElement window, Vector2 closed)
        {
            if (window == null)
                return Sequence.Create();

            window.style.display = DisplayStyle.Flex;

            return Sequence.Create()
                .Group(Tween.Custom(0f, 1f, _openDuration, v => window.style.opacity = v, Ease.OutQuad))
                .Group(Tween.Custom(0.92f, 1f, _openDuration, v => SetScale(window, v), Ease.OutQuad))
                .Group(Tween.Custom(closed, Vector2.zero, _openDuration,
                    v => SetTranslate(window, v.x, v.y), Ease.OutQuad));
        }

        private Sequence Close(VisualElement window, Vector2 closed, Action onClosed)
        {
            if (window == null)
            {
                onClosed();
                return Sequence.Create();
            }

            return Sequence.Create()
                .Group(Tween.Custom(1f, 0f, _openDuration, v => window.style.opacity = v, Ease.InQuad))
                .Group(Tween.Custom(1f, 0.92f, _openDuration, v => SetScale(window, v), Ease.InQuad))
                .Group(Tween.Custom(Vector2.zero, closed, _openDuration,
                    v => SetTranslate(window, v.x, v.y), Ease.InQuad))
                .ChainCallback(onClosed);
        }

        private static void HideWindow(VisualElement window)
        {
            if (window == null)
                return;

            window.style.display = DisplayStyle.None;
            window.style.opacity = 0f;
        }

        /// The ember pulse on a primary button's border: the only cheap colour loop the design asks for, one
        /// `Tween.Custom` writing `border-color` on one element, never a layout property.
        private void Pulse(Button button)
        {
            if (button == null)
                return;

            _pulse = Tween.Custom(new Color(0.55f, 0.16f, 0.13f, 0.25f), new Color(0.906f, 0.639f, 0.247f, 0.45f),
                _pulseDuration, c => SetBorderColor(button, c), Ease.InOutQuad, cycles: -1, cycleMode: CycleMode.Yoyo);
        }

        private static void SetScale(VisualElement e, float v)
        {
            if (e == null)
                return;

            e.style.scale = new StyleScale(new Scale(new Vector2(v, v)));
        }

        private static void SetTranslate(VisualElement e, float x, float y)
        {
            if (e == null)
                return;

            e.style.translate = new StyleTranslate(new Translate(new Length(x), new Length(y)));
        }

        private static void SetBorderColor(VisualElement e, Color c)
        {
            if (e == null)
                return;

            e.style.borderTopColor = c;
            e.style.borderBottomColor = c;
            e.style.borderLeftColor = c;
            e.style.borderRightColor = c;
        }

        private static void SetDisplay(VisualElement e, bool visible)
        {
            if (e == null)
                return;

            e.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static void Write(Label label, string text)
        {
            if (label == null)
                return;

            label.text = text;
        }

        private static void Wire(Button button, Action request)
        {
            if (button == null)
                return;

            button.clicked += request;
        }
    }
}
