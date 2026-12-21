using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using NemesisProtocol.Core;

namespace NemesisProtocol.UI
{
    /// <summary>
    /// Manages Main Title overlay, Pause menu ([ESC]), volume control, and clean cursor state.
    /// </summary>
    public class GameFlowManager : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject gameplayHudGroup;
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private bool startOnTitleScreen = true;

        private bool isOnTitle;
        private bool isPaused;

        public bool IsPlaying => !isOnTitle && !isPaused;

        private void Start()
        {
            if (volumeSlider != null)
            {
                volumeSlider.value = AudioListener.volume;
                volumeSlider.onValueChanged.AddListener(SetMasterVolume);
            }

            if (startOnTitleScreen && titlePanel != null)
            {
                ShowTitle();
            }
            else
            {
                StartGame();
            }
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && !isOnTitle)
            {
                if (isPaused)
                    ResumeGame();
                else
                    PauseGame();
            }
        }

        public void ShowTitle()
        {
            isOnTitle = true;
            isPaused = false;
            Time.timeScale = 0f;
            if (titlePanel != null) titlePanel.SetActive(true);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (gameplayHudGroup != null) gameplayHudGroup.SetActive(false);
        }

        public void StartGame()
        {
            isOnTitle = false;
            isPaused = false;
            Time.timeScale = 1f;
            if (titlePanel != null) titlePanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            if (gameplayHudGroup != null) gameplayHudGroup.SetActive(true);
        }

        public void PauseGame()
        {
            isPaused = true;
            Time.timeScale = 0f;
            if (pausePanel != null) pausePanel.SetActive(true);
        }

        public void ResumeGame()
        {
            isPaused = false;
            Time.timeScale = 1f;
            if (pausePanel != null) pausePanel.SetActive(false);
        }

        public void SetMasterVolume(float value)
        {
            AudioListener.volume = Mathf.Clamp01(value);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
