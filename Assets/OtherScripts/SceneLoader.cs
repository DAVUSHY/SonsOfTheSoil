using UnityEngine;
using UnityEngine.SceneManagement;

// Jack Adams to marker: Any script with this warning at the start was taken from a previous unity project
// and repurposed for the sake of me and my team having a playable game
// As the main menu, scoring and sceneloading etc etc isnt part of the goal of the project and we needed more time 
// to work on our respective algorithms I have taken these and adjusted them for this projects needs. Thanks.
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