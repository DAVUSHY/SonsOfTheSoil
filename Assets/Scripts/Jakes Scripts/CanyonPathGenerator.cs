using UnityEngine;
using System.Collections.Generic;

// Builds the main canyon centreline and optional branches in local XZ coordinates.
public class CanyonPathGenerator : MonoBehaviour
{
    [Header("Path Settings")]
    // Map dimensions along X and Z. The main path runs along the Z axis.
    public int worldX = 100;
    public int worldZ = 100;

    // Number of control points used to guide the main path.
    [Min(2)]
    public int controlPointCount = 8;

    // Maximum sideways offset as a fraction of the map width.
    [Range(0f, 0.4f)]
    public float windingAmount = 0.3f;

    // Use the same seed and settings to reproduce a canyon layout.
    public int seed = 12345;

    [Header("Branch Settings")]

    // Turn branch generation on or off.
    public bool generateBranches = true;

    // Number of branches to attempt. Attempts with too little room can be skipped.
    [Min(1)]
    public int branchCount = 1;

    // Number of control points along each branch, including its endpoints.
    [Min(2)]
    public int branchPointCount = 5;

    // Target length for a dead-end branch. Also controls how far reconnecting branches bow out.
    [Min(1f)]
    public float branchLength = 60f;

    // Scales the random sideways offset of intermediate branch points.
    [Range(0f, 0.5f)]
    public float branchWindingAmount = 0.2f;

    [Header("Branch Reconnection")]
    // Probability that an attempted branch will reconnect to the main canyon.
    [Range(0f, 1f)]
    public float reconnectionChance = 0.4f;

    // Evenly spaced control points along Z, with random X offsets.
    private List<Vector3> pathPoints = new List<Vector3>();

    // Sampled points on the curve through the main control points.
    private List<Vector3> smoothPath = new List<Vector3>();

    // Each inner list holds the sampled points for one branch.
    private List<List<Vector3>> branches = new List<List<Vector3>>();

    // Gives the terrain generator access to the branch paths.
    public IReadOnlyList<List<Vector3>> Branches => branches;

    // Gives the terrain generator access to the smoothed main path.
    public IReadOnlyList<Vector3> SmoothPath => smoothPath;

    // Inset from the map edges used to limit branch lengths and clamp intermediate points.
    [Min(0f)]
    public float branchEdgeMargin = 20f;

    // Rebuilds the main path, smooths it, then generates branches from it.
    public void GeneratePath()
    {
        pathPoints.Clear();

        System.Random random = new System.Random(seed);

        for (int i = 0; i < controlPointCount; i++)
        {
            // Spread points evenly from Z = 0 to Z = worldZ.
            float t = (float)i / (controlPointCount - 1);

            float z = t * worldZ;

            // Choose an offset on either side of the map's X midpoint.
            float randomOffset =
                ((float)random.NextDouble() * 2f - 1f)
                * worldX * windingAmount;

            float x = worldX / 2f + randomOffset;

            pathPoints.Add(new Vector3(x, 0f, z));
        }
        GenSmoothPath();
        GenBranches();
    }

    // Previews the main path in red, branches in cyan, and main path samples in yellow.
    private void OnDrawGizmos()
    {
        if (smoothPath == null || smoothPath.Count < 2)
            return;

        Gizmos.color = Color.red;

        // Raise the preview in local space so it is easier to see over the terrain.
        float previewHeight = 20f;

        for (int i = 0; i < smoothPath.Count - 1; i++)
        {
            Vector3 start = smoothPath[i];
            Vector3 end = smoothPath[i + 1];

            start.y = previewHeight;
            end.y = previewHeight;

            // Convert local points to world positions so the preview follows the GameObject.
            Gizmos.DrawLine(
                transform.TransformPoint(start),
                transform.TransformPoint(end)
            );
        }

        Gizmos.color = Color.cyan;

        foreach (List<Vector3> branch in branches)
        {
            for (int i = 0; i < branch.Count - 1; i++)
            {
                Vector3 start = branch[i];
                Vector3 end = branch[i + 1];

                start.y = previewHeight;
                end.y = previewHeight;

                Gizmos.DrawLine(
                    transform.TransformPoint(start),
                    transform.TransformPoint(end)
                );
            }
        }

        Gizmos.color = Color.yellow;

        foreach (Vector3 point in smoothPath)
        {
            Vector3 previewPoint = point;
            previewPoint.y = previewHeight;

            Gizmos.DrawSphere(
                transform.TransformPoint(previewPoint),
                0.8f
            );
        }
    }

    // Finds a point between p1 and p2 on a smooth curve shaped by p0 and p3.
    private Vector3 CatmullRom(
    Vector3 p0,
    Vector3 p1,
    Vector3 p2,
    Vector3 p3,
    float t)
    {
        // Here t controls progress along the segment, from 0 at p1 to 1 at p2.
        float t2 = t * t;
        float t3 = t2 * t;

        return 0.5f * (
            2f * p1 +
            (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
            (-p0 + 3f * p1 - 3f * p2 + p3) * t3
        );
    }

    // Samples each segment of the main path to turn the control points into a smooth curve.
    private void GenSmoothPath()
    {
        smoothPath.Clear();

        int resolution = 10;

        for (int i = 0; i < pathPoints.Count - 1; i++)
        {
            // Reuse an endpoint when a segment has no control point before or after it.
            Vector3 p0 = pathPoints[Mathf.Max(i - 1, 0)];
            Vector3 p1 = pathPoints[i];
            Vector3 p2 = pathPoints[i + 1];
            Vector3 p3 = pathPoints[Mathf.Min(i + 2, pathPoints.Count - 1)];

            for (int j = 0; j < resolution; j++)
            {
                float t = j / (float)resolution;

                Vector3 point = CatmullRom(
                    p0, p1, p2, p3, t
                );

                smoothPath.Add(point);
            }
        }

        // Append the final endpoint because the segment sampling stops just before it.
        smoothPath.Add(pathPoints[pathPoints.Count - 1]);
    }

    // Builds side paths that either end on their own or rejoin the main canyon.
    private void GenBranches()
    {
        branches.Clear();

        if (!generateBranches || smoothPath.Count < 2)
            return;

        // Use a separate seeded sequence so branch choices are repeatable.
        System.Random random = new System.Random(seed + 1);

        for (int branch = 0; branch < branchCount; branch++)
        {
            List<Vector3> branchPoints = new List<Vector3>();

            // Start in the middle half of the sampled main path, away from its ends.
            int startIndex = random.Next(
                smoothPath.Count / 4,
                smoothPath.Count * 3 / 4
            );

            Vector3 start = smoothPath[startIndex];

            // Find the direction of the main canyon.
            Vector3 tangent = (
                 smoothPath[startIndex + 1] -
                 smoothPath[startIndex - 1]
                 ).normalized;

            // Rotate the main path direction by 90 degrees in the XZ plane.
            Vector3 perpendicular = new Vector3(
                -tangent.z,
                0f,
                tangent.x
            ).normalized;

            bool reconnect = random.NextDouble() < reconnectionChance;

            // Randomly choose which side the branch goes.
            if (random.Next(0, 2) == 0)
                perpendicular = -perpendicular;

            // Calculate how far we can extend before reaching the edge.
            float maxLength = GetMaxBranchLength(
                start,
                perpendicular
            );

            float actualLength = Mathf.Min(
                branchLength,
                maxLength
            );

            // Skip branches that would be too short.
            if (actualLength < 10f)
                continue;

            // A sideways direction for the branch.
            Vector3 sideways = new Vector3(
                -perpendicular.z,
                0f,
                perpendicular.x
            ).normalized;

            Vector3 end = Vector3.zero;

            if (reconnect)
            {
                // Select a later point on the main canyon.
                int endIndex = Mathf.Min(
                    startIndex + Mathf.Max(10, smoothPath.Count / 5),
                    smoothPath.Count - 1
                );

                end = smoothPath[endIndex];
            }

            for (int i = 0; i < branchPointCount; i++)
            {
                float t = i / (float)(branchPointCount - 1);

                Vector3 point;

                if (reconnect)
                {
                    // Connect two points on the main canyon.
                    point = Vector3.Lerp(start, end, t);

                    // Push the middle of the branch away from the main canyon.
                    // The sine curve peaks in the middle and returns to zero at the junctions.
                    float separation = Mathf.Sin(t * Mathf.PI);

                    point += perpendicular * branchLength * 0.5f * separation;
                }
                else
                {
                    // Existing dead-end branch behaviour.
                    point = start + perpendicular * (t * actualLength);
                }

                // Add some natural winding.
                if (i > 0 && i < branchPointCount - 1)
                {
                    float randomOffset =
                        ((float)random.NextDouble() * 2f - 1f) *
                        actualLength *
                        branchWindingAmount;

                    point += sideways *
                        randomOffset *
                        Mathf.Sin(t * Mathf.PI);
                }

                // Keep intermediate points inside the map.
                // Preserve the junction positions exactly.
                if (i > 0 && i < branchPointCount - 1)
                {
                    point.x = Mathf.Clamp(
                        point.x,
                        branchEdgeMargin,
                        worldX - branchEdgeMargin
                    );

                    point.z = Mathf.Clamp(
                        point.z,
                        branchEdgeMargin,
                        worldZ - branchEdgeMargin
                    );
                }

                branchPoints.Add(point);
            }

            // Smooth the branch.
            List<Vector3> smoothBranch = SmoothPoints(branchPoints);

            // Keep smoothed points within the map too.
            // Catmull-Rom can overshoot between control points.
            for (int i = 1; i < smoothBranch.Count - 1; i++)
            {
                Vector3 point = smoothBranch[i];

                point.x = Mathf.Clamp(
                    point.x,
                    branchEdgeMargin,
                    worldX - branchEdgeMargin
                );

                point.z = Mathf.Clamp(
                    point.z,
                    branchEdgeMargin,
                    worldZ - branchEdgeMargin
                );

                smoothBranch[i] = point;
            }

            branches.Add(smoothBranch);
        }
    }

    // Returns how far a branch can travel in its direction before it reaches an inset map edge.
    private float GetMaxBranchLength(
    Vector3 start,
    Vector3 direction)
    {
        float maxLength = float.MaxValue;

        float minX = branchEdgeMargin;
        float maxX = worldX - branchEdgeMargin;

        float minZ = branchEdgeMargin;
        float maxZ = worldZ - branchEdgeMargin;

        // Choose the X edge in the direction of travel and calculate when the branch reaches it.
        if (direction.x > 0f)
        {
            maxLength = Mathf.Min(
                maxLength,
                (maxX - start.x) / direction.x
            );
        }
        else if (direction.x < 0f)
        {
            maxLength = Mathf.Min(
                maxLength,
                (minX - start.x) / direction.x
            );
        }

        // Check the Z edge too and keep whichever edge is reached first.
        if (direction.z > 0f)
        {
            maxLength = Mathf.Min(
                maxLength,
                (maxZ - start.z) / direction.z
            );
        }
        else if (direction.z < 0f)
        {
            maxLength = Mathf.Min(
                maxLength,
                (minZ - start.z) / direction.z
            );
        }

        return Mathf.Max(0f, maxLength);
    }

    // Applies the same curve sampling to a branch's control points.
    private List<Vector3> SmoothPoints(List<Vector3> points)
    {
        List<Vector3> result = new List<Vector3>();

        // At least two control points are needed to make a segment.
        if (points.Count < 2)
            return result;

        int resolution = 10;

        for (int i = 0; i < points.Count - 1; i++)
        {
            Vector3 p0 = points[Mathf.Max(i - 1, 0)];
            Vector3 p1 = points[i];
            Vector3 p2 = points[i + 1];
            Vector3 p3 = points[Mathf.Min(i + 2, points.Count - 1)];

            for (int j = 0; j < resolution; j++)
            {
                float t = j / (float)resolution;

                result.Add(CatmullRom(p0, p1, p2, p3, t));
            }
        }

        // Add the final control point to keep the branch endpoint in the smoothed path.
        result.Add(points[points.Count - 1]);

        return result;
    }
}
