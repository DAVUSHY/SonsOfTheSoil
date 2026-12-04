using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class DebugCameraController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 20f;
    [SerializeField] private float fastMoveMultiplier = 3f;
    [SerializeField] private float verticalMoveSpeed = 20f;

    [Header("Look")]
    [SerializeField] private float lookSensitivity = 0.15f;
    [SerializeField] private float minPitch = -89f;
    [SerializeField] private float maxPitch = 89f;

    [Header("Optional Start Position")]
    [SerializeField] private bool moveToTerrainOnStart;
    [SerializeField] private float terrainHeightOffset = 30f;

    private float yaw;
    private float pitch;

    private void Start()
    {
        Vector3 initialRotation = transform.eulerAngles;
        yaw = initialRotation.y;
        pitch = initialRotation.x;

        if (pitch > 180f)
            pitch -= 360f;

        if (moveToTerrainOnStart)
            MoveToTerrain();
    }

    private void Update()
    {
        if (Keyboard.current == null || Mouse.current == null)
            return;

        HandleLook();
        HandleMovement();

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void HandleMovement()
    {
        Vector2 movementInput = Vector2.zero;

        if (Keyboard.current.wKey.isPressed)
            movementInput.y += 1f;
        if (Keyboard.current.sKey.isPressed)
            movementInput.y -= 1f;
        if (Keyboard.current.dKey.isPressed)
            movementInput.x += 1f;
        if (Keyboard.current.aKey.isPressed)
            movementInput.x -= 1f;

        float verticalInput = 0f;
        if (Keyboard.current.eKey.isPressed)
            verticalInput += 1f;
        if (Keyboard.current.qKey.isPressed)
            verticalInput -= 1f;

        float speed = moveSpeed;
        if (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)
            speed *= fastMoveMultiplier;

        float scrollInput = Mouse.current.scroll.ReadValue().y;
        if (Mathf.Abs(scrollInput) > 0.01f)
            speed = Mathf.Max(1f, speed + scrollInput * 0.01f);

        Vector3 horizontalMovement =
            transform.forward * movementInput.y +
            transform.right * movementInput.x;

        if (horizontalMovement.sqrMagnitude > 1f)
            horizontalMovement.Normalize();

        Vector3 movement = horizontalMovement * speed +
                           Vector3.up * verticalInput * verticalMoveSpeed;

        transform.position += movement * Time.deltaTime;
    }

    private void HandleLook()
    {
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (!Mouse.current.rightButton.isPressed)
            return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        yaw += mouseDelta.x * lookSensitivity;
        pitch -= mouseDelta.y * lookSensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void MoveToTerrain()
    {
        MeshGenerator meshGenerator = FindFirstObjectByType<MeshGenerator>();
        if (meshGenerator == null || !meshGenerator.isGenerated)
            return;

        TerrainNode[,] nodes = meshGenerator.TerrainNodes;
        TerrainNode centreNode = nodes[nodes.GetLength(0) / 2, nodes.GetLength(1) / 2];

        transform.position = centreNode.worldPosition + Vector3.up * terrainHeightOffset;
        transform.LookAt(centreNode.worldPosition);

        Vector3 rotation = transform.eulerAngles;
        yaw = rotation.y;
        pitch = rotation.x;
        if (pitch > 180f)
            pitch -= 360f;
    }
}
