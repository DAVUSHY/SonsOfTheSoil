using UnityEngine;

[System.Serializable]
public class StateMovement
{
    [Min(0.01f)] public float maxSpeed = 1f;
    [Min(0f)] public float maxForce = 2f;

    [Range(0f, 3f)] public float alignmentScale = 1f;
    [Range(0f, 3f)] public float cohesionScale = 1f;
    [Range(0f, 10f)] public float wanderStrength = 1f;
    [Range(0f, 5f)] public float wanderRate = 1f;
}
