using UnityEngine;

[System.Serializable]
public class RulesWeights
{
    [Range(0f, 10f)] public float separation = 1.5f;
    [Min(0.01f)] public float separationRadius = 1.2f;   // upper limit set in OnValidate
    [Range(0f, 10f)] public float alignment = 1f;
    [Range(0f, 10f)] public float cohesion = 1f;    
    [Range(0f, 1f)] public float flockPull = 0f; 
     
    [Range(0f, 10f)] public float flee = 3f;
    [Range(0f, 10f)] public float obstacle = 4f; 
    [Range(0f, 10f)] public float containment = 2f;
    [Min(0f)] public float lookAheadDistance = 2f;  // obstacle sphere cast length (in meterss)
    [Min(0f)] public float containmentLookAhead = 1f;

    [Header("Terrain")]
    [Range(0f, 10f)] public float terrainWalls = 4f;  // push away from canyon walls
    [Min(0.1f)] public float wallMargin = 3f;  // distance from a wall where the push starts
    [Range(0f, 1f)] public float terrainCostInfluence = 0.5f;  // 0 = ignore terrain cost, 1 = speed / full cost
}
