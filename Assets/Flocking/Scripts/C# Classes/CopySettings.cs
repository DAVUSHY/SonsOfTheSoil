using UnityEngine;

[System.Serializable]
public class CopySettings
{
    // rough rule - neighbours x extraPerRunningNeighbour x seconds spent running should stay 
    // below 1, or a single spooked sheep sets off the whole flock every time 
    [Range(0f, 0.05f)] public float baseRunChancePerSec = 0.002f;   // narrow range so the slider is usable 
    [Range(0f, 1f)] public float extraPerRunningNeighbour = 0.08f;
}
