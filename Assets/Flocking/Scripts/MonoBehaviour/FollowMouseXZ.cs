using UnityEngine;

public class FollowMouseXZ : MonoBehaviour
{
    [SerializeField] FlockSettings settings;

    [Tooltip("Camera used to project the mouse. If empty defaults to Camera.main.")]
    [SerializeField] Camera cam;

    [Tooltip("Height of the plane the object moves on. Uses the objects starting Y if left unticked.")]
    [SerializeField] bool useCustomHeight = false;
    [SerializeField] float planeHeight = 0f;

    [Tooltip("How quickly the object catches up to the mouse. 0 isinstant.")]
    [SerializeField] float smoothSpeed = 10f;

    [Header("Flee On Click")]
    [SerializeField] float fleeWeight = 6f;
    [SerializeField] float fleeDuration = 2f;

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

        if (hasPoint && LeftClickPressed())
        {
            transform.position = mousePoint;
            fleeTimer = fleeDuration;
            SetFlee(fleeWeight);
        }

        if (fleeTimer > 0f)
        {
            fleeTimer -= Time.deltaTime;
            if (fleeTimer <= 0f) SetFlee(0f);
            return;
        }

        // Normal mouse following    
        if (hasPoint)
        {
            transform.position = smoothSpeed <= 0f ? mousePoint : Vector3.Lerp(transform.position, mousePoint, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));
        }
    }

    private void OnDisable()
    {
        // Ensure that flee not left maxed out if the dog is disabled 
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
        return Input.mousePosition;
    }

    private bool LeftClickPressed()
    {
        return Input.GetMouseButtonDown(0);
    }
}