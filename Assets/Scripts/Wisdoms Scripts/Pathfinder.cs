#nullable enable
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class Pathfinder : MonoBehaviour
{
    // Scene references and inspector settings
    [SerializeField]
    private MeshGenerator? meshGenerator = null;

    [SerializeField]
    private UnityEngine.Transform? AI_Dog = null;

    [SerializeField]
    private Camera? raycastCamera = null;

    [SerializeField, Min(0.01f)]
    private float terrainNodeMarkerSize = 0.25f;

    [SerializeField]
    private bool visualizePathSearch;

    [SerializeField, Min(0.1f)]
    private float dogMoveSpeed = 4f;

    // Cached terrain data and runtime objects
    private TerrainNode[,]? nodes = null;
    private GameObject? terrainNodeMarkers;
    private GameObject? clickMarker;
    private MeshCollider? terrainCollider;
    private Mesh? terrainNodeCubeMesh;
    private Material? terrainNodeBaseMaterial;
    private DogController? dogController;
    private Coroutine? pathSearchRoutine;
    private bool hasPlacedInitialDog;

    // Search state is used to colour explored, pending, and final-path nodes.
    private readonly HashSet<int> searchFrontierNodeKeys = new HashSet<int>();
    private readonly HashSet<int> searchedNodeKeys = new HashSet<int>();
    private readonly HashSet<int> searchPathNodeKeys = new HashSet<int>();
    private List<TerrainNode>? pathSearchResult;

    // Marker resources are tracked so old meshes and materials can be released on refresh.
    private readonly List<GameObject> walkableMarkerGroups = new List<GameObject>();
    private readonly List<Mesh> walkableMarkerMeshes = new List<Mesh>();
    private readonly List<Material> walkableMarkerMaterials = new List<Material>();

    // Setup and input
    private void Awake()
    {
        if (meshGenerator == null)
            meshGenerator = GetComponent<MeshGenerator>();

        if (raycastCamera == null)
            raycastCamera = GetComponent<Camera>();

        if (raycastCamera == null)
            raycastCamera = Camera.main;

        if (meshGenerator == null)
        {
            Debug.LogError("[PATHFINDER] Pathfinding needs a MeshGenerator reference.", this);
            return;
        }

        terrainCollider = meshGenerator.GetComponent<MeshCollider>();
        if (terrainCollider == null)
            Debug.LogError("[PATHFINDER] The assigned terrain MeshGenerator needs a MeshCollider for terrain clicks.", meshGenerator);
    }

    // Turn a terrain click into a destination node and request a route for the dog.
    private void Update()
    {
        UpdateTerrainNodeMarkers();

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (!GetListOfTerrainNodes())
            return;

        if (terrainCollider == null)
            return;

        if (raycastCamera == null)
        {
            Debug.LogWarning("[PATHFINDER] Cannot select terrain because no raycast camera is assigned.", this);
            return;
        }

        Ray ray = raycastCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
        if (!terrainCollider.Raycast(ray, out RaycastHit hit, Mathf.Infinity))
        {
            Debug.Log("[PATHFINDER] No terrain hit detected.");
            return;
        }

        ShowMarker(ref clickMarker, "ClickMarker", hit.point, Color.red, 0.4f);
        TerrainNode? closestNode = FindClosestNode(hit.point, walkableOnly: true);
        Debug.Log("[PATHFINDER] Closest walkable node: " + closestNode?.worldPosition);
        if (!closestNode.HasValue)
            return;

        MoveDogToNode(closestNode.Value);
    }

    // Reuse a runtime marker for click feedback.
    private void ShowMarker(
        ref GameObject? marker,
        string markerName,
        Vector3 position,
        Color colour,
        float size)
    {
        if (marker == null)
        {
            Debug.Log("[PATHFINDER] Creating marker: " + markerName);
            marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = markerName;

            Collider markerCollider = marker.GetComponent<Collider>();
            if (markerCollider != null)
                markerCollider.enabled = false;

            marker.GetComponent<Renderer>().material.color = colour;
        }

        marker.SetActive(true);
        marker.transform.position = position;
        marker.transform.localScale = Vector3.one * size;
    }

    // Cache the generated terrain grid before running node lookups or a search.
    private bool GetListOfTerrainNodes()
    {
        if (meshGenerator == null)
        {
            Debug.LogWarning("[PATHFINDER] MeshGenerator is not assigned.", this);
            return false;
        }

        if (!meshGenerator.isGenerated)
        {
            Debug.LogWarning("[PATHFINDER] Terrain has not finished generating.", meshGenerator);
            return false;
        }

        nodes = meshGenerator.TerrainNodes;
        if (nodes == null || nodes.Length == 0)
        {
            Debug.LogWarning("[PATHFINDER] Terrain nodes are not initialised.", meshGenerator);
            return false;
        }

        Debug.Log("[PATHFINDER] Number of terrain nodes: " + nodes.Length);
        return true;
    }

    // Return the nearest node, optionally ignoring blocked terrain.
    private TerrainNode? FindClosestNode(Vector3 position, bool walkableOnly = false)
    {
        TerrainNode? closestNode = null;
        float closestDistance = Mathf.Infinity;

        if (nodes == null)
        {
            Debug.LogWarning("[PATHFINDER] Terrain nodes are not initialised.", this);
            return null;
        }

        foreach (TerrainNode node in nodes)
        {
            if (walkableOnly && !node.isWalkable)
                continue;

            float distance = (position - node.worldPosition).sqrMagnitude;
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestNode = node;
            }
        }

        return closestNode;
    }

    // Create the shared marker mesh and refresh node highlights when the terrain is ready.
    private void UpdateTerrainNodeMarkers()
    {
        if (meshGenerator == null || !meshGenerator.isGenerated)
            return;

        nodes = meshGenerator.TerrainNodes;
        if (nodes == null || nodes.Length == 0)
            return;

        if (terrainNodeMarkers != null)
        {
            InitialiseDogStartPoint();
            return;
        }

        GameObject cubeTemplate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        terrainNodeCubeMesh = cubeTemplate.GetComponent<MeshFilter>().sharedMesh;
        terrainNodeBaseMaterial = new Material(cubeTemplate.GetComponent<Renderer>().sharedMaterial);

        terrainNodeMarkers = new GameObject("TerrainNodeMarkers");
        CreateNodeMarkerGroup(terrainNodeCubeMesh, terrainNodeBaseMaterial, false, Color.black, "BlockedNodeMarkers");
        RefreshWalkableNodeMarkers(new List<TerrainNode>());

        cubeTemplate.SetActive(false);
        Destroy(cubeTemplate);
        InitialiseDogStartPoint();
    }

    // Combine nodes of one walkability type into a single rendered mesh.
    private void CreateNodeMarkerGroup(
        Mesh cubeMesh,
        Material baseMaterial,
        bool walkable,
        Color colour,
        string groupName)
    {
        if (nodes == null || terrainNodeMarkers == null)
            return;

        List<CombineInstance> markerMeshes = new List<CombineInstance>();
        foreach (TerrainNode node in nodes)
        {
            if (node.isWalkable != walkable)
                continue;

            markerMeshes.Add(new CombineInstance
            {
                mesh = cubeMesh,
                transform = Matrix4x4.TRS(
                    node.worldPosition,
                    Quaternion.identity,
                    Vector3.one * terrainNodeMarkerSize)
            });
        }

        if (markerMeshes.Count == 0)
            return;

        Mesh combinedMesh = new Mesh
        {
            name = groupName,
            indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
        };
        combinedMesh.CombineMeshes(markerMeshes.ToArray(), true, true);

        GameObject markerGroup = new GameObject(groupName);
        markerGroup.transform.SetParent(terrainNodeMarkers.transform, false);
        markerGroup.AddComponent<MeshFilter>().sharedMesh = combinedMesh;

        Material markerMaterial = new Material(baseMaterial)
        {
            color = colour
        };
        MeshRenderer markerRenderer = markerGroup.AddComponent<MeshRenderer>();
        markerRenderer.sharedMaterial = markerMaterial;
        markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        markerRenderer.receiveShadows = false;
    }

    // Dog setup and movement requests
    private void InitialiseDogStartPoint()
    {
        if (hasPlacedInitialDog || nodes == null)
            return;

        EnsureDogController();

        TerrainNode centreNode = nodes[nodes.GetLength(0) / 2, nodes.GetLength(1) / 2];
        TerrainNode? startingNode = FindClosestNode(centreNode.worldPosition, walkableOnly: true);
        if (!startingNode.HasValue)
        {
            Debug.LogError("[PATHFINDER] No walkable terrain node is available for the AI dog.", meshGenerator);
            return;
        }

        MoveDogToNode(startingNode.Value, instant: true);
        hasPlacedInitialDog = true;
    }

    // Reuse the assigned dog or create one, then ensure it has its movement component.
    private void EnsureDogController()
    {
        if (AI_Dog == null)
            AI_Dog = new GameObject("AI_Dog").transform;

        dogController = AI_Dog.GetComponent<DogController>();
        if (dogController == null)
            dogController = AI_Dog.gameObject.AddComponent<DogController>();

        dogController.Initialise(dogMoveSpeed);
        dogController.NodeReached -= OnDogNodeReached;
        dogController.NodeReached += OnDogNodeReached;
    }

    // Find a route to the destination and hand it to DogController to follow.
    private void MoveDogToNode(TerrainNode destinationNode, bool instant = false)
    {
        EnsureDogController();

        if (pathSearchRoutine != null)
        {
            StopCoroutine(pathSearchRoutine);
            pathSearchRoutine = null;
        }
        dogController!.StopFollowingPath();

        if (instant)
        {
            dogController.PlaceAt(destinationNode.worldPosition);
            RefreshWalkableNodeMarkers(GetNeighbours(destinationNode, walkableOnly: true));
            return;
        }

        TerrainNode? startNode = FindClosestNode(dogController.transform.position, walkableOnly: true);
        if (!startNode.HasValue)
        {
            Debug.LogWarning("[PATHFINDER] Could not find a walkable node to start dog movement.", this);
            return;
        }

        pathSearchRoutine = StartCoroutine(SearchAndMoveDog(startNode.Value, destinationNode));
    }

    // Wait for the search to finish, then give the resulting route to the dog.
    private IEnumerator SearchAndMoveDog(TerrainNode startNode, TerrainNode destinationNode)
    {
        pathSearchResult = null;
        yield return PathSearch(startNode, destinationNode);

        if (pathSearchResult == null || pathSearchResult.Count == 0)
        {
            Debug.LogWarning(
                $"[PATHFINDER] No walkable path is available from ({startNode.x}, {startNode.z}) to ({destinationNode.x}, {destinationNode.z}).",
                this);
            pathSearchRoutine = null;
            yield break;
        }

        dogController!.FollowPath(pathSearchResult);
        pathSearchRoutine = null;
    }

    // Keep nearby-node highlights following the dog as it moves.
    private void OnDogNodeReached(TerrainNode node)
    {
        RefreshWalkableNodeMarkers(GetNeighbours(node, walkableOnly: true));
    }

    // Dijkstra's algorithm expands the lowest-cost node until it reaches the destination.
    // Visualization yields between steps; disabling it lets the search finish immediately.
    private IEnumerator PathSearch(TerrainNode startNode, TerrainNode destinationNode)
    {
        pathSearchResult = new List<TerrainNode>();
        searchFrontierNodeKeys.Clear();
        searchedNodeKeys.Clear();
        searchPathNodeKeys.Clear();

        if (nodes == null || !startNode.isWalkable || !destinationNode.isWalkable)
            yield break;

        bool visualizeSearch = visualizePathSearch;
        if (!visualizeSearch)
            RefreshWalkableNodeMarkers(new List<TerrainNode>());

        int gridDepth = nodes.GetLength(1);
        // Flatten each 2D grid coordinate into a dictionary key.
        int startKey = startNode.x * gridDepth + startNode.z;
        int destinationKey = destinationNode.x * gridDepth + destinationNode.z;
        List<TerrainNode> frontier = new List<TerrainNode> { startNode };
        Dictionary<int, float> pathCosts = new Dictionary<int, float> { [startKey] = 0f };
        Dictionary<int, int> previousNodes = new Dictionary<int, int>();
        if (visualizeSearch)
            searchFrontierNodeKeys.Add(startKey);
        System.Diagnostics.Stopwatch? searchTimer = visualizeSearch ? null : System.Diagnostics.Stopwatch.StartNew();
        int expandedNodeCount = 0;

        while (frontier.Count > 0)
        {
            // Pick the pending node with the smallest known travel cost.
            int lowestCostIndex = 0;
            int currentKey = frontier[0].x * gridDepth + frontier[0].z;
            for (int i = 1; i < frontier.Count; i++)
            {
                TerrainNode candidate = frontier[i];
                int candidateKey = candidate.x * gridDepth + candidate.z;
                if (pathCosts[candidateKey] < pathCosts[currentKey])
                {
                    lowestCostIndex = i;
                    currentKey = candidateKey;
                }
            }

            TerrainNode currentNode = frontier[lowestCostIndex];
            frontier.RemoveAt(lowestCostIndex);
            expandedNodeCount++;
            if (visualizeSearch)
            {
                searchFrontierNodeKeys.Remove(currentKey);
                searchedNodeKeys.Add(currentKey);
            }

            if (currentKey == destinationKey)
            {
                if (visualizeSearch)
                {
                    RefreshWalkableNodeMarkers(new List<TerrainNode>());
                    yield return null;
                }
                break;
            }

            // Update neighbours when this route offers a cheaper way to reach them.
            foreach (TerrainNode neighbour in GetNeighbours(currentNode, walkableOnly: true))
            {
                float stepCost = Vector3.Distance(currentNode.worldPosition, neighbour.worldPosition) * neighbour.movementCost;
                if (float.IsNaN(stepCost) || float.IsInfinity(stepCost))
                    continue;

                int neighbourKey = neighbour.x * gridDepth + neighbour.z;
                float newCost = pathCosts[currentKey] + stepCost;
                if (pathCosts.TryGetValue(neighbourKey, out float existingCost) && newCost >= existingCost)
                    continue;

                pathCosts[neighbourKey] = newCost;
                previousNodes[neighbourKey] = currentKey;
                if (!frontier.Exists(node => node.x * gridDepth + node.z == neighbourKey))
                    frontier.Add(neighbour);
                if (visualizeSearch)
                    searchFrontierNodeKeys.Add(neighbourKey);
            }

            if (visualizeSearch)
            {
                RefreshWalkableNodeMarkers(new List<TerrainNode>());
                yield return null;
            }
        }

        if (pathCosts.ContainsKey(destinationKey))
        {
            // Follow parent links from the destination back to the start, then reverse.
            int pathKey = destinationKey;
            pathSearchResult.Add(nodes[pathKey / gridDepth, pathKey % gridDepth]);
            if (visualizeSearch)
                searchPathNodeKeys.Add(pathKey);
            while (pathKey != startKey)
            {
                pathKey = previousNodes[pathKey];
                pathSearchResult.Add(nodes[pathKey / gridDepth, pathKey % gridDepth]);
                if (visualizeSearch)
                    searchPathNodeKeys.Add(pathKey);
            }

            pathSearchResult.Reverse();
        }

        if (visualizeSearch)
        {
            RefreshWalkableNodeMarkers(new List<TerrainNode>());
        }
        else
        {
            searchTimer!.Stop();
            UnityEngine.Debug.Log($"[PATHFINDER] Path search took {searchTimer.Elapsed.TotalMilliseconds:F3} ms and expanded {expandedNodeCount} nodes.", this);
        }
    }

    // Grid neighbours and marker visualization
    private List<TerrainNode> GetNeighbours(TerrainNode centreNode, bool walkableOnly = false)
    {
        List<TerrainNode> neighbours = new List<TerrainNode>(8);
        if (nodes == null)
        {
            Debug.LogWarning("[PATHFINDER] Terrain nodes are not initialised.", this);
            return neighbours;
        }

        for (int xOffset = -1; xOffset <= 1; xOffset++)
        {
            for (int zOffset = -1; zOffset <= 1; zOffset++)
            {
                if (xOffset == 0 && zOffset == 0)
                    continue;

                int x = centreNode.x + xOffset;
                int z = centreNode.z + zOffset;
                if (x < 0 || x >= nodes.GetLength(0) || z < 0 || z >= nodes.GetLength(1))
                    continue;

                TerrainNode neighbour = nodes[x, z];
                if (walkableOnly && !neighbour.isWalkable)
                    continue;

                neighbours.Add(neighbour);
            }
        }

        neighbours.Sort((a, b) =>
            (centreNode.worldPosition - a.worldPosition).sqrMagnitude.CompareTo(
                (centreNode.worldPosition - b.worldPosition).sqrMagnitude));
        return neighbours;
    }

    // Rebuild markers, applying search-state colours before neighbour-rank colours.
    private void RefreshWalkableNodeMarkers(List<TerrainNode> neighbours)
    {
        if (nodes == null || terrainNodeMarkers == null || terrainNodeCubeMesh == null || terrainNodeBaseMaterial == null)
            return;

        foreach (GameObject markerGroup in walkableMarkerGroups)
            Destroy(markerGroup);
        foreach (Mesh markerMesh in walkableMarkerMeshes)
            Destroy(markerMesh);
        foreach (Material markerMaterial in walkableMarkerMaterials)
            Destroy(markerMaterial);

        walkableMarkerGroups.Clear();
        walkableMarkerMeshes.Clear();
        walkableMarkerMaterials.Clear();

        int gridDepth = nodes.GetLength(1);
        Dictionary<int, int> neighbourRanks = new Dictionary<int, int>();
        for (int i = 0; i < neighbours.Count; i++)
            neighbourRanks[neighbours[i].x * gridDepth + neighbours[i].z] = i + 1;

        int searchStateStartIndex = neighbours.Count + 1;
        List<CombineInstance>[] markerMeshes = new List<CombineInstance>[neighbours.Count + 4];
        for (int i = 0; i < markerMeshes.Length; i++)
            markerMeshes[i] = new List<CombineInstance>();

        foreach (TerrainNode node in nodes)
        {
            if (!node.isWalkable)
                continue;

            int key = node.x * gridDepth + node.z;
            int markerGroupIndex = neighbourRanks.TryGetValue(key, out int rank) ? rank : 0;
            // Search-state highlights take priority over the normal walkability colours.
            if (searchPathNodeKeys.Contains(key))
                markerGroupIndex = searchStateStartIndex + 2;
            else if (searchFrontierNodeKeys.Contains(key))
                markerGroupIndex = searchStateStartIndex + 1;
            else if (searchedNodeKeys.Contains(key))
                markerGroupIndex = searchStateStartIndex;

            markerMeshes[markerGroupIndex].Add(new CombineInstance
            {
                mesh = terrainNodeCubeMesh,
                transform = Matrix4x4.TRS(
                    node.worldPosition,
                    Quaternion.identity,
                    Vector3.one * terrainNodeMarkerSize)
            });
        }

        for (int i = 0; i < markerMeshes.Length; i++)
        {
            if (markerMeshes[i].Count == 0)
                continue;

            Color colour;
            string groupName;
            if (i == searchStateStartIndex)
            {
                colour = new Color(1f, 0.35f, 0f);
                groupName = "SearchExploredNodes";
            }
            else if (i == searchStateStartIndex + 1)
            {
                colour = Color.cyan;
                groupName = "SearchFrontierNodes";
            }
            else if (i == searchStateStartIndex + 2)
            {
                colour = Color.magenta;
                groupName = "SearchPathNodes";
            }
            else
            {
                colour = i == 0
                    ? Color.yellow
                    : Color.Lerp(Color.green, Color.blue, (float)(i - 1) / Mathf.Max(1, neighbours.Count - 1));
                groupName = i == 0 ? "WalkableNodeMarkers" : $"NeighbourNodeMarkers_{i}";
            }

            Mesh combinedMesh = new Mesh
            {
                name = groupName,
                indexFormat = UnityEngine.Rendering.IndexFormat.UInt32
            };
            combinedMesh.CombineMeshes(markerMeshes[i].ToArray(), true, true);

            GameObject markerGroup = new GameObject(combinedMesh.name);
            markerGroup.transform.SetParent(terrainNodeMarkers.transform, false);
            markerGroup.AddComponent<MeshFilter>().sharedMesh = combinedMesh;

            Material markerMaterial = new Material(terrainNodeBaseMaterial)
            {
                color = colour
            };
            MeshRenderer markerRenderer = markerGroup.AddComponent<MeshRenderer>();
            markerRenderer.sharedMaterial = markerMaterial;
            markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            markerRenderer.receiveShadows = false;

            walkableMarkerGroups.Add(markerGroup);
            walkableMarkerMeshes.Add(combinedMesh);
            walkableMarkerMaterials.Add(markerMaterial);
        }
    }
}
