using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// This is where most of the game loop is held
// has one generated canyon per level that has a pen for the shepe to reach within an evershrinking timer 
// when the player succesfully gets through a canyon they have the option between either risking the surviving sheep
// in a new canyon or cashing them in and ending your run. Made the decision to do it that way since players left with 
// a few sheep probably just want the run to end anyways
public class RunSession : MonoBehaviour
{
    [SerializeField] RoundManager rounds;
    [SerializeField] FlockManager flock;
    [SerializeField] SheepSpawner spawner;

    [Header("Rules")]
    [Tooltip("Seconds for the first canyon.")]
    [Min(1f)][SerializeField] float startingTime = 180f;
    [Tooltip("Percentage takken off the time limit after each cleared canyon.")]
    [Range(0f, 90f)][SerializeField] float shrinkPercent = 15f;
    [Min(0)][SerializeField] int cashInPerSheep = 250;
    [Tooltip("When no sheep make it, still log the points already earned.")]
    [SerializeField] bool logScoreOnFail = true;
    [SerializeField] string mainMenuScene = "MainMenu";

    [Header("HUD (optional)")]
    [SerializeField] TMP_Text timerText;
    [SerializeField] TMP_Text levelText;

    [Header("Results popup")]
    [SerializeField] GameObject resultsPanel;
    [SerializeField] TMP_Text titleText;
    [SerializeField] TMP_Text bodyText;
    [SerializeField] Button continueButton;
    [SerializeField] TMP_Text continueLabel;
    [SerializeField] Button cashOutButton;
    [SerializeField] TMP_Text cashOutLabel;

    public static bool PopupOpen { get; private set; }

    bool freshRun;
    bool begun;
    int scoreAtStart;
    int sheepAtStart;

    void Awake()
    {
        if (!RunState.InProgress)
        {
            RunState.Begin(spawner.count, startingTime);
            freshRun = true;
        }

        spawner.count = RunState.Sheep;
        spawner.seed += RunState.Level; 
        rounds.SetRoundTime(RunState.TimeLimit);
        sheepAtStart = RunState.Sheep;

        PopupOpen = false;
        if (resultsPanel) resultsPanel.SetActive(false);
    }

    void OnEnable()
    {
        rounds.OnStageBegan += StageBegan;
        rounds.OnLevelComplete += LevelComplete;
        rounds.OnRunEnded += RunFailed;
    }

    void OnDisable()
    {
        rounds.OnStageBegan -= StageBegan;
        rounds.OnLevelComplete -= LevelComplete;
        rounds.OnRunEnded -= RunFailed;
    }

    void OnDestroy() => PopupOpen = false;

    void Start()
    {
        ScoreManager sm = ScoreManager.Instance;
        if (freshRun && sm != null) sm.ResetRun();
        scoreAtStart = sm != null ? sm.Score : 0;
    }

    void Update()
    {
        float shown = begun ? Mathf.Max(rounds.TimeLeft, 0f) : rounds.RoundTime;
        if (timerText) timerText.text = FormatTime(shown);
        if (levelText) levelText.text = $"Canyon {RunState.Level}   Sheep {flock.Sheep.Count}";
    }

    void StageBegan(int index) => begun = true;

    // Every pen in this canyon is done and at least one sheeep made it
    void LevelComplete()
    {
        ScoreManager sm = ScoreManager.Instance;
        int through = flock.Sheep.Count; // stragglers are removed in roundManager 
        int lost = sheepAtStart - through;
        int score = sm != null ? sm.Score : 0;
        int gained = score - scoreAtStart;
        float multiplier = sm != null ? sm.CurrentMultiplier : 1f;
        int cashIn = through * cashInPerSheep;
        float nextTime = RunState.TimeLimit * (1f - shrinkPercent / 100f);

        Set(titleText, $"Canyon {RunState.Level} cleared!");
        Set(bodyText,
            $"Time: {FormatTime(rounds.TimeUsed)} of {FormatTime(rounds.RoundTime)}\n" +
            $"Sheep through: {through} of {sheepAtStart}" + (lost > 0 ? $"  ({lost} lost)" : "") + "\n" +
            $"Points: +{gained:N0}" + (multiplier > 1f ? $"  (x{multiplier:0.##} streak)" : "") + "\n" +
            $"Score: {score:N0}\n\n" +
            $"Cash in now: {through} x {cashInPerSheep} = +{cashIn:N0}, final score {score + cashIn:N0}\n" +
            $"Or risk them on the next canyon with {FormatTime(nextTime)} on the clock.");

        Set(continueLabel, $"Next canyon ({FormatTime(nextTime)})");
        Set(cashOutLabel, $"Cash in {through} sheep");

        Wire(continueButton, NextCanyon);
        Wire(cashOutButton, CashOut);
        OpenPopup();
    }

    // For when no sheep make it into th epen 
    void RunFailed()
    {
        ScoreManager sm = ScoreManager.Instance;
        int score = sm != null ? sm.Score : 0;
        int cleared = RunState.Level - 1;
        int rank = logScoreOnFail ? HighScores.Add(score, cleared, 0) : -1;

        ShowFinal("Out of time!",
            "No sheep made it to the pen.\n\n" +
            $"Canyons cleared: {cleared}\n" +
            $"Final score: {score:N0}" + RankLine(rank));
    }

    void NextCanyon()
    {
        RunState.Advance(flock.Sheep.Count, shrinkPercent);
        PopupOpen = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    void CashOut()
    {
        ScoreManager sm = ScoreManager.Instance;
        int sheep = flock.Sheep.Count;
        int bonus = sheep * cashInPerSheep;
        if (sm != null) sm.AddBonus(bonus);

        int score = sm != null ? sm.Score : 0;
        int rank = HighScores.Add(score, RunState.Level, sheep);

        ShowFinal("Cashed in!",
            $"Canyons cleared: {RunState.Level}\n" +
            $"Sheep cashed in: {sheep} (+{bonus:N0})\n" +
            $"Final score: {score:N0}" + RankLine(rank));
    }

    void ShowFinal(string title, string body)
    {
        Set(titleText, title);
        Set(bodyText, body);
        if (continueButton) continueButton.gameObject.SetActive(false);
        Set(cashOutLabel, "Main menu");
        Wire(cashOutButton, ToMenu);
        OpenPopup();
    }

    void ToMenu()
    {
        RunState.Clear();
        PopupOpen = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuScene);
    }

    void OpenPopup()
    {
        if (resultsPanel) resultsPanel.SetActive(true);
        PopupOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    // controlled place to experiement with hav ing the code automatically wire up 
    // the correct buttons to the corrisponding action I want them to have 
    // Seems to work well so ill keep it here to come back to for future projects in unity
    static void Wire(Button b, UnityEngine.Events.UnityAction action)
    {
        if (!b) return;
        b.gameObject.SetActive(true);
        b.onClick.RemoveAllListeners(); 
        b.onClick.AddListener(action);
    }

    static void Set(TMP_Text t, string s) { if (t) t.text = s; }

    static string RankLine(int rank) => rank > 0 ? $"\n\nNew high score: #{rank}!" : "";

    static string FormatTime(float seconds)
    {
        int s = Mathf.CeilToInt(seconds);
        return $"{s / 60}:{s % 60:00}";
    }
}