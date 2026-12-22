using UnityEngine;
using UnityEngine.SceneManagement;

// Jack Adams to marker: Any script with this warning at the start was taken from a previous unity project
// and repurposed for the sake of me and my team having a playable game
// As the main menu, scoring and sceneloading etc etc isnt part of the goal of the project and we needed more time 
// to work on our respective algorithms I have taken these and adjusted them for this projects needs. Thanks.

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
        RunState.Clear();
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