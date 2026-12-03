using System;
using System.Collections.Generic;
using UnityEngine;

// Runs the chain: 
// open pen
// wait for the whole flock or the timer 
// shut entry, drop stragglers, score   
// ask the source for the next stage
// move the flock's area on and open the exit into it 
public class RoundManager : MonoBehaviour
{
    [SerializeField] FlockManager flock;
    [SerializeField] LevelData level;
    [SerializeField] StageSource source; // need to be generator later
    [SerializeField] float roundTime = 60f;

    public int Round { get; private set; } // index into pens 
    public float TimeLeft { get; private set; } // for the HUD 
    public bool Running { get; private set; } 

    public event Action<int> OnStageBegan; // stage index 
    public event Action<int, int, int> OnStageCleared; // stage index, sheep penned, stragglers lost
    public event Action OnRunEnded;

    LevelStage current;

    void Start()
    {
        // index 0 uses whatever LevelData was given for its bounds at the start
        current = new LevelStage { field = level.Field };
        BeginStage(0);
    }

    void Update()
    {
        if (!Running) return; 

        TimeLeft -= Time.deltaTime;
        bool allIn = flock.Sheep.Count > 0 && current.pen.Count >= flock.Sheep.Count;

        if (allIn || TimeLeft <= 0f) EndStage();
    }

    void BeginStage(int index)
    {
        if (!source.TryGetNext(index, current, out LevelStage next)) { EndRun(); return; }

        Physics.SyncTransforms();

        level.SetStage(next); // flock moves on to next area 
        if(current.pen != null) current.pen.Release(); // close the old pen 
        next.pen.OpenEntry();

        current = next;
        Round = index; 
        TimeLeft = roundTime;   
        Running = true;
        OnStageBegan?.Invoke(index); 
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
            s.gameObject.SetActive(false);   // could have run-off animation, pooling, Destroy etc etc
            lost++;
        }

        // one call per pen ensuring that each sheep only gets counted once
        // 0 breaks the streak
        int saved = pen.Count;
        if (ScoreManager.Instance != null) ScoreManager.Instance.RegisterGoal(saved);
        OnStageCleared?.Invoke(Round, saved, lost);

        if(saved == 0) { EndRun(); return; } // out of sheep!
        BeginStage(Round + 1);
    }

    public void EndRun()
    {
        Running = false;
        OnRunEnded?.Invoke();
    }
}