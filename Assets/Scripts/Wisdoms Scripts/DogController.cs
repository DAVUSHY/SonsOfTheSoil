#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DogController : MonoBehaviour
{
    // Movement state and notification for the pathfinder's node markers.
    private float moveSpeed = 0f;
    private bool hasInitialisedVisual;
    private Coroutine? movementRoutine;

    public event Action<TerrainNode>? NodeReached;

    // Set movement speed and create a fallback model if no renderer is present.
    public void Initialise(float speed)
    {
        moveSpeed = Mathf.Max(0.1f, speed);
        CreateDogVisual();
    }

    // Stop any active route and place the dog directly on a node.
    public void PlaceAt(Vector3 position)
    {
        StopFollowingPath();
        transform.position = position;
    }

    // Replace the current movement with a new path supplied by Pathfinder.
    public void FollowPath(List<TerrainNode> path)
    {
        StopFollowingPath();
        movementRoutine = StartCoroutine(MoveAlongPath(path));
    }

    // Cancel movement so a newer destination can take over immediately.
    public void StopFollowingPath()
    {
        if (movementRoutine == null)
            return;

        StopCoroutine(movementRoutine);
        movementRoutine = null;
    }

    // Move through each node in order and notify Pathfinder after each step.
    private IEnumerator MoveAlongPath(List<TerrainNode> path)
    {
        for (int i = 1; i < path.Count; i++)
        {
            TerrainNode destinationNode = path[i];
            Vector3 stepDestination = destinationNode.worldPosition;

            // Higher movement costs reduce the dog's speed on this node.
            float terrainSpeed = moveSpeed;
            if (float.IsFinite(destinationNode.movementCost)
                && destinationNode.movementCost > 0f)
            {
                terrainSpeed = moveSpeed * (1f - (moveSpeed * destinationNode.movementCost / 100f));
            }

            // Repeat until this node's position is reached.
            while ((transform.position - stepDestination).sqrMagnitude > 0.0001f)
            {
                // Rotate toward the next position before and during movement.
                Vector3 direction = stepDestination - transform.position;
                if (direction.sqrMagnitude > 0.0001f)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation,
                        targetRotation,
                        360f * Time.deltaTime);
                }

                transform.position = Vector3.MoveTowards(
                    transform.position,
                    stepDestination,
                    terrainSpeed * Time.deltaTime);
                yield return null;
            }

            // Snap exactly onto the node and update nearby path markers.
            transform.position = stepDestination;
            NodeReached?.Invoke(destinationNode);
        }

        movementRoutine = null;
    }

    // Build a simple sphere visual only when the assigned dog has no rendered model.
    private void CreateDogVisual()
    {
        if (hasInitialisedVisual)
            return;

        if (GetComponentInChildren<Renderer>(true) == null)
        {
            GameObject dogVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dogVisual.name = "AI_DogVisual";
            dogVisual.transform.SetParent(transform, false);
            dogVisual.transform.localPosition = Vector3.zero;
            dogVisual.transform.localRotation = Quaternion.identity;
            dogVisual.transform.localScale = Vector3.one * 2f;

            Collider? dogCollider = dogVisual.GetComponent<Collider>();
            if (dogCollider != null)
                dogCollider.enabled = false;

            Renderer? dogRenderer = dogVisual.GetComponent<Renderer>();
            if (dogRenderer != null)
                dogRenderer.material.color = new Color(0.65f, 0.42f, 0.25f);
        }

        hasInitialisedVisual = true;
    }
}
