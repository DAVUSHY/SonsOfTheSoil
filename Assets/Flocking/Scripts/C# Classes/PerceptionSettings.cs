using UnityEngine;

[System.Serializable]
public class PerceptionSettings
{
    public enum NeighbourMode { Radius, NearestK } 

    [Min(0.1f)] public float neighbourRadius = 5f;
    [Range(0f, 360f)] public float viewAngleDeg = 300f;   // sheep see ~300 degrees around them
    public NeighbourMode mode = NeighbourMode.Radius;
    [Min(1)] public int k = 7;                            // Balerini et al. 7 nearest
}
