using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class FollowMouseXZ : MonoBehaviour
{
    [SerializeField] private FlockSettings settings;

    [Tooltip("Camera used to project the mouse. Leave empty to use Camera.main.")]
    [SerializeField] private Camera cam;

    [Tooltip("Height of the plane the object moves on. Uses the object's starting Y if left unticked.")]
    [SerializeField] private bool useCustomHeight = false;
    [SerializeField] private float planeHeight = 0f;

    [Tooltip("How quickly the object catches up to the mouse. 0 = snap instantly.")]
    [SerializeField] private float smoothSpeed = 10f;

    [Header("Flee On Click")]
    [SerializeField] private float fleeWeight = 6f;
    [SerializeField] private float fleeDuration = 2f;

    private Plane movePlane;
    private float fleeTimer;

    private void Awake()
    {
        if (cam == null) cam = Camera.main;

        float height = useCustomHeight ? planeHeight : transform.position.y;
        movePlane = new Plane(Vector3.up, new Vector3(0f, height, 0f));

        SetFlee(0f);
    }

    private void Update()
    {
        if (cam == null) return;

        bool hasPoint = TryGetMouseWorldPoint(out Vector3 mousePoint);

        // Left click: snap to the click point and start fleeing
        if (hasPoint && LeftClickPressed())
        {
            transform.position = mousePoint;
            fleeTimer = fleeDuration;
            SetFlee(fleeWeight);
        }

        if (fleeTimer > 0f)
        {
            // Hold position at the click point while fleeing
            fleeTimer -= Time.deltaTime;
            if (fleeTimer <= 0f) SetFlee(0f);
            return;
        }

        // Normal mouse following
        if (hasPoint)
        {
            transform.position = smoothSpeed <= 0f
                ? mousePoint
                : Vector3.Lerp(transform.position, mousePoint, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));
        }
    }

    private void OnDisable()
    {
        // Make sure flee doesn't get stuck on if this object is disabled mid-flee
        fleeTimer = 0f;
        SetFlee(0f);
    }

    private void SetFlee(float value)
    {
        if (settings != null) settings.weights.flee = value;
    }

    private bool TryGetMouseWorldPoint(out Vector3 point)
    {
        Ray ray = cam.ScreenPointToRay(GetMousePosition());
        if (movePlane.Raycast(ray, out float distance))
        {
            point = ray.GetPoint(distance);
            return true;
        }
        point = Vector3.zero;
        return false;
    }

    private Vector2 GetMousePosition()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        return Input.mousePosition;
#endif
    }

    private bool LeftClickPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }
}