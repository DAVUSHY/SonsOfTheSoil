using System.Collections.Generic;
using UnityEditor.Experimental.GraphView;
using UnityEngine;
using UnityEngine.Rendering;

// Builds the terrain mesh, carves the canyon, and prepares a grid for pathfinding.
[RequireComponent(typeof(MeshFilter))]
public class MeshGenerator : MonoBehaviour
{

    [Header("Generation Settings")]
    // Seed used to reproduce the same terrain with the same settings.
    public int worldSeed = 12345;
    // Choose a new seed at startup if enabled.
    public bool randomiseSeed = true;

    [Header("Terrain Settings")]

    // Controls how quickly hills vary over distance. Smaller values give broader hills.
    [Min(0.001f)]
    public float noiseScale = 0.05f;

    // Scales the height of the hills before carving the canyon.
    [Min(0f)]
    public float heightMultiplier = 20f;

    // Number of terrain cells along X. The vertex grid includes one extra column.
    [Min(1)]
    public int worldX = 1;

    // Number of terrain cells along Z. The vertex grid includes one extra row.
    [Min(1)]
    public int worldZ = 1;

    [Header("Canyon Settings")]
    // Base distance from the canyon centre to either edge of the floor.
    [Min(0f)]
    public float canyonFloorHalfWidth = 5f;

    // Distance over which the wall blends into the surrounding hills.
    [Min(0.01f)]
    public float canyonWallWidth = 15f;

    [Header("Wider Canyon Areas")]

    // Maximum extra width added to each side of the canyon floor.
    [Min(0f)]
    public float extraWidth = 10f;

    // Distance along Z between the centres of consecutive wider areas.
    [Min(0.1f)]
    public float areaSpacing = 30f;

    // Distance from a wider area's centre where its widening fades to zero.
    [Min(0.1f)]
    public float areaLength = 15f;

    // Local Y height of the canyon floor.
    public float canyonFloorHeight = -5f;

    [Header("Navigation Settings")]

    // Steepest slope allowed for a walkable vertex, in degrees.
    [Range(0f, 90f)]
    public float maxWalkableSlope = 30f;

    [Header("Terrain Appearance")]
    // Base vertex colours for gentle ground and steep rock.
    public Color grassColor = new Color(0.25f, 0.45f, 0.18f);

    public Color rockColor = new Color(0.35f, 0.35f, 0.33f);

    public Color lakeBedColor = new Color(0.35f, 0.32f, 0.22f);

    // Slope where the base colour starts blending from grass towards rock.
    [Range(0f, 90f)]
    public float rockSlopeStart = 30f;

    // Slope where the base colour becomes fully rock-coloured.
    [Range(0f, 90f)]
    public float rockSlopeEnd = 60f;

    public Material waterMaterial;

    public float lakeDepth = 0.5f;

    public float waterSurfaceOffset = 0.1f;

    // Other scripts can check this before using the completed terrain grid.
    public bool isGenerated { get; private set; }

    [Header("Terrain Features")]
    // Number of lake and long-grass patches to attempt to place.
    public int lakeCount = 2;
    public int longGrassCount = 5;

    // Radius of each feature type in grid units.
    public float lakeRadius = 12f;
    public float longGrassRadius = 15f;

    [Header("Feature Colours")]
    // Vertex colours for water and long-grass patches.
    public Color waterColor = new Color(0.1f, 0.4f, 0.8f);
    public Color longGrassColor = new Color(0.08f, 0.25f, 0.08f);

    [Header("Movement Costs")]
    // Cost of entering each terrain type when pathfinding scores a route.
    [Min(1f)] public float grassCost = 1f;
    [Min(1f)] public float longGrassCost = 5f;
    [Min(1f)] public float waterCost = 10f;

    // Stores one navigation node per vertex, indexed by X and Z.
    private TerrainNode[,] terrainNodes;

    // Exposes the generated grid to other scripts once isGenerated is true.
    public TerrainNode[,] TerrainNodes => terrainNodes;

    // Supplies the main canyon path and its branches.
    private CanyonPathGenerator canyonGenerator;



    // The Unity mesh, its triangle corner indices, and its local-space vertex positions.
    private Mesh mesh;
    private int[] triangles;
    private Vector3[] vertices;

    // Seeded offsets select which part of the Perlin noise pattern to sample.
    private float noiseOffsetX;
    private float noiseOffsetZ;

    // Stores local positions for the walkability preview.
    private List<Vector3> walkableGizmoPos = new List<Vector3>();

    private MeshCollider meshCollider;

    // Unity calls this at startup to generate the terrain and its navigation data.
    private void Start()
    {

        if (randomiseSeed)
            worldSeed = Random.Range(0, int.MaxValue);

        System.Random random = new System.Random(worldSeed);

        noiseOffsetX = random.Next(-100000, 100000);
        noiseOffsetZ = random.Next(-100000, 100000);

        canyonGenerator = GetComponent<CanyonPathGenerator>();

        meshCollider = GetComponent<MeshCollider>();

        // Use the same map dimensions and seed for the canyon path and the mesh.
        canyonGenerator.worldX = worldX;
        canyonGenerator.worldZ = worldZ;

        canyonGenerator.seed = worldSeed;
        canyonGenerator.GeneratePath();

        // Use 32-bit indices so large grids can reference more than 65,535 vertices.
        mesh = new Mesh
        {
            name = "Generated Mesh",
            indexFormat = IndexFormat.UInt32
        };

        GetComponent<MeshFilter>().mesh = mesh;

        // Build geometry before checking slopes. Place features before assigning colours.
        GenerateMesh();
        GenerateTerrainNodes();
        GenerateTerrainFeatures();
        GenerateLakeBeds();
        UpdateMesh();
        GenerateTerrainColors();
        GenerateWaterSurface();
        GetComponent<EnvironmentGenerator>().GenerateVegetation();
        GenerateWalkableGizmos();

        isGenerated = true;

        
    }

    // Builds the grid of vertices and joins them with triangles.
    private void GenerateMesh()
    {
        int verticesPerRow = worldX + 1;

        // Each cell has two triangles, with three vertex indices per triangle.
        triangles = new int[worldX * worldZ * 6];
        vertices = new Vector3[(worldX + 1) * (worldZ + 1)];

        int vertexIndex = 0;

        // Generate every grid vertex, including the final row and column.
        for (int z = 0; z <= worldZ; z++)
        {
            for (int x = 0; x <= worldX; x++)
            {
                // Perlin noise gives nearby vertices similar base heights, forming hills.
                float noise = Mathf.PerlinNoise(
                    (x + noiseOffsetX) * noiseScale,
                    (z + noiseOffsetZ) * noiseScale
                );

                float originalHeight = noise * heightMultiplier;

                float finalHeight = CalculateCanyonHeight(
                    x,
                    z,
                    originalHeight
                );

                vertices[vertexIndex] = new Vector3(
                    x,
                    finalHeight,
                    z
                );

                vertexIndex++;
            }
        }

        int triangleIndex = 0;

        for (int z = 0; z < worldZ; z++)
        {
            for (int x = 0; x < worldX; x++)
            {
                // Convert the grid row and column into an index in the flat vertex array.
                int bottomLeft = z * verticesPerRow + x;
                int bottomRight = bottomLeft + 1;
                int topLeft = bottomLeft + verticesPerRow;
                int topRight = topLeft + 1;

                // First triangle.
                triangles[triangleIndex++] = bottomLeft;
                triangles[triangleIndex++] = topLeft;
                triangles[triangleIndex++] = bottomRight;

                // Second triangle.
                triangles[triangleIndex++] = bottomRight;
                triangles[triangleIndex++] = topLeft;
                triangles[triangleIndex++] = topRight;
            }
        }
    }

    // Copies the geometry into the Unity mesh used by the MeshFilter.
    private void UpdateMesh()
    {
        mesh.Clear();

        // Vertices must be assigned before triangle indices.
        mesh.vertices = vertices;
        mesh.triangles = triangles;

        // Rebuild normals for lighting and bounds for visibility checks.
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        meshCollider.sharedMesh = null;
        meshCollider.sharedMesh = mesh;
    }

    // Finds the nearest horizontal distance to the main path or any branch.
    private float DistanceToCanyon(Vector2 point)
    {
        float minDistance = DistanceToPath(
            point,
            canyonGenerator.SmoothPath
        );

        foreach (var branch in canyonGenerator.Branches)
        {
            float branchDistance = DistanceToPath(point, branch);

            minDistance = Mathf.Min(minDistance, branchDistance);
        }

        return minDistance;
    }

    // Blends hill height towards the canyon floor based on distance from the path.
    private float CalculateCanyonHeight(
    float x,
    float z,
    float originalHeight)
    {
        float distance = DistanceToCanyon(new Vector2(x, z));

        float floorHalfWidth = GetCanyonHalfWidth(z);

        // Map the distance from 0 at the floor edge to 1 at the outer wall edge.
        float t = Mathf.InverseLerp(
            floorHalfWidth,
            floorHalfWidth + canyonWallWidth,
            distance
        );

        // Keep the floor flat and fade its influence smoothly across the wall.
        float influence = 1f - Mathf.SmoothStep(0f, 1f, t);

        return Mathf.Lerp(
            originalHeight,
            canyonFloorHeight,
            influence
        );
    }

    // Calculates the floor's half-width at this Z coordinate.
    private float GetCanyonHalfWidth(float z)
    {
        // Use the remainder to repeat the widening pattern every areaSpacing units.
        float cycle = z % areaSpacing;

        float distanceFromCentre = Mathf.Abs(
            cycle - areaSpacing / 2f
        );

        float t = Mathf.Clamp01(
            1f - distanceFromCentre / areaLength
        );

        // Smooth the widening so the canyon changes width gradually.
        float expansion = Mathf.SmoothStep(0f, 1f, t);

        return canyonFloorHalfWidth + extraWidth * expansion;
    }

    // Returns the steepest angle to an adjacent vertex along X or Z, in degrees.
    private float GetSlope(int x, int z)
    {
        int verticesPerRow = worldX + 1;

        int index = z * verticesPerRow + x;

        Vector3 current = vertices[index];

        float maxSlope = 0f;

        // Check the four neighbouring vertices.
        Vector2Int[] directions =
        {
        new Vector2Int(1, 0),
        new Vector2Int(-1, 0),
        new Vector2Int(0, 1),
        new Vector2Int(0, -1)
    };

        foreach (Vector2Int direction in directions)
        {
            int neighbourX = x + direction.x;
            int neighbourZ = z + direction.y;

            // Skip neighbours outside the grid, which can occur at its edges.
            if (neighbourX < 0 || neighbourX > worldX ||
                neighbourZ < 0 || neighbourZ > worldZ)
            {
                continue;
            }

            int neighbourIndex =
                neighbourZ * verticesPerRow + neighbourX;

            Vector3 neighbour = vertices[neighbourIndex];

            float horizontalDistance = Vector2.Distance(
                new Vector2(current.x, current.z),
                new Vector2(neighbour.x, neighbour.z)
            );

            float heightDifference = Mathf.Abs(
                neighbour.y - current.y
            );

            // Convert the vertical rise and horizontal run to an angle in degrees.
            float slope = Mathf.Atan2(
                heightDifference,
                horizontalDistance
            ) * Mathf.Rad2Deg;

            maxSlope = Mathf.Max(maxSlope, slope);
        }

        return maxSlope;
    }

    // Checks that a grid point is on the canyon floor and within the slope limit.
    public bool IsWalkable(int x, int z)
    {
        // Reject the check if the grid is missing or the coordinates are outside it.
        if (vertices == null ||
            x < 0 || x > worldX ||
            z < 0 || z > worldZ)
        {
            return false;
        }

        float distance = DistanceToCanyon(
            new Vector2(x, z)
        );

        float floorHalfWidth = GetCanyonHalfWidth(z);

        bool insideCanyon = distance <= floorHalfWidth;

        float slope = GetSlope(x, z);

        bool slopeIsWalkable = slope <= maxWalkableSlope;

        return insideCanyon && slopeIsWalkable;
    }

    [Header("Debug Settings")]
    // Toggle the green walkability markers in Unity's gizmo view.
    public bool showWalkableArea = false;

    // Draws the cached markers after converting local positions to world space.
    private void OnDrawGizmos()
    {
        if (!showWalkableArea || walkableGizmoPos == null)
            return;

        Gizmos.color = Color.green;

        foreach (Vector3 position in walkableGizmoPos)
        {
            Gizmos.DrawSphere(
                transform.TransformPoint(position),
                1f
            );
        }
    }

    // Finds the shortest distance to the segments between path points.
    private float DistanceToPath(
    Vector2 point,
    IReadOnlyList<Vector3> path)
    {
        // Compare squared distances so the square root is only needed at the end.
        float minDistanceSquared = float.MaxValue;

        for (int i = 0; i < path.Count - 1; i++)
        {
            Vector2 a = new Vector2(path[i].x, path[i].z);
            Vector2 b = new Vector2(path[i + 1].x, path[i + 1].z);

            Vector2 ab = b - a;

            float lengthSquared = ab.sqrMagnitude;

            // Skip nearly identical endpoints to avoid dividing by a near-zero length.
            if (lengthSquared < 0.0001f)
                continue;

            // Skip segments that cannot beat our current distance.
            // Use the rectangle around the segment to estimate its closest possible distance.
            float minX = Mathf.Min(a.x, b.x);
            float maxX = Mathf.Max(a.x, b.x);
            float minY = Mathf.Min(a.y, b.y);
            float maxY = Mathf.Max(a.y, b.y);

            float dx = Mathf.Max(
                Mathf.Max(minX - point.x, 0f),
                point.x - maxX
            );

            float dy = Mathf.Max(
                Mathf.Max(minY - point.y, 0f),
                point.y - maxY
            );

            if (dx * dx + dy * dy >= minDistanceSquared)
                continue;

            // Project onto the segment and clamp the result between its endpoints.
            float t = Mathf.Clamp01(
                Vector2.Dot(point - a, ab) / lengthSquared
            );

            Vector2 closest = a + ab * t;

            float distanceSquared = (point - closest).sqrMagnitude;

            minDistanceSquared = Mathf.Min(
                minDistanceSquared,
                distanceSquared
            );
        }

        return Mathf.Sqrt(minDistanceSquared);
    }

    // Colours vertices by slope, then applies water and long-grass colours.
    private void GenerateTerrainColors()
    {
        Color[] colors = new Color[vertices.Length];

        for (int z = 0; z <= worldZ; z++)
        {
            for (int x = 0; x <= worldX; x++)
            {
                int index = z * (worldX + 1) + x;

                float slope = GetSlope(x, z);

                // Convert the slope to a blend between the grass and rock colours.
                float blend = Mathf.InverseLerp(
                    rockSlopeStart,
                    rockSlopeEnd,
                    slope
                );

                colors[index] = Color.Lerp(
                    grassColor,
                    rockColor,
                    blend
                );

                switch (terrainNodes[x, z].terrainType)
                {
                    case TerrainType.LongGrass:
                        colors[index] = longGrassColor;
                        break;
                    case TerrainType.Water:
                        colors[index] = waterColor;
                        break;
                }
            }
        }

        mesh.colors = colors;
    }

    // Caches walkable samples every five grid steps along X and Z.
    private void GenerateWalkableGizmos()
    {
        walkableGizmoPos.Clear();

        for (int z = 0; z <= worldZ; z += 5)
        {
            for (int x = 0; x <= worldX; x += 5)
            {
                // Reuse the walkability already stored on the node.
                if (!terrainNodes[x, z].isWalkable)
                    continue;

                int index = z * (worldX + 1) + x;

                walkableGizmoPos.Add(vertices[index]);
            }
        }
    }

    // Creates a pathfinding node for each vertex with an initial terrain type and cost.
    private void GenerateTerrainNodes()
    {
        terrainNodes = new TerrainNode[worldX + 1, worldZ + 1];

        for (int z = 0; z <= worldZ; z++)
        {
            for (int x = 0; x <= worldX; x++)
            {
                int index = z * (worldX + 1) + x;

                // Calculate walkability here so other scripts can read the stored result.
                bool walkable = IsWalkable(x, z);

                terrainNodes[x, z] = new TerrainNode
                {
                    x = x,
                    z = z,

                    // Convert the local mesh vertex into a position in the Unity scene.
                    worldPosition = transform.TransformPoint(
                        vertices[index]
                    ),

                    isWalkable = walkable
                };

                if (walkable)
                {
                    terrainNodes[x, z].terrainType = TerrainType.Grass;
                    terrainNodes[x, z].movementCost = grassCost;
                }
                else
                {
                    terrainNodes[x, z].terrainType = TerrainType.Rock;
                    // Give blocked rock an infinite movement cost.
                    terrainNodes[x, z].movementCost = float.PositiveInfinity;
                }
            }
        }
    }

    // Tries to place a circular feature on walkable grass.
    private void GenerateTerrainFeature(
    TerrainType type,
    float radius,
    float movementCost,
    System.Random random)
    {
        int centreX = 0;
        int centreZ = 0;

        bool found = false;

        // Find a suitable walkable position.
        for (int attempt = 0; attempt < 500; attempt++)
        {
            centreX = random.Next(0, worldX + 1);
            centreZ = random.Next(0, worldZ + 1);

            TerrainNode node = terrainNodes[centreX, centreZ];

            if (node.isWalkable &&
                node.terrainType == TerrainType.Grass)
            {
                found = true;
                break;
            }
        }

        // Skip the patch if no suitable centre was found within the attempt limit.
        if (!found)
            return;

        // Scan a square that covers the circle, then use distance to trim the corners.
        int range = Mathf.CeilToInt(radius);

        for (int z = centreZ - range; z <= centreZ + range; z++)
        {
            for (int x = centreX - range; x <= centreX + range; x++)
            {
                // Check map boundaries.
                if (x < 0 || x > worldX ||
                    z < 0 || z > worldZ)
                    continue;

                // Only modify normal walkable grass.
                if (!terrainNodes[x, z].isWalkable ||
                    terrainNodes[x, z].terrainType != TerrainType.Grass)
                    continue;

                float distance = Vector2.Distance(
                    new Vector2(x, z),
                    new Vector2(centreX, centreZ)
                );

                if (distance > radius)
                    continue;

                // Change the terrain type and cost while keeping the node walkable.
                terrainNodes[x, z].terrainType = type;
                terrainNodes[x, z].movementCost = movementCost;
            }
        }
    }

    private void GenerateLakeBeds()
    {
        for (int z = 0; z <= worldZ; z++)
        {
            for (int x = 0; x <= worldX; x++)
            {
                // Only modify water nodes.
                if (terrainNodes[x, z].terrainType != TerrainType.Water)
                    continue;

                int index = z * (worldX + 1) + x;

                // Lower the terrain vertex.
                vertices[index].y -= lakeDepth;

                // Update the stored world position of the node.
                terrainNodes[x, z].worldPosition =
                    transform.TransformPoint(vertices[index]);
            }
        }
    }

    private void GenerateWaterSurface()
    {
        List<Vector3> waterVertices = new List<Vector3>();
        List<int> waterTriangles = new List<int>();

        float waterHeight = canyonFloorHeight - waterSurfaceOffset;

        for (int z = 0; z < worldZ; z++)
        {
            for (int x = 0; x < worldX; x++)
            {
                // Create the four corners of the square.
                Vector3 a = new Vector3(x, waterHeight, z);
                Vector3 b = new Vector3(x, waterHeight, z + 1);
                Vector3 c = new Vector3(x + 1, waterHeight, z + 1);
                Vector3 d = new Vector3(x + 1, waterHeight, z);

                // Check which corners contain water.
                bool waterA = IsWater(x, z);
                bool waterB = IsWater(x, z + 1);
                bool waterC = IsWater(x + 1, z + 1);
                bool waterD = IsWater(x + 1, z);

                // Generate the two triangles of the square.
                GeneratePartialWaterTriangle(
                    a, b, c, waterA, waterB, waterC,
                    waterVertices, waterTriangles
                );

                GeneratePartialWaterTriangle(
                    a, c, d, waterA, waterC, waterD,
                    waterVertices, waterTriangles
                );
            }
        }

        // Create the water mesh.
        Mesh waterMesh = new Mesh();

        waterMesh.indexFormat =
            UnityEngine.Rendering.IndexFormat.UInt32;

        waterMesh.vertices = waterVertices.ToArray();
        waterMesh.triangles = waterTriangles.ToArray();

        waterMesh.RecalculateNormals();
        waterMesh.RecalculateBounds();

        // Create a GameObject for the water.
        GameObject water = new GameObject("WaterSurface");

        water.transform.SetParent(transform, false);

        MeshFilter waterFilter = water.AddComponent<MeshFilter>();
        MeshRenderer waterRenderer = water.AddComponent<MeshRenderer>();

        // Assign the mesh and material.
        waterFilter.sharedMesh = waterMesh;
        waterRenderer.sharedMaterial = waterMaterial;
    }

    private void AddWaterTriangle(
    Vector3 a, Vector3 b, Vector3 c,
    List<Vector3> waterVertices,
    List<int> waterTriangles)
    {
        int index = waterVertices.Count;

        waterVertices.Add(a);
        waterVertices.Add(b);
        waterVertices.Add(c);

        waterTriangles.Add(index);
        waterTriangles.Add(index + 1);
        waterTriangles.Add(index + 2);
    }

    private void GeneratePartialWaterTriangle(
    Vector3 a, Vector3 b, Vector3 c,
    bool waterA, bool waterB, bool waterC,
    List<Vector3> waterVertices,
    List<int> waterTriangles)
    {
        List<Vector3> points = new List<Vector3>();

        // Add the first corner if it contains water.
        if (waterA)
            points.Add(a);

        // Add a midpoint if the terrain type changes.
        if (waterA != waterB)
            points.Add((a + b) / 2f);

        if (waterB)
            points.Add(b);

        if (waterB != waterC)
            points.Add((b + c) / 2f);

        if (waterC)
            points.Add(c);

        if (waterC != waterA)
            points.Add((c + a) / 2f);

        // Generate triangles from the collected points.
        for (int i = 1; i < points.Count - 1; i++)
        {
            AddWaterTriangle(
                points[0], points[i], points[i + 1],
                waterVertices, waterTriangles
            );
        }
    }

    private bool IsWater(int x, int z)
    {
        return terrainNodes[x, z].terrainType == TerrainType.Water;
    }

    // Places lakes before long grass with a repeatable feature-specific seed.
    private void GenerateTerrainFeatures()
    {
        System.Random random = new System.Random(worldSeed + 2);

        for (int i = 0; i < lakeCount; i++)
        {
            GenerateTerrainFeature(
                TerrainType.Water,
                lakeRadius,
                waterCost,
                random
            );
        }

        for (int i = 0; i < longGrassCount; i++)
        {
            GenerateTerrainFeature(
                TerrainType.LongGrass,
                longGrassRadius,
                longGrassCost,
                random
            );
        }
    }

}
