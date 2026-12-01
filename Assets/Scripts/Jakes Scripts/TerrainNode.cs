using UnityEngine;

public enum TerrainType
{
    Grass,
    LongGrass,
    Water,
    Rock
}

public struct TerrainNode
{
    public int x;
    public int z;

    public Vector3 worldPosition;

    public bool isWalkable;
    public TerrainType terrainType;
    public float movementCost;
}
