#nullable enable
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

[RequireComponent(typeof(MeshGenerator))]
public class Pathfinding : MonoBehaviour
{
    [SerializeField]
    private MeshGenerator? meshGenerator = null;

    [SerializeField]
    private Transform? AI_Dog = null;

    private TerrainNode[,]? nodes = null;

    

    private void Awake()
    {
        meshGenerator = GetComponent<MeshGenerator>();
    }

    private GameObject? clickMarker;
    private GameObject? closestNodeMarker;

    private void ShowMarker(
        ref GameObject? marker,
        string markerName,
        Vector3 position,
        Color colour,
        float size)
    {
        if (marker == null)
        {
            marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            marker.name = markerName;

            Collider markerCollider = marker.GetComponent<Collider>();
            if (markerCollider != null)
                Destroy(markerCollider);
        }

        marker.transform.position = position;
        marker.transform.localScale = Vector3.one * size;
        marker.GetComponent<Renderer>().material.color = colour;
    }

    private void Start()
    {
    }

    private void Update()
    {
        if (Mouse.current.leftButton.wasPressedThisFrame && GetListOfTerrainNodes())
        {
            Debug.Log("Left mouse button clicked.");
            // Find the closest node to the mouse click position
            Vector2 mousePosition = Mouse.current.position.ReadValue();
            Ray ray = Camera.main.ScreenPointToRay(mousePosition);
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                Vector3 worldPosition = hit.point;
                TerrainNode? closestNode = FindClosestNode(hit.point);
                Debug.Log($"Closest Node: {closestNode?.worldPosition}");
            }
            else
            {
                Debug.Log("No hit detected.");
            }
        }
    }
    private bool GetListOfTerrainNodes()
    {
        if (meshGenerator?.isGenerated == false)
        {
            Debug.LogWarning("MeshGenerator is not assigned.");
            return false;
        }
        nodes = meshGenerator?.TerrainNodes;
        Debug.Log($"[PATHFINDER] Number of terrain nodes: {nodes?.Length}");
        return true;
    }
    
    private TerrainNode? FindClosestNode(Vector3 position)
    {
        Debug.Log($"Finding closest node to position: {position}");

        TerrainNode? closestNode = null;
        float closestDistance = Mathf.Infinity;

        if (nodes == null)
        {
            Debug.LogWarning("Terrain nodes are not initialized.");
            return null;
        }

        foreach (TerrainNode node in nodes)
        {
            float distance = Vector3.Distance(position, node.worldPosition);
            if (distance < closestDistance)
            {
                closestDistance = distance;
                closestNode = node;
            }
        }

        return closestNode;
    }

    private void DrawGizmoAt(Vector3 position)
    {
        Gizmos.color = Color.red;
        Gizmos.DrawSphere(position, 0.5f);
    }





}
