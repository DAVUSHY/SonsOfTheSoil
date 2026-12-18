using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneLoader : MonoBehaviour
{
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    public void LoadScene(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    public void LoadMainMenu() => LoadScene(mainMenuSceneName);

    public void ReloadCurrentScene() => LoadScene(SceneManager.GetActiveScene().name);
}