using UnityEngine;

// a section of the run containing the field the flock is loose in alongside the pen it has to reach!
public struct LevelStage
{
    public Bounds field; // world space
    public Pen pen; // goal
}

// RoundManager asks for one at a time to give a generator a chance to build the next sections of the canyon
// when we need it to

// Source of stages for a run the round manager ask for one at a time
// should fit with the PCG
public abstract class StageSource : MonoBehaviour
{
    // indexing stats at 0 for source incrementing from there
    // previous is the last finished stage, the flock is still standing in previous.pen
    // when previous.pen is null and previous.field is the starting field
    // Return false when there is nothing left ending the run
    public abstract bool TryGetNext(int index, LevelStage previous, out LevelStage next);

    public virtual bool IsReady => true;
}