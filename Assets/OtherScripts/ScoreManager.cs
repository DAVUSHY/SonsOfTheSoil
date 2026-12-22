using System;
using UnityEngine;

// Jack Adams to marker: Any script with this warning at the start was taken from a previous unity project
// and repurposed for the sake of me and my team having a playable game
// As the main menu, scoring and sceneloading etc etc isnt part of the goal of the project and we needed more time 
// to work on our respective algorithms I have taken these and adjusted them for this projects needs. Thanks.

// SETUP
// Add script to empty "ScoreManager" object    

// call it like this:
// scoreManager.Instance.RegisterGoal(agentsThatReachedIt); 0 agents counts as a miss and breaks the streak
// scoremanager.Instance.BreakStreak(); e.g. on a timeout or failed goal

// Scoring
// points = agentsReached * pointsPerAgent * multiplier 
// multiplier = 1 + (streak - 1) * streakBonusPerGoal, capped at maxMultiplier  
// e.g. 100 per agent, +0.25 per streak: 4 agents on the 3rd goal in a row = 400 * 1.5 = 600

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    [Header("Scoring")]
    [SerializeField] private int pointsPerAgent = 100;
    [Tooltip("Extra multiplier added for each consecutive goal after the first.")]
    [SerializeField] private float streakBonusPerGoal = 0.25f;
    [SerializeField] private float maxMultiplier = 3f;

    public int Score { get; private set; }
    public int GoalsReached { get; private set; }
    public int AgentsScored { get; private set; }
    public int CurrentStreak { get; private set; }
    public int BestStreak { get; private set; }

    public float CurrentMultiplier => CalculateMultiplier(CurrentStreak);

    // Fires whne any of the above changes ^^
    public event Action OnChanged;
    // (pointsGained, streak, multiplier) -> useful for popups or sounds 
    public event Action<int, int, float> OnGoalScored;
    public event Action OnStreakBroken;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // between each canyon the scene is reloaded so this below means that score and streak and pass between canyons 
        // RunSession calls ResetRun() at the start of each fresh run 
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
    }

    // used for cashing in sheep so doesnt get influenced by streak 
    public void AddBonus(int points)
    {
        if (points <= 0) return;
        Score += points;
        OnChanged?.Invoke();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // call when a goal is completed
    // returs the points awarded
    public int RegisterGoal(int agentsReached)
    {
        if (agentsReached <= 0)
        {
            BreakStreak();
            return 0;
        }

        CurrentStreak++;
        BestStreak = Mathf.Max(BestStreak, CurrentStreak);
        GoalsReached++;
        AgentsScored += agentsReached;

        float multiplier = CalculateMultiplier(CurrentStreak);
        int points = Mathf.RoundToInt(agentsReached * pointsPerAgent * multiplier);
        Score += points;

        OnGoalScored?.Invoke(points, CurrentStreak, multiplier);
        OnChanged?.Invoke();
        return points;
    }

    public void BreakStreak()
    {
        if (CurrentStreak == 0) return;
        CurrentStreak = 0;
        OnStreakBroken?.Invoke();
        OnChanged?.Invoke();
    }

    public float CalculateMultiplier(int streak)
    {
        if (streak <= 0) return 1f;
        return Mathf.Min(1f + (streak - 1) * streakBonusPerGoal, maxMultiplier);
    }

    public void ResetRun()
    {
        Score = GoalsReached = AgentsScored = CurrentStreak = BestStreak = 0;
        OnChanged?.Invoke();
    }
}