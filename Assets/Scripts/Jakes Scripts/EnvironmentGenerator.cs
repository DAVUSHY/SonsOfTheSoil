using UnityEngine;

public class EnvironmentGenerator : MonoBehaviour
{
    private MeshGenerator meshGenerator;

    [Header("Trees")]
    public GameObject[] treePrefabs;

    [Range(0f, 1f)]
    public float treeSpawnChance = 0.02f;

    public float minTreeScale = 0.8f;
    public float maxTreeScale = 1.2f;

    [Header("Grass")]
    public GameObject[] grassPrefabs;
    public GameObject[] longGrassPrefabs;

    [Range(0f, 1f)]
    public float grassSpawnChance = 0.15f;

    [Range(0f, 1f)]
    public float longGrassSpawnChance = 0.5f;

    public float minGrassScale = 0.8f;
    public float maxGrassScale = 1.2f;

    [Header("Lake Rocks")]
    public GameObject[] rockPrefabs;

    [Range(0f, 1f)]
    public float rockSpawnChance = 0.03f;

    public float minRockScale = 0.2f;
    public float maxRockScale = 0.7f;

    public void GenerateVegetation()
    {
        meshGenerator = GetComponent<MeshGenerator>();

        GenerateTrees();
        GenerateGrass();
        GenerateRocks();
    }

    private void GenerateTrees()
    {
        TerrainNode[,] nodes = meshGenerator.TerrainNodes;

        // Loop through every terrain node.
        for (int z = 0; z < nodes.GetLength(1); z++)
        {
            for (int x = 0; x < nodes.GetLength(0); x++)
            {
                TerrainNode node = nodes[x, z];

                // Only spawn trees on walkable normal grass.
                if (!node.isWalkable)
                    continue;

                if (node.terrainType != TerrainType.Grass)
                    continue;

                // Randomly decide whether to spawn a tree.
                if (Random.value < treeSpawnChance)
                {
                    SpawnTree(node.worldPosition, x, z);
                }
            }
        }
    }

    private void SpawnTree(Vector3 position, int x, int z)
    {
        if (treePrefabs.Length == 0)
            return;

        // Randomly select a tree prefab.
        int index = Random.Range(0, treePrefabs.Length);

        // Randomly rotate the tree around its Y axis.
        Quaternion rotation = Quaternion.Euler(
            0f, Random.Range(0f, 360f), 0f
        );

        // Spawn the tree at the node's world position.
        GameObject tree = Instantiate(
            treePrefabs[index], position, rotation, transform
        );

        // Randomly change the size of the tree.
        float scale = Random.Range(minTreeScale, maxTreeScale);

        tree.transform.localScale *= scale;

        // Prevent pathfinding through the tree.
        meshGenerator.TerrainNodes[x, z].isWalkable = false;

        meshGenerator.TerrainNodes[x, z].movementCost =
            float.PositiveInfinity;
    }

    private void GenerateGrass()
    {
        TerrainNode[,] nodes = meshGenerator.TerrainNodes;

        // Loop through every terrain node.
        for (int z = 0; z < nodes.GetLength(1); z++)
        {
            for (int x = 0; x < nodes.GetLength(0); x++)
            {
                TerrainNode node = nodes[x, z];

                // Only generate grass on walkable terrain.
                if (!node.isWalkable)
                    continue;

                // Generate normal grass.
                if (node.terrainType == TerrainType.Grass)
                {
                    if (Random.value < grassSpawnChance)
                    {
                        SpawnGrass(node.worldPosition, grassPrefabs);
                    }
                }

                // Generate long grass.
                else if (node.terrainType == TerrainType.LongGrass)
                {
                    if (Random.value < longGrassSpawnChance)
                    {
                        SpawnGrass(node.worldPosition, longGrassPrefabs);
                    }
                }
            }
        }
    }

    private void SpawnGrass(Vector3 position, GameObject[] prefabs)
    {
        // Check that prefabs have been assigned.
        if (prefabs == null || prefabs.Length == 0)
            return;

        // Randomly select a grass prefab.
        int index = Random.Range(0, prefabs.Length);

        // Randomly rotate the grass around the Y axis.
        Quaternion rotation = Quaternion.Euler(
            0f, Random.Range(0f, 360f), 0f
        );

        // Spawn the grass at the node's world position.
        GameObject grass = Instantiate(
            prefabs[index], position, rotation, transform
        );

        // Randomly scale the grass.
        float scale = Random.Range(minGrassScale, maxGrassScale);

        grass.transform.localScale *= scale;
    }

    private void GenerateRocks()
    {
        TerrainNode[,] nodes = meshGenerator.TerrainNodes;

        // Loop through every terrain node.
        for (int z = 0; z < nodes.GetLength(1); z++)
        {
            for (int x = 0; x < nodes.GetLength(0); x++)
            {
                TerrainNode node = nodes[x, z];

                // Only spawn rocks inside lakes.
                if (node.terrainType != TerrainType.Water)
                    continue;

                if (!node.isWalkable)
                    continue;

                // Randomly decide whether to spawn a rock.
                if (Random.value < rockSpawnChance)
                {
                    SpawnRock(node.worldPosition, x, z);
                }
            }
        }
    }

    private void SpawnRock(Vector3 position, int x, int z)
    {
        if (rockPrefabs.Length == 0)
            return;

        // Randomly select a rock prefab.
        int index = Random.Range(0, rockPrefabs.Length);

        // Randomly rotate the rock.
        Quaternion rotation = Quaternion.Euler(
            0f, Random.Range(0f, 360f), 0f
        );

        // Spawn the rock on the lakebed.
        GameObject rock = Instantiate(
            rockPrefabs[index], position, rotation, transform
        );

        // Randomly scale the rock.
        float scale = Random.Range(minRockScale, maxRockScale);

        rock.transform.localScale *= scale;

        // Prevent pathfinding through the rock.
        meshGenerator.TerrainNodes[x, z].isWalkable = false;

        meshGenerator.TerrainNodes[x, z].movementCost =
            float.PositiveInfinity;
    }
}
