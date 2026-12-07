using System.Collections.Generic;
using UnityEngine;

// Checks whether every walkable terrain vertex can be reached from one starting vertex.
[RequireComponent(typeof(MeshGenerator))]
public class CanWalk : MonoBehaviour
{
    // The terrain generator on this GameObject supplies the grid size and walkability checks.
    private MeshGenerator meshGenerator;

    // The first four offsets move along X or Z. The last four move diagonally.
    private static readonly Vector2Int[] directions =
    {
        new Vector2Int( 1,  0),
        new Vector2Int(-1,  0),
        new Vector2Int( 0,  1),
        new Vector2Int( 0, -1),

        new Vector2Int( 1,  1),
        new Vector2Int( 1, -1),
        new Vector2Int(-1,  1),
        new Vector2Int(-1, -1)
    };

    // Find the terrain generator and start waiting for it to finish.
    private void Start()
    {
        meshGenerator = GetComponent<MeshGenerator>();
        StartCoroutine(ValidateWhenReady());
    }

    // This coroutine waits for the terrain to be ready before running the check.
    private System.Collections.IEnumerator ValidateWhenReady()
    {
        yield return new WaitUntil(() => meshGenerator.isGenerated);

        ValidateConnectivity();
    }

    // Counts walkable vertices, then explores from the first one to see how many it can reach.
    public void ValidateConnectivity()
    {
        // The vertex grid includes both ends of each axis, so each dimension needs one extra slot.
        int width = meshGenerator.worldX + 1;
        int height = meshGenerator.worldZ + 1;

        // Store whether each vertex can be crossed and whether the search has already discovered it.
        bool[,] walkable = new bool[width, height];
        bool[,] visited = new bool[width, height];

        int totalWalkable = 0;
        // Use (-1, -1) to show that a starting vertex has yet to be found.
        Vector2Int start = new Vector2Int(-1, -1);

        // Cache walkability once per vertex.
        for (int z = 0; z < height; z++)
        {
            for (int x = 0; x < width; x++)
            {
                walkable[x, z] = meshGenerator.IsWalkable(x, z);

                if (!walkable[x, z])
                    continue;

                totalWalkable++;

                // Use the first walkable vertex encountered as the starting point.
                if (start.x == -1)
                    start = new Vector2Int(x, z);
            }
        }

        if (totalWalkable == 0)
        {
            Debug.LogWarning("No walkable terrain found!");
            return;
        }

        // Breadth-first search uses a queue to explore vertices in the order they are discovered.
        Queue<Vector2Int> queue = new Queue<Vector2Int>();

        queue.Enqueue(start);
        visited[start.x, start.y] = true;

        int reachable = 0;

        // Keep exploring until there are no more discovered vertices waiting to be checked.
        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            reachable++;

            foreach (Vector2Int direction in directions)
            {
                // Vector2Int stores grid X in .x and grid Z in .y.
                int nx = current.x + direction.x;
                int nz = current.y + direction.y;

                // Check the grid bounds before looking up the neighbour in either array.
                if (nx < 0 || nx >= width ||
                    nz < 0 || nz >= height)
                    continue;

                // Skip blocked vertices and vertices that are already queued or explored.
                if (!walkable[nx, nz] || visited[nx, nz])
                    continue;

                // Prevent diagonal movement through blocked corners.
                if (direction.x != 0 && direction.y != 0)
                {
                    // Both straight steps beside the diagonal must be walkable.
                    int sideX = current.x + direction.x;
                    int sideZ = current.y + direction.y;

                    if (!walkable[sideX, current.y] ||
                        !walkable[current.x, sideZ])
                        continue;
                }

                // Mark the neighbour as visited when adding it so it only enters the queue once.
                visited[nx, nz] = true;
                queue.Enqueue(new Vector2Int(nx, nz));
            }
        }

        // The canyon passes if the search reached every walkable vertex.
        bool fullyConnected = reachable == totalWalkable;

        if (fullyConnected)
        {
            Debug.Log(
                $"Canyon connectivity: PASS | " +
                $"Walkable: {totalWalkable} | " +
                $"Reachable: {reachable}"
            );
        }
        else
        {
            Debug.LogWarning(
                $"Canyon connectivity: FAIL | " +
                $"Walkable: {totalWalkable} | " +
                $"Reachable: {reachable} | " +
                $"Disconnected: {totalWalkable - reachable}"
            );
        }
    }
}
