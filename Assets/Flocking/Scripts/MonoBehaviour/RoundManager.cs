using System;
using System.Collections;
using UnityEngine;

// Runs one cannyons pen: 
// open pen
// wait for the whole flock or the timer 
// shut entry, kill stragglers, score   
// finish wiht opening the next pen or report that the canyon has been finished if there isnt one
public class RoundManager : MonoBehaviour
{
    [SerializeField] FlockManager flock;
    [SerializeField] LevelData level;
    [SerializeField] StageSource source;
    [SerializeField] float roundTime = 180f;

    public int Round { get; private set; } // index into pens 
    public float TimeLeft { get; private set; } // for the HUD 
    public float RoundTime => roundTime;
    public float TimeUsed => roundTime - Mathf.Max(TimeLeft, 0f);
    public bool Running { get; private set; }

    public event Action<int> OnStageBegan; // stage index 
    public event Action<int, int, int> OnStageCleared; // stage index, sheep penned, stragglers lost
    public event Action OnLevelComplete;
    public event Action OnRunEnded;

    LevelStage current;

    // An awake call in runSession calls this before the first stage has began 
    public void SetRoundTime(float seconds) => roundTime = Mathf.Max(1f, seconds);

    IEnumerator Start()
    {
        // Wait until the canyon source has moved the pens and set the starting field
        yield return new WaitUntil(() => source.IsReady);

        current = new LevelStage { field = level.Field };
        if (!TryBeginStage(0)) EndRun();
    }

    void Update()
    {
        if (!Running) return;

        TimeLeft -= Time.deltaTime;
        bool allIn = flock.Sheep.Count > 0 && current.pen.Count >= flock.Sheep.Count;

        if (allIn || TimeLeft <= 0f) EndStage();
    }

    bool TryBeginStage(int index)
    {
        if (!source.TryGetNext(index, current, out LevelStage next)) return false;

        Physics.SyncTransforms();

        // flock moves on to next area
        level.SetStage(next);
        if (current.pen != null) current.pen.Release();
        next.pen.OpenEntry();

        current = next;
        Round = index;
        TimeLeft = roundTime;
        Running = true;
        OnStageBegan?.Invoke(index);
        return true;
    }

    // Thi s is where stragglers are cleaned up 
    void EndStage()
    {
        Running = false;
        Pen pen = current.pen;
        pen.CloseEntry();

        // anything outside of the pen is gone...
        int lost = 0;
        for (int i = flock.Sheep.Count - 1; i >= 0; i--)
        {
            SheepAgent s = flock.Sheep[i];
            if (s.Pen == pen) continue;
            flock.Unregister(s);
            s.gameObject.SetActive(false);
            lost++;
        }

        // one call per pen ensuring that each sheep only gets counted once
        // 0 breaks the streak
        int saved = pen.Count;
        if (ScoreManager.Instance != null) ScoreManager.Instance.RegisterGoal(saved);
        OnStageCleared?.Invoke(Round, saved, lost);

        if (saved == 0) { EndRun(); return; } // out of sheep!
        if (!TryBeginStage(Round + 1)) OnLevelComplete?.Invoke();
    }

    public void EndRun()
    {
        Running = false;
        OnRunEnded?.Invoke();
    }
}