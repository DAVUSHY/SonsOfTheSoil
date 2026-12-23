using TMPro;
using UnityEngine;

// Jack Adams to marker: Any script with this warning at the start was taken from a previous unity project
// and repurposed for the sake of me and my team having a playable game
// As the main menu, scoring and sceneloading etc etc isnt part of the goal of the project and we needed more time 
// to work on our respective algorithms I have taken these and adjusted them for this projects needs. Thanks.

// In game score display
// just needs to be put on a Canvas, drag in TextMeshPro texts (any can be left empty).
public class ScoreHUD : MonoBehaviour
{
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text streakText;
    [SerializeField] private TMP_Text lastGainText; // optional "+600 (x1.5)" popup
    [SerializeField] private TMP_Text roundTimerText;

    private ScoreManager sm;
    [SerializeField] private RoundManager rm;

    // Start, not OnEnable, so ScoreManager.Awake has definitely run.
    private void Start()
    {
        sm = ScoreManager.Instance;
        if (sm == null)
        {
            Debug.LogWarning("ScoreHUD: no ScoreManager in the scene.");
            return;
        }

        if (rm == null) rm = FindFirstObjectByType<RoundManager>();

        if (rm != null)
        {
            roundTimerText.text = $"Time Remaining: {Mathf.CeilToInt(rm.TimeLeft)}";
        }

        sm.OnChanged += Refresh;
        sm.OnGoalScored += ShowGain;
        if (lastGainText) lastGainText.text = "";
        Refresh();
    }

    private void Update()
    {
        // If the popup is open we dont want any of the during play
        // hud elements on the screen 
        if (RunSession.PopupOpen)
            ToggleHud(false);
        else
            ToggleHud(true);

        if (rm != null && roundTimerText != null)
        {
            roundTimerText.text = $"Time Remaining: {Mathf.CeilToInt(rm.TimeLeft)}";
        }
    }

    private void OnDestroy()
    {
        if (sm == null) return;
        sm.OnChanged -= Refresh;
        sm.OnGoalScored -= ShowGain;
    }

    private void Refresh()
    {
        if (scoreText) scoreText.text = $"Score: {sm.Score}";
        if (streakText) streakText.text = sm.CurrentStreak > 1
            ? $"Streak: {sm.CurrentStreak}  (x{sm.CurrentMultiplier:0.##})"
            : "";
    }

    private void ShowGain(int points, int streak, float multiplier)
    {
        if (!lastGainText) return;
        lastGainText.text = multiplier > 1f ? $"+{points}  (x{multiplier:0.##})" : $"+{points}";
        // SLOT: animate / fade this out, play a sound, etc.
    }

    //[SerializeField] private TMP_Text scoreText;
    //[SerializeField] private TMP_Text streakText;
    //[SerializeField] private TMP_Text lastGainText; // optional "+600 (x1.5)" popup
    //[SerializeField] private TMP_Text roundTimerText;

    private void ToggleHud(bool enabled)
    {
        if (scoreText)
            scoreText.enabled = enabled;

        if (streakText)
            streakText.enabled = enabled;

        if (lastGainText)
            lastGainText.enabled = enabled;

        if (roundTimerText)
            roundTimerText.enabled = enabled;
    }
}