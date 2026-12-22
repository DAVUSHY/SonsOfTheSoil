using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Jack Adams to marker: Any script with this warning at the start was taken from a previous unity project
// and repurposed for the sake of me and my team having a playable game
// As the main menu, scoring and sceneloading etc etc isnt part of the goal of the project and we needed more time 
// to work on our respective algorithms I have taken these and adjusted them for this projects needs. Thanks.
public class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [Tooltip("Escape also frees the cursor in the editor. Use P to test if that gets annoying.")]
    [SerializeField] private Key pauseKey = Key.Escape;

    // Other scripts can check this, e.g if (PauseMenu.IsPaused) return;    
    public static bool IsPaused { get; private set; }

    private void Start()
    {
        SetPaused(false);
    }

    private void Update()
    {
        // stops escape unpause from happening whilst the rewards popup is on the screen 
        if (RunSession.PopupOpen) return;
        Keyboard kb = Keyboard.current;
        if (kb != null && kb[pauseKey].wasPressedThisFrame)
            TogglePause();
    }

    public void TogglePause() => SetPaused(!IsPaused);
    public void Pause() => SetPaused(true);
    public void Resume() => SetPaused(false);

    public void Restart()
    {
        SetPaused(false);
        RunState.Clear();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void ReturnToMainMenu()
    {
        SetPaused(false);
        RunState.Clear();
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void SetPaused(bool paused)
    {
        IsPaused = paused;
        if (pausePanel) pausePanel.SetActive(paused);
        Time.timeScale = paused ? 0f : 1f;
    }

    private void OnDestroy()
    {
        // static objects survive scene loads
        // reset when this scene goes away 
        IsPaused = false;
    }
}