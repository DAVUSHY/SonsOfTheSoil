using UnityEngine;


// Basically keeps track of everything about the current level that needs to survive between scene reloads for new canyons
public static class RunState
{
    public static bool InProgress { get; private set; }
    public static int Level { get; private set; }  // 1 is the first canyon 
    public static int Sheep { get; private set; }  // these are the sheep thatll pass between levels 
    public static float TimeLimit { get; private set; } // the current canyons remaining time 

    public static void Begin(int sheep, float timeLimit)
    {
        InProgress = true;
        Level = 1;
        Sheep = sheep;
        TimeLimit = timeLimit;
    }

    // PLayer has progressed level getting a shorter timer and risking their surviving sheep 
    public static void Advance(int sheepLeft, float shrinkPercent)
    {
        Level++;
        Sheep = sheepLeft;
        TimeLimit *= 1f - shrinkPercent / 100f;
    }

    public static void Clear()
    {
        InProgress = false;
        Level = 0;
        Sheep = 0;
        TimeLimit = 0f;
    }

    // With domain reload turned off in the editor, statics would keep the last play sessions values
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Clear();
}