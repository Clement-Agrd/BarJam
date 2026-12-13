using BarJam;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class Menu : MonoBehaviour
{
    [SerializeField] private GameObject pauseMenu;
    [SerializeField] private BarPlayerController playerController;

    private bool isPaused;
    private float scaleBeforePause = 1f;

    private void Start()
    {
        pauseMenu.SetActive(false);
        Time.timeScale = 1f;
    }

    private void Update()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            playerController.enabled = false;
            TogglePause();
        }
    }

    public void TogglePause()
        {
            if (isPaused)
                Resume();
            else
                Pause();
        }

        public void Pause()
        {
            if (isPaused) return;

            isPaused = true;
            scaleBeforePause = Time.timeScale;
            Time.timeScale = 0f;
            if (playerController != null) playerController.enabled = false;
            pauseMenu.SetActive(true);
        }

        public void Resume()
        {
            if (!isPaused) return;

            isPaused = false;
            Time.timeScale = scaleBeforePause;
            pauseMenu.SetActive(false);
            playerController.enabled = true;
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(
                SceneManager.GetActiveScene().buildIndex
            );
        }

        public void MainMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene("MainMenu");
        }
}
