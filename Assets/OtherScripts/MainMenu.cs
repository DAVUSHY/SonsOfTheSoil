using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [Header("Scenes")]
    [Tooltip("Exact name of the gameplay scene (must be in the Build Profiles scene list).")]
    [SerializeField] private string gameSceneName = "Game";

    [Header("Panels (optional)")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject optionsPanel;

    private void Start()
    {
        // Reset state in case we came back from a paused game 
        Time.timeScale = 1f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        ShowMain();
    }

    public void PlayGame()
    {
        SceneManager.LoadScene(gameSceneName);
    }

    public void ShowOptions() => SetPanels(main: false, options: true);
    public void ShowMain() => SetPanels(main: true, options: false);

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetPanels(bool main, bool options)
    {
        if (mainPanel) mainPanel.SetActive(main);
        if (optionsPanel) optionsPanel.SetActive(options);
    }
}