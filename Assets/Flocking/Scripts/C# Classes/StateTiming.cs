using UnityEngine;

[System.Serializable]
public class StateTiming
{
    [Min(0f)] public float minTimeInState = 1f;
    [Range(0f, 1f)] public float grazeToWalkChancePerSec = 0.25f;
    [Range(0f, 1f)] public float walkToGrazeChancePerSec = 0.25f;
    [Min(0f)] public float rejoinDistance = 4f;
}
