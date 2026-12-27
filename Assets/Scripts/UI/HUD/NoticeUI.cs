using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>One short line for the local player: what was bought, or why something was refused.</summary>
    public class NoticeUI : MonoBehaviour
    {
        public static NoticeUI Instance { get; private set; }

        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text text;
        [Tooltip("How many seconds a line stays.")]
        [SerializeField, Min(0f)] private float duration = 2.5f;

        private float hideAt;

        private void Awake()
        {
            // W1 — singleton guard
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            panel.SetActive(false);
        }

        public void Show(string message)
        {
            text.text = message;
            hideAt = Time.unscaledTime + duration;
            panel.SetActive(true);
        }

        private void Update()
        {
            if (panel.activeSelf && Time.unscaledTime >= hideAt)
                panel.SetActive(false);
        }
    }
}
