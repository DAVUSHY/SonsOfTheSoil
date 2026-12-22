using System.Collections.Generic;
using UnityEngine;

// A camera that follows Jakes main canyon spline that attempts to keep the flock in view at all times
[RequireComponent(typeof(Camera))]
public class CanyonFollowCamera : MonoBehaviour
{
    [SerializeField] TerrainQuery terrain;
    [SerializeField] FlockManager flock;

    [Header("Framing")]
    [Tooltip("90 = straight down. Lower values tilt the view to look ahead down the canyon.")]
    [Range(30f, 90f)][SerializeField] float pitch = 90f;
    [Tooltip("Turn the view so the canyon always runs up the screen.")]
    [SerializeField] bool alignToCanyon = true;
    [Tooltip("0 = aim at the canyon centreline, 1 = aim at the flock centre.")]
    [Range(0f, 1f)][SerializeField] float flockBias = 0.5f;
    [Tooltip("Furthest the aim point may move sideways off the centreline.")]
    [Min(0f)][SerializeField] float maxSideOffset = 10f;
    [Tooltip("Space kept around the outermost sheep.")]
    [Min(0f)][SerializeField] float padding = 6f;
    [Tooltip("Closest and furthest the camera gets (or the ortho size range for an orthographic camera).")]
    [Min(1f)][SerializeField] float minZoom = 20f;
    [Min(1f)][SerializeField] float maxZoom = 80f;

    [Header("Smoothing (seconds)")]
    [Min(0f)][SerializeField] float followTime = 0.4f;
    [Min(0f)][SerializeField] float zoomTime = 0.8f;
    [Min(0f)][SerializeField] float turnTime = 0.8f;
    [Tooltip("Path samples searched either side of the current one, stopping the camera from jumping across a bend.")]
    [Min(1)][SerializeField] int searchWindow = 40;

    Camera cam;
    IReadOnlyList<Vector3> path;
    bool snapped;
    float progress; // sample index + fraction along the main path 
    Vector3 aim, aimVel;
    float zoom, zoomVel;
    float yaw, yawVel;

    void Awake()
    {
        cam = GetComponent<Camera>();
        if (terrain == null) terrain = FindFirstObjectByType<TerrainQuery>();
        if (flock == null) flock = FindFirstObjectByType<FlockManager>();
        yaw = transform.eulerAngles.y;
    }

    // LateUpdate so the sheep have already moved this frame 
    void LateUpdate()
    {
        if (terrain == null || flock == null || !terrain.Ready) return;
        if (path == null) path = terrain.Canyon.SmoothPath;
        if (path.Count < 2) return;

        Vector3 focus = FlockFocus();

        // Finds where the flock is along the canyon
        progress = Project(focus, snapped);
        Vector3 onPath = Evaluate(progress, out Vector3 tangent);

        // Lean towards the flock, but not too far so it cannot leave the canyon    
        Vector3 side = focus - onPath;
        side.y = 0f;
        Vector3 desiredAim = onPath + Vector3.ClampMagnitude(side * flockBias, maxSideOffset);
        desiredAim.y = terrain.GroundY(desiredAim);

        // zoom so all the sheep can fit on the screen 
        float desiredZoom = Mathf.Clamp(FitZoom(FlockRadius(desiredAim) + padding), minZoom, maxZoom);

        float desiredYaw = yaw;
        if (alignToCanyon && tangent.sqrMagnitude > 1e-6f)
            desiredYaw = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;

        if (!snapped)
        {
            aim = desiredAim; zoom = desiredZoom; yaw = desiredYaw;
            snapped = true;
        }
        else
        {
            aim = Vector3.SmoothDamp(aim, desiredAim, ref aimVel, followTime);
            zoom = Mathf.SmoothDamp(zoom, desiredZoom, ref zoomVel, zoomTime);
            yaw = Mathf.SmoothDampAngle(yaw, desiredYaw, ref yawVel, turnTime);
        }

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        float distance = zoom;
        if (cam.orthographic)
        {
            cam.orthographicSize = zoom;
            distance = maxZoom * 2f; 
        }

        transform.SetPositionAndRotation(aim - rot * Vector3.forward * distance, rot);
    }

    // Flock centre or spawn field 
    Vector3 FlockFocus()
    {
        if (flock.Sheep.Count > 0) return flock.State.centre;
        return flock.Level != null ? flock.Level.spawnField.center : terrain.LocalToWorld(path[0]);
    }

    // Distance from the aim point to the furthest sheep, flat on XZ 
    float FlockRadius(Vector3 from)
    {
        float r = 0f;
        foreach (SheepAgent s in flock.Sheep)
        {
            Vector3 d = s.transform.position - from;
            d.y = 0f;
            r = Mathf.Max(r, d.magnitude);
        }
        return r;
    }

    float FitZoom(float radius)
    {
        float aspect = Mathf.Max(cam.aspect, 0.01f);
        if (cam.orthographic)
            return radius / Mathf.Min(1f, aspect);

        float halfV = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        return radius / Mathf.Max(Mathf.Min(halfV, halfV * aspect), 0.01f);
    }

    // Closest point on the path to "world" in XZ, as sample index + fraction 
    float Project(Vector3 world, bool windowed)
    {
        Vector3 local = terrain.Terrain.transform.InverseTransformPoint(world);
        Vector2 p = new Vector2(local.x, local.z);

        int centre = Mathf.FloorToInt(progress);
        int lo = windowed ? Mathf.Max(0, centre - searchWindow) : 0;
        int hi = windowed ? Mathf.Min(path.Count - 2, centre + searchWindow) : path.Count - 2;

        float best = progress, bestD = float.MaxValue;
        for (int i = lo; i <= hi; i++)
        {
            Vector2 a = new Vector2(path[i].x, path[i].z);
            Vector2 ab = new Vector2(path[i + 1].x, path[i + 1].z) - a;
            float len2 = ab.sqrMagnitude;
            float t = len2 > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
            float d = (a + ab * t - p).sqrMagnitude;
            if (d < bestD) { bestD = d; best = i + t; }
        }
        return best;
    }

    // World point on the path at a given progress, plus the flat direction of travel there.
    Vector3 Evaluate(float s, out Vector3 tangent)
    {
        int i = Mathf.Clamp(Mathf.FloorToInt(s), 0, path.Count - 2);
        float t = Mathf.Clamp01(s - i);

        tangent = terrain.Terrain.transform.TransformDirection(path[i + 1] - path[i]);
        tangent.y = 0f;

        return terrain.LocalToWorld(Vector3.Lerp(path[i], path[i + 1], t));
    }
}