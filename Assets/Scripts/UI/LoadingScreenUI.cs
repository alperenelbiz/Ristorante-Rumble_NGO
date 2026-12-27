using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace RistoranteRumble
{
    public class LoadingScreenUI : MonoBehaviour
    {
        public static LoadingScreenUI Instance { get; private set; }

        [SerializeField] private GameObject loadingPanel;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Button cancelButton;

        private Action onCancel;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(gameObject);
                cancelButton.onClick.AddListener(Cancel);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private void Start()
        {
            if (loadingPanel != null)
                loadingPanel.SetActive(false);
        }

        /// <param name="onCancel">Without it there is no Cancel button.</param>
        public void Show(string status, Action onCancel = null)
        {
            this.onCancel = onCancel;
            cancelButton.gameObject.SetActive(onCancel != null);

            if (loadingPanel != null)
                loadingPanel.SetActive(true);

            if (statusText != null)
                statusText.text = status;
        }

        public void Hide()
        {
            if (loadingPanel != null)
                loadingPanel.SetActive(false);
        }

        private void Cancel()
        {
            cancelButton.gameObject.SetActive(false);
            onCancel?.Invoke();
        }
    }
}
