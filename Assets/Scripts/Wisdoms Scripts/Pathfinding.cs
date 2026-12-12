#nullable enable
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

public class Pathfinding : MonoBehaviour
{
    // Inspector references and runtime state
    [SerializeField]
    private MeshGenerator? meshGenerator = null;

    [SerializeField]
    private Transform? AI_Dog = null;

    [SerializeField]
    private Camera? raycastCamera = null;

    [SerializeField, Min(0.01f)]
    private float terrainNodeMarkerSize = 0.25f;

    [SerializeField, Min(0.1f)]
    private float dogMoveSpeed = 4f;

    private TerrainNode[,]? nodes = null;
    private GameObject? terrainNodeMarkers;
    private GameObject? clickMarker;
    private MeshCollider? terrainCollider;
    private Mesh? terrainNodeCubeMesh;
    private Material? terrainNodeBaseMaterial;
    private readonly List<GameObject> walkableMarkerGroups = new List<GameObject>();
    private readonly List<Mesh> walkableMarkerMeshes = new List<Mesh>();
    private readonly List<Material> walkableMarkerMaterials = new List<Material>();
    private bool hasPlacedInitialDog;
    private bool hasInitialisedDogVisual;
    private Coroutine? dogMovementRoutine;

    // Initial setup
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

    // Read terrain clicks and send the dog toward the selected walkable node.
    // Click handling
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

    // Terrain node lookup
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

    // Runtime terrain node markers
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

    // Dog placement, movement, and fallback visual
    private void InitialiseDogStartPoint()
    {
        if (hasPlacedInitialDog || nodes == null)
            return;

        CreateDogVisual();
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

    private void MoveDogToNode(TerrainNode destinationNode, bool instant = false)
    {
        CreateDogVisual();
        if (AI_Dog == null)
            return;

        if (dogMovementRoutine != null)
        {
            StopCoroutine(dogMovementRoutine);
            dogMovementRoutine = null;
        }

        if (instant)
        {
            AI_Dog.position = destinationNode.worldPosition;
            RefreshWalkableNodeMarkers(GetNeighbours(destinationNode, walkableOnly: true));
            return;
        }

        dogMovementRoutine = StartCoroutine(MoveDogAlongNodes(destinationNode));
    }

    // Advance through the walkable grid one neighbouring node at a time.
    private IEnumerator MoveDogAlongNodes(TerrainNode destinationNode)
    {
        if (AI_Dog == null)
            yield break;

        TerrainNode? currentNode = FindClosestNode(AI_Dog.position, walkableOnly: true);
        if (!currentNode.HasValue)
        {
            Debug.LogWarning("[PATHFINDER] Could not find a walkable node to start dog movement.", this);
            dogMovementRoutine = null;
            yield break;
        }

        while (currentNode.Value.x != destinationNode.x || currentNode.Value.z != destinationNode.z)
        {
            TerrainNode current = currentNode.Value;
            float currentDistance = (destinationNode.worldPosition - current.worldPosition).sqrMagnitude;
            TerrainNode? nextNode = null;
            float closestDistance = currentDistance;

            foreach (TerrainNode neighbour in GetNeighbours(current, walkableOnly: true))
            {
                float distance = (destinationNode.worldPosition - neighbour.worldPosition).sqrMagnitude;
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    nextNode = neighbour;
                }
            }

            if (!nextNode.HasValue)
            {
                Debug.LogWarning(
                    $"[PATHFINDER] No closer walkable neighbour is available from ({current.x}, {current.z}) to ({destinationNode.x}, {destinationNode.z}).",
                    this);
                dogMovementRoutine = null;
                yield break;
            }

            Vector3 stepDestination = nextNode.Value.worldPosition;
            while (AI_Dog != null && (AI_Dog.position - stepDestination).sqrMagnitude > 0.0001f)
            {
                AI_Dog.position = Vector3.MoveTowards(
                    AI_Dog.position,
                    stepDestination,
                    dogMoveSpeed * Time.deltaTime);
                yield return null;
            }

            if (AI_Dog == null)
            {
                dogMovementRoutine = null;
                yield break;
            }

            AI_Dog.position = stepDestination;
            currentNode = nextNode;
            RefreshWalkableNodeMarkers(GetNeighbours(currentNode.Value, walkableOnly: true));
        }

        dogMovementRoutine = null;
    }

    // Create a fallback dog visual when no rendered model is assigned.
    private void CreateDogVisual()
    {
        if (hasInitialisedDogVisual)
            return;

        if (AI_Dog == null)
            AI_Dog = new GameObject("AI_Dog").transform;

        if (AI_Dog.GetComponentInChildren<Renderer>(true) == null)
        {
            GameObject dogVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dogVisual.name = "AI_DogVisual";
            dogVisual.transform.SetParent(AI_Dog, false);
            dogVisual.transform.localPosition = Vector3.zero;
            dogVisual.transform.localRotation = Quaternion.identity;
            dogVisual.transform.localScale = Vector3.one * 2f;

            Collider dogCollider = dogVisual.GetComponent<Collider>();
            if (dogCollider != null)
                dogCollider.enabled = false;

            dogVisual.GetComponent<Renderer>().material.color = new Color(0.65f, 0.42f, 0.25f);
        }

        hasInitialisedDogVisual = true;
    }

    // Neighbour selection and walkable-marker highlighting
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

    // Rebuild walkable markers to show the current neighbour distance rank.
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

        List<CombineInstance>[] markerMeshes = new List<CombineInstance>[neighbours.Count + 1];
        for (int i = 0; i < markerMeshes.Length; i++)
            markerMeshes[i] = new List<CombineInstance>();

        foreach (TerrainNode node in nodes)
        {
            if (!node.isWalkable)
                continue;

            int key = node.x * gridDepth + node.z;
            int markerGroupIndex = neighbourRanks.TryGetValue(key, out int rank) ? rank : 0;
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

            Color colour = i == 0
                ? Color.yellow
                : Color.Lerp(Color.green, Color.blue, (float)(i - 1) / Mathf.Max(1, neighbours.Count - 1));
            Mesh combinedMesh = new Mesh
            {
                name = i == 0 ? "WalkableNodeMarkers" : $"NeighbourNodeMarkers_{i}",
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
