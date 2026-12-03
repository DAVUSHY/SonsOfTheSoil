using TMPro;
using UnityEngine;

// In game score display
// just needs to be put on a Canvas, drag in TextMeshPro texts (any can be left empty).
public class ScoreHUD : MonoBehaviour
{
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text streakText;
    [SerializeField] private TMP_Text lastGainText; // optional "+600 (x1.5)" popup

    private ScoreManager sm;

    // Start, not OnEnable, so ScoreManager.Awake has definitely run.
    private void Start()
    {
        sm = ScoreManager.Instance;
        if (sm == null)
        {
            Debug.LogWarning("ScoreHUD: no ScoreManager in the scene.");
            return;
        }

        sm.OnChanged += Refresh;
        sm.OnGoalScored += ShowGain;
        if (lastGainText) lastGainText.text = "";
        Refresh();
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
}