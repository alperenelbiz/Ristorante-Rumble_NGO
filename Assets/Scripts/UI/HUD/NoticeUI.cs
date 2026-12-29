using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>One short line for the local player: what was bought, why something was refused, or where money went.</summary>
    public class NoticeUI : MonoBehaviour
    {
        private struct Line
        {
            public string Format;
            public int Amount; // 0 for a line without one
            public float At;

            public readonly string Text => Amount > 0 ? string.Format(Format, Amount) : Format;
        }

        public static NoticeUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text text;
        [Tooltip("How many seconds a line stays when no other one waits.")]
        [SerializeField, Min(0f)] private float duration = 2.5f;
        [Tooltip("How many seconds a line stays at least before the next one replaces it.")]
        [SerializeField, Min(0f)] private float minDuration = 1.2f;
        [Tooltip("Amounts of the same kind that come within this many seconds are added up. Lines this new also survive a phase change.")]
        [SerializeField, Min(0f)] private float togetherSeconds = 1f;
        [Tooltip("How many lines can wait. One more drops the oldest of them.")]
        [SerializeField, Min(1)] private int maxWaiting = 3;
        [Tooltip("Height above the lower screen edge at night, clear of the carried money below and the hold prompt above.")]
        [SerializeField] private float nightHeight = 150f;

        private readonly List<Line> waiting = new();
        private RectTransform panelRect;
        private float dayHeight;
        private Line shown;
        private float shownAt;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            panelRect = (RectTransform)panel.transform;
            dayHeight = panelRect.anchoredPosition.y;
            panel.SetActive(false);
        }

        private void OnEnable() => GameEvents.OnGameStateChanged += OnGameStateChanged;

        private void OnDisable() => GameEvents.OnGameStateChanged -= OnGameStateChanged;

        public void Show(string message) => Add(new Line { Format = message, At = Time.unscaledTime });

        /// <param name="format">The line with {0} for the amount. Lines with the same format are added up.</param>
        public void Show(string format, int amount) => Add(new Line { Format = format, Amount = amount, At = Time.unscaledTime });

        private void Add(Line line)
        {
            bool sameAsShown = panel.activeSelf && shown.Format == line.Format;
            int same = waiting.FindIndex(l => l.Format == line.Format);
            if (same >= 0)
            {
                line.Amount += waiting[same].Amount;
                waiting[same] = line;
            }
            else if (sameAsShown && line.Amount == 0)
            {
                if (waiting.Count == 0) Display(line); // a repeated key press must not hold up the others
            }
            else if (sameAsShown && line.At - shown.At <= togetherSeconds)
            {
                line.Amount += shown.Amount;
                Display(line);
            }
            else if (waiting.Count == 0 && CanReplace)
            {
                Display(line);
            }
            else
            {
                if (waiting.Count >= maxWaiting) waiting.RemoveAt(0);
                waiting.Add(line);
            }
        }

        private bool CanReplace => !panel.activeSelf || Time.unscaledTime - shownAt >= minDuration;

        private void Display(Line line)
        {
            shown = line;
            shownAt = Time.unscaledTime;
            text.text = line.Text;
            if (GameManager.Instance != null) Place(GameManager.Instance.CurrentState.Value);
            panel.SetActive(true);
        }

        private void Update()
        {
            if (waiting.Count > 0)
            {
                if (!CanReplace) return;

                Line next = waiting[0];
                waiting.RemoveAt(0);
                Display(next);
            }
            else if (panel.activeSelf && Time.unscaledTime - shownAt >= duration)
            {
                panel.SetActive(false);
            }
        }

        // Money that comes back because the night ends can be announced just before the phase itself changes
        private void OnGameStateChanged(GameState prev, GameState current)
        {
            Place(current);
            if (prev == current) return;

            waiting.RemoveAll(IsOld);
            if (IsOld(shown)) panel.SetActive(false);
        }

        private bool IsOld(Line line) => Time.unscaledTime - line.At > togetherSeconds;

        private void Place(GameState state)
        {
            float height = CameraManager.IsNightView(state) ? nightHeight : dayHeight;
            panelRect.anchoredPosition = new Vector2(panelRect.anchoredPosition.x, height);
        }
    }
}
