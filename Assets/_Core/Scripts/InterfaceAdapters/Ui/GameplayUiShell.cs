using Flame_n_Blame_Challenge.Domain;
using Flame_n_Blame_Challenge.UseCases;
using PrimeTween;
using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// Thin shell for the launch and the result window: it shows what the flow decided, tweens the window, the
    /// edge notification and the 5..1 countdown, and forwards clicks inward. It decides nothing (D-012): the
    /// state and `GameFlow.Grade` say what to show, the shell never computes a grade and keeps no timer (D-053).
    /// No Update() (the perf budget lives in TODO.md). Button feel is a separate shell on each button
    /// (`UiButtonFeel`) — uGUI gives the pointer fact to the Button itself, not to a handler further up (G-042).
    ///
    /// Restart and Exit share the flow's one load door (`RequestRestart`), which lands on Briefing: WebGL cannot
    /// quit the application (D-007), so "exit" is the briefing window, and the door is the one the house already
    /// has (D-052). The same door is what ESC presses in Paused.
    public class GameplayUiShell : MonoBehaviour
    {
        [Tooltip("The paper window. Shown in Briefing and Paused, hidden in Playing."), SerializeField]
        private GameObject _window;

        [Tooltip("The window's alpha channel: the open and close tweens write it."), SerializeField]
        private CanvasGroup _panel;

        [Tooltip("The task line the window shows."), SerializeField]
        private TextMeshProUGUI _windowText;

        [Tooltip("Starts the game. Active in Briefing."), SerializeField]
        private Button _startButton;

        [Tooltip("Resumes the frozen run. Active in Paused."), SerializeField]
        private Button _resumeButton;

        [Tooltip("Restarts the run through the load door. Active in Paused."), SerializeField]
        private Button _restartButton;

        [Tooltip("Back to Briefing through the same load door — WebGL cannot quit (D-007). Active in Paused."),
            SerializeField]
        private Button _exitButton;

        [Tooltip("The result window. Shown after the countdown, for victory and defeat alike (D-059)."),
            SerializeField]
        private GameObject _resultWindow;

        [Tooltip("The result window's alpha channel."), SerializeField]
        private CanvasGroup _resultPanel;

        [Tooltip("Victory or Defeat, read from the flow's grade."), SerializeField]
        private TextMeshProUGUI _resultHeadline;

        [Tooltip("The grade letter, read from the flow's grade."), SerializeField]
        private TextMeshProUGUI _resultGrade;

        [Tooltip("The copy line under the letter."), SerializeField]
        private TextMeshProUGUI _resultCopy;

        [Tooltip("Restart through the load door."), SerializeField]
        private Button _resultRestartButton;

        [Tooltip("Back to Briefing: the same door as Restart, because WebGL cannot quit (D-007)."), SerializeField]
        private Button _resultExitButton;

        [Tooltip("The headline shown at the edge of the screen with the countdown, before the window opens."),
            SerializeField]
        private GameObject _notification;

        [Tooltip("The notification's alpha channel."), SerializeField]
        private CanvasGroup _notificationPanel;

        [Tooltip("Victory or Defeat on the edge."), SerializeField]
        private TextMeshProUGUI _notificationText;

        [Tooltip("The 5..1 number the reveal writes."), SerializeField]
        private TextMeshProUGUI _countdownText;

        [Tooltip("The task line written on the window: what the player is asked to do."), SerializeField]
        private string _taskText;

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

        private GameFlow _flow;

        // One open/close pair per window: the launch window and the result window can be animating at the same
        // moment (restart from the result lands on Briefing), so they never share a tween to stop.
        private Sequence _launchOpen;
        private Sequence _launchClose;
        private Sequence _resultOpen;
        private Sequence _resultClose;
        private Sequence _reveal;

        private Vector3 _restPosition;
        private Vector3 _closedPosition;
        private Vector3 _resultRest;
        private Vector3 _resultClosed;
        private Vector3 _notificationRest;
        private Vector3 _notificationHidden;
        private int _lastCount;

        private void Awake()
        {
            _restPosition = _panel.transform.localPosition;
            _closedPosition = _restPosition + Vector3.down * _openOffset;

            // The rest positions are read from the authored layout, so the tweens never write a position the
            // scene does not already have.
            _resultRest = _resultPanel.transform.localPosition;
            _resultClosed = _resultRest + Vector3.down * _openOffset;

            _notificationRest = _notificationPanel.transform.localPosition;
            _notificationHidden = _notificationRest + Vector3.right * _edgeOffset;

            _windowText.text = _taskText;
        }

        /// Composition door, the house pattern (`PlayerMotor.Construct(player)`): the shell takes the flow,
        /// subscribes to its state, and wires every button to the flow's requests.
        public void Construct(GameFlow flow)
        {
            _flow = flow;

            _startButton.onClick.AddListener(flow.RequestStart);
            _resumeButton.onClick.AddListener(flow.RequestResume);
            _restartButton.onClick.AddListener(flow.RequestRestart);
            _exitButton.onClick.AddListener(flow.RequestRestart);

            _resultRestartButton.onClick.AddListener(flow.RequestRestart);
            _resultExitButton.onClick.AddListener(flow.RequestRestart);

            flow.StateChanged += OnStateChanged;

            // The flow is born in Briefing, so the window opens once here and never re-plays the state.
            Show(flow.State);
        }

        public void Dispose()
        {
            UnsubscribeFromFlow();

            _launchOpen.Stop();
            _launchClose.Stop();
            _resultOpen.Stop();
            _resultClose.Stop();
            _reveal.Stop();
        }

        private void OnDisable()
        {
            UnsubscribeFromFlow();
        }

        private void UnsubscribeFromFlow()
        {
            if (_flow == null)
                return;

            _flow.StateChanged -= OnStateChanged;
            _flow = null;
        }

        private void OnStateChanged(GameFlowState state)
        {
            // Stopping the reveal is what makes a restart mid-countdown safe: the countdown is a tween the shell
            // owns, and the window it was going to open is no longer the window this state shows.
            _reveal.Stop();

            if (state == GameFlowState.Result)
            {
                Reveal();
                return;
            }

            CloseResult();

            if (state == GameFlowState.Playing)
                Hide();
            else
                Show(state);
        }

        private void Show(GameFlowState state)
        {
            _launchClose.Stop();
            _window.SetActive(true);

            _launchOpen = Open(_panel, _restPosition, _closedPosition);

            _startButton.gameObject.SetActive(state == GameFlowState.Briefing);
            _resumeButton.gameObject.SetActive(state == GameFlowState.Paused);
            _restartButton.gameObject.SetActive(state == GameFlowState.Paused);
            _exitButton.gameObject.SetActive(state == GameFlowState.Paused);
        }

        private void Hide()
        {
            _launchOpen.Stop();
            _launchClose = Close(_panel, _restPosition, _closedPosition, () => _window.SetActive(false));
        }

        /// The same three writes for any window: alpha, scale and the travel the authored layout gives.
        private Sequence Open(CanvasGroup panel, Vector3 rest, Vector3 closed)
        {
            return Sequence.Create()
                .Group(Tween.Alpha(panel, 0f, 1f, _openDuration, Ease.OutQuad))
                .Group(Tween.Scale(panel.transform, 0.92f, 1f, _openDuration, Ease.OutQuad))
                .Group(Tween.LocalPosition(panel.transform, closed, rest, _openDuration, Ease.OutQuad));
        }

        private Sequence Close(CanvasGroup panel, Vector3 rest, Vector3 closed, Action onClosed)
        {
            return Sequence.Create()
                .Group(Tween.Alpha(panel, 1f, 0f, _openDuration, Ease.InQuad))
                .Group(Tween.Scale(panel.transform, 1f, 0.92f, _openDuration, Ease.InQuad))
                .Group(Tween.LocalPosition(panel.transform, rest, closed, _openDuration, Ease.InQuad))
                .ChainCallback(onClosed);
        }

        /// The reveal the Result state plays: the headline at the edge of the screen, then 5..1, then the window.
        /// The countdown is a PrimeTween sequence driven by an `onUpdate` writer, so the shell has no Update()
        /// (D-004) and the flow keeps no timer (D-053). The number is written only when it changes — five string
        /// writes for the whole countdown, not one per frame.
        private void Reveal()
        {
            bool victory = _flow.Grade != ScoreGrade.F;

            _notificationText.text = victory ? _victoryHeadline : _defeatHeadline;
            _resultHeadline.text = victory ? _victoryHeadline : _defeatHeadline;
            _resultCopy.text = victory ? _victoryCopy : _defeatCopy;
            _resultGrade.text = _flow.Grade.ToString();

            _notification.SetActive(true);
            _lastCount = 0;
            SetCountdown(_countdownSeconds);

            _reveal = Sequence.Create()
                .Group(Tween.Alpha(_notificationPanel, 0f, 1f, _openDuration, Ease.OutQuad))
                .Group(Tween.LocalPosition(_notificationPanel.transform, _notificationHidden,
                    _notificationRest, _openDuration, Ease.OutQuad))
                .Chain(Tween.Custom(_countdownSeconds, 0.001f, _countdownSeconds, SetCountdown, Ease.Linear))
                .ChainCallback(() => _notification.SetActive(false))
                .ChainCallback(OpenResult);
        }

        private void SetCountdown(float value)
        {
            int shown = Mathf.CeilToInt(value);
            if (shown == _lastCount)
                return;

            _lastCount = shown;
            _countdownText.text = shown.ToString();
        }

        private void OpenResult()
        {
            _resultClose.Stop();
            _resultWindow.SetActive(true);

            // The pair is centered by the row's own layout components, so the shell only says which buttons are
            // there (Task 6 of the phase).
            _resultRestartButton.gameObject.SetActive(true);
            _resultExitButton.gameObject.SetActive(true);

            _resultOpen = Open(_resultPanel, _resultRest, _resultClosed);
        }

        private void CloseResult()
        {
            _notification.SetActive(false);
            _resultRestartButton.gameObject.SetActive(false);
            _resultExitButton.gameObject.SetActive(false);

            if (_resultWindow.activeSelf == false)
                return;

            _resultClose = Close(_resultPanel, _resultRest, _resultClosed, () => _resultWindow.SetActive(false));
        }
    }
}
