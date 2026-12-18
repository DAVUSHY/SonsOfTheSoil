using System.Collections.Generic;
using UnityEngine;

namespace FlockingTypes
{
    public enum SheepState { Graze, Walk, Run }

    [System.Serializable]
    public struct FlockState
    {
        public Vector3 centre;
        public SheepAgent furthest;
        public float spread; 
        public int count; 
        public bool cohesive;   
    }

    public struct SteeringContext
    {
        public List<SheepAgent> neighbours;   // reused by the manager every Find and is just read from here
        public FlockState flock;
        public Vector3 dogPos;
        public LevelData level;
        public float dt;
    }

    public static class FlockMath
    {
        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // Bounds.Contains checks y as well, so sheep pivot height could put it out of the the field.
        public static bool ContainsXZ(Bounds b, Vector3 p) =>
            Mathf.Abs(p.x - b.center.x) <= b.extents.x &&
            Mathf.Abs(p.z - b.center.z) <= b.extents.z;
    }
}