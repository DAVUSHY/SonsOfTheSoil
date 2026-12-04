using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(MeshGenerator))]
public class Pathfinding : MonoBehaviour
{
    [SerializeField]
    private MeshGenerator meshGenerator;

    [Header("Prototype Dog")]
    [SerializeField]
    private Transform dogVisual;

    [SerializeField]
    private int startNodeX;

    [SerializeField]
    private int startNodeZ;

    [SerializeField]
    private float dogSpeed = 4f;

    [SerializeField]
    private Camera inputCamera;

    private TerrainNode[,] grid;
    private TerrainNode currentNode;
    private TerrainNode destinationNode;
    private bool hasCurrentNode;
    private bool hasDestinationNode;
    private readonly List<TerrainNode> currentPath = new List<TerrainNode>();
    private int pathIndex;

    public TerrainNode[,] Grid => grid;
    public TerrainNode CurrentNode => currentNode;
    public TerrainNode DestinationNode => destinationNode;
    public bool HasCurrentNode => hasCurrentNode;
    public bool HasDestinationNode => hasDestinationNode;

    private void Awake()
    {
        if (meshGenerator == null)
            meshGenerator = GetComponent<MeshGenerator>();
    }

    private IEnumerator Start()
    {
        if (meshGenerator == null)
        {
            Debug.LogError("Pathfinding requires a MeshGenerator reference.", this);
            yield break;
        }

        yield return new WaitUntil(() => meshGenerator.isGenerated);

        grid = meshGenerator.TerrainNodes;

        if (inputCamera == null)
            inputCamera = Camera.main;

        if (!TryGetRandomWalkableNode(out currentNode))
        {
            Debug.LogWarning("No walkable terrain node was found for the prototype dog.", this);
            yield break;
        }

        startNodeX = currentNode.x;
        startNodeZ = currentNode.z;
        hasCurrentNode = true;

        if (dogVisual == null)
        {
            GameObject dogObject = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            dogObject.name = "Pathfinding Dog Prototype";
            dogVisual = dogObject.transform;
        }

        dogVisual.position = currentNode.worldPosition + Vector3.up;
    }

    private bool TryGetRandomWalkableNode(out TerrainNode node)
    {
        node = default;
        List<TerrainNode> walkableNodes = new List<TerrainNode>();

        for (int z = 0; z < grid.GetLength(1); z++)
        {
            for (int x = 0; x < grid.GetLength(0); x++)
            {
                if (grid[x, z].isWalkable)
                    walkableNodes.Add(grid[x, z]);
            }
        }

        if (walkableNodes.Count == 0)
            return false;

        node = walkableNodes[Random.Range(0, walkableNodes.Count)];
        return true;
    }

    private void Update()
    {
        if (grid == null || !hasCurrentNode || inputCamera == null)
            return;

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame &&
            TryGetClickedNode(out TerrainNode clickedNode))
        {
            Debug.Log($"Pathfinding received mouse click at screen position {Mouse.current.position.ReadValue()}.", this);

            if (clickedNode.isWalkable)
            {
                Debug.Log($"Pathfinding selected walkable node ({clickedNode.x}, {clickedNode.z}) at world position {clickedNode.worldPosition}.", this);
                destinationNode = clickedNode;
                hasDestinationNode = true;
                currentPath.Clear();
                pathIndex = 0;
                FindPath(currentNode, destinationNode, currentPath);

                if (currentPath.Count <= 1)
                {
                    currentNode = destinationNode;
                    startNodeX = currentNode.x;
                    startNodeZ = currentNode.z;
                    hasDestinationNode = false;
                    currentPath.Clear();
                }
            }
            else
            {
                Debug.Log($"Clicked node ({clickedNode.x}, {clickedNode.z}) is not walkable.", this);
            }
        }
        else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            Debug.LogWarning($"Pathfinding received a mouse click at {Mouse.current.position.ReadValue()}, but could not find a terrain node there.", this);
        }

        MoveDogAlongPath();
    }

    private bool TryGetClickedNode(out TerrainNode node)
    {
        node = default;

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        Ray ray = inputCamera.ScreenPointToRay(mousePosition);
        Plane fallbackPlane = new Plane(Vector3.up, meshGenerator.transform.position);
        if (!fallbackPlane.Raycast(ray, out float distance))
            return false;

        Vector3 mouseWorldPosition = ray.GetPoint(distance);
        Debug.Log($"Converted mouse position {mousePosition} to world position {mouseWorldPosition}.", this);
        return TryGetNearestNode(mouseWorldPosition, out node);
    }

    private bool TryGetNearestNode(Vector3 worldPosition, out TerrainNode node)
    {
        node = default;

        if (grid == null)
            return false;

        float closestDistance = float.PositiveInfinity;

        for (int z = 0; z < grid.GetLength(1); z++)
        {
            for (int x = 0; x < grid.GetLength(0); x++)
            {
                TerrainNode candidate = grid[x, z];
                Vector2 candidatePosition = new Vector2(
                    candidate.worldPosition.x,
                    candidate.worldPosition.z);
                Vector2 mousePosition = new Vector2(
                    worldPosition.x,
                    worldPosition.z);
                float distance = (candidatePosition - mousePosition).sqrMagnitude;

                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    node = candidate;
                }
            }
        }

        return !float.IsPositiveInfinity(closestDistance);
    }

    private void FindPath(TerrainNode start, TerrainNode goal, List<TerrainNode> result)
    {
        result.Clear();

        var open = new List<Vector2Int> { new Vector2Int(start.x, start.z) };
        var cameFrom = new Dictionary<Vector2Int, Vector2Int>();
        var costSoFar = new Dictionary<Vector2Int, float>
        {
            [new Vector2Int(start.x, start.z)] = 0f
        };

        Vector2Int goalCoordinates = new Vector2Int(goal.x, goal.z);

        while (open.Count > 0)
        {
            Vector2Int current = open[0];
            float currentPriority = GetPriority(current, goalCoordinates, costSoFar);

            for (int i = 1; i < open.Count; i++)
            {
                float priority = GetPriority(open[i], goalCoordinates, costSoFar);
                if (priority < currentPriority)
                {
                    current = open[i];
                    currentPriority = priority;
                }
            }

            open.Remove(current);

            if (current == goalCoordinates)
            {
                RebuildPath(cameFrom, current, result);
                return;
            }

            foreach (Vector2Int neighbour in GetNeighbours(current))
            {
                if (!TryGetNode(neighbour.x, neighbour.y, out TerrainNode neighbourNode) ||
                    !neighbourNode.isWalkable)
                    continue;

                float stepCost = neighbourNode.movementCost;
                if (neighbour.x != current.x && neighbour.y != current.y)
                    stepCost *= 1.4142135f;

                float newCost = costSoFar[current] + stepCost;
                if (!costSoFar.TryGetValue(neighbour, out float oldCost) || newCost < oldCost)
                {
                    costSoFar[neighbour] = newCost;
                    cameFrom[neighbour] = current;

                    if (!open.Contains(neighbour))
                        open.Add(neighbour);
                }
            }
        }

        Debug.LogWarning("No walkable path was found to the selected node.", this);
    }

    private float GetPriority(
        Vector2Int coordinates,
        Vector2Int goal,
        Dictionary<Vector2Int, float> costSoFar)
    {
        return costSoFar[coordinates] +
               Mathf.Abs(coordinates.x - goal.x) +
               Mathf.Abs(coordinates.y - goal.y);
    }

    private IEnumerable<Vector2Int> GetNeighbours(Vector2Int coordinates)
    {
        for (int zOffset = -1; zOffset <= 1; zOffset++)
        {
            for (int xOffset = -1; xOffset <= 1; xOffset++)
            {
                if (xOffset == 0 && zOffset == 0)
                    continue;

                bool diagonal = xOffset != 0 && zOffset != 0;
                if (diagonal &&
                    (!IsWalkable(coordinates.x + xOffset, coordinates.y) ||
                     !IsWalkable(coordinates.x, coordinates.y + zOffset)))
                    continue;

                yield return new Vector2Int(
                    coordinates.x + xOffset,
                    coordinates.y + zOffset);
            }
        }
    }

    private bool IsWalkable(int x, int z)
    {
        return TryGetNode(x, z, out TerrainNode node) && node.isWalkable;
    }

    private void RebuildPath(
        Dictionary<Vector2Int, Vector2Int> cameFrom,
        Vector2Int current,
        List<TerrainNode> result)
    {
        result.Add(grid[current.x, current.y]);

        while (cameFrom.TryGetValue(current, out Vector2Int previous))
        {
            current = previous;
            result.Add(grid[current.x, current.y]);
        }

        result.Reverse();
        pathIndex = result.Count > 1 ? 1 : result.Count;
    }

    private void MoveDogAlongPath()
    {
        if (!hasDestinationNode || pathIndex >= currentPath.Count || dogVisual == null)
            return;

        Vector3 targetPosition = currentPath[pathIndex].worldPosition + Vector3.up;
        dogVisual.position = Vector3.MoveTowards(
            dogVisual.position,
            targetPosition,
            dogSpeed * Time.deltaTime);

        if (Vector3.Distance(dogVisual.position, targetPosition) > 0.001f)
            return;

        pathIndex++;
        if (pathIndex < currentPath.Count)
            return;

        currentNode = destinationNode;
        startNodeX = currentNode.x;
        startNodeZ = currentNode.z;
        hasDestinationNode = false;
        currentPath.Clear();
    }

    public bool TryGetNode(int x, int z, out TerrainNode node)
    {
        node = default;

        if (grid == null || x < 0 || z < 0 ||
            x >= grid.GetLength(0) || z >= grid.GetLength(1))
            return false;

        node = grid[x, z];
        return true;
    }

}
