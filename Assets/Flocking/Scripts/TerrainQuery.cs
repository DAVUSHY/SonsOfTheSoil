using UnityEngine;

// This is like the brigde between MeshGenerator and the flocking ai
// it waits until the generator is finished and takes what it needs for the ai to work
public class TerrainQuery : MonoBehaviour
{
    [SerializeField] MeshGenerator terrain;

    bool built;
    int w, h;   // vertex counts along local X and Z
    bool[,] walkable;
    float[,] cost;
    TerrainType[,] type;
    float[,] height;    // local Y of each vertex, lake beds included
    float[,] signedDist;    // + on the floor (distance to nearest wall), - inside rock

    public MeshGenerator Terrain => terrain;
    public CanyonPathGenerator Canyon { get; private set; }

    // Safe to call every frame: builds the cache the first time the terrain reports its done 
    public bool Ready
    {
        get
        {
            if (!built && terrain != null && terrain.isGenerated) Build();
            return built;
        }
    }

    void Reset() => FindTerrain();
    void Awake() { if (terrain == null) FindTerrain(); }

    void FindTerrain()
    {
        terrain = GetComponent<MeshGenerator>();
        if (terrain == null) terrain = FindFirstObjectByType<MeshGenerator>(); 
    }

    // ---------- Queries (deals in world space) ---------- 

    public Vector3 LocalToWorld(Vector3 local) => terrain.transform.TransformPoint(local);

    public bool IsWalkable(Vector3 world) =>
        Ready && TryCell(world, out int x, out int z) && walkable[x, z];

    // Distance to the nearest wall in grid units. Negative inside rock, -1 off the map 
    public float Clearance(Vector3 world) =>
        Ready && TryCell(world, out int x, out int z) ? signedDist[x, z] : -1f;

    // Open floor with room around it, not in a lake  
    public bool IsSpawnable(Vector3 world, float minClearance) =>
        Ready && TryCell(world, out int x, out int z)
        && walkable[x, z] && type[x, z] != TerrainType.Water
        && signedDist[x, z] >= minClearance;

    // Exact height of the mesh surface under a point 
    // Cells are split along the top-left to bottom-right diagonal
    // for this I copied how Jake's MeshGenerator builds its triangles  
    public float GroundY(Vector3 world)
    {
        Transform t = terrain.transform;
        Vector3 l = t.InverseTransformPoint(world);
        float gx = Mathf.Clamp(l.x, 0f, w - 1.001f);
        float gz = Mathf.Clamp(l.z, 0f, h - 1.001f);
        int x = (int)gx, z = (int)gz;
        float fx = gx - x, fz = gz - z;

        float bl = height[x, z], br = height[x + 1, z];
        float tl = height[x, z + 1], tr = height[x + 1, z + 1];

        float y = fx + fz <= 1f
            ? bl + fx * (br - bl) + fz * (tl - bl)
            : tr + (1f - fx) * (tl - tr) + (1f - fz) * (br - tr);

        return t.TransformPoint(new Vector3(l.x, y, l.z)).y;
    }

    // Bilinear sample of the distance map
    // too ensure the wall push turns smoothly instead of jumping at every vertex 
    float SampleDist(float lx, float lz)
    {
        float gx = Mathf.Clamp(lx, 0f, w - 1.001f);
        float gz = Mathf.Clamp(lz, 0f, h - 1.001f);
        int x = (int)gx, z = (int)gz;
        float fx = gx - x, fz = gz - z;

        float a = Mathf.Lerp(signedDist[x, z], signedDist[x + 1, z], fx);
        float b = Mathf.Lerp(signedDist[x, z + 1], signedDist[x + 1, z + 1], fx);
        return Mathf.Lerp(a, b, fz);
    }

    // Direction away from the nearest wall and how hard to push: 
    // 0 at 'margin' from the wall, 1 at the wall or inside of a rock   
    public bool WallPush(Vector3 world, float margin, out Vector3 away, out float strength)
    {
        away = Vector3.zero;
        strength = 0f;
        if (!Ready || margin <= 0f) return false;

        Vector3 l = terrain.transform.InverseTransformPoint(world);
        float d = SampleDist(l.x, l.z);
        if (d >= margin) return false;

        const float e = 0.5f;
        float gx = SampleDist(l.x + e, l.z) - SampleDist(l.x - e, l.z);
        float gz = SampleDist(l.x, l.z + e) - SampleDist(l.x, l.z - e);

        Vector3 dir = terrain.transform.TransformDirection(new Vector3(gx, 0f, gz));
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f) return false;

        away = dir.normalized;
        strength = Mathf.Clamp01(1f - d / margin);
        return true;
    }

    // 1 on normal grass    
    // Lower in long grass and water
    // "influence" 0 ignores terrain cost 
    public float SpeedMultiplier(Vector3 world, float influence)
    { 
        if (!Ready || !TryCell(world, out int x, out int z) || !walkable[x, z]) return 1f;
        float relative = Mathf.Max(cost[x, z] / Mathf.Max(terrain.grassCost, 1f), 1f);

        return Mathf.Lerp(1f, 1f / relative, influence);
    }

    public bool TryRandomWalkablePoint(Bounds area, System.Random rng, float minClearance, out Vector3 point, int attempts = 64)
    {
        for (int i = 0; i < attempts; i++)
        {
            Vector3 p = new Vector3(
                Mathf.Lerp(area.min.x, area.max.x, (float)rng.NextDouble()),
                area.center.y,
                Mathf.Lerp(area.min.z, area.max.z, (float)rng.NextDouble()));

            if (!IsSpawnable(p, minClearance)) continue;
            p.y = GroundY(p);
            point = p;
            return true;
        }
        point = area.center;
        return false;
    }

    // ---------- Build ---------- 

    // Vert x,z is along the local x,y,z meaning if we round the local x/z we can get the node 
    bool TryCell(Vector3 world, out int x, out int z)
    {
        Vector3 l = terrain.transform.InverseTransformPoint(world);
        x = Mathf.RoundToInt(l.x);
        z = Mathf.RoundToInt(l.z);
        return x >= 0 && x < w && z >= 0 && z < h;
    }

    void Build()
    {
        TerrainNode[,] nodes = terrain.TerrainNodes;
        w = nodes.GetLength(0);
        h = nodes.GetLength(1);

        walkable = new bool[w, h];
        cost = new float[w, h];
        type = new TerrainType[w, h];
        height = new float[w, h];
        bool[,] rock = new bool[w, h];

        Transform t = terrain.transform;
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                TerrainNode n = nodes[x, z];
                walkable[x, z] = n.isWalkable;
                rock[x, z] = !n.isWalkable;
                cost[x, z] = n.movementCost;
                type[x, z] = n.terrainType;
                height[x, z] = t.InverseTransformPoint(n.worldPosition).y;
            }

        // map edge counts as a wall
        float[,] toWall = Chamfer(rock, true);
        float[,] toFloor = Chamfer(walkable, false);

        signedDist = new float[w, h];
        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
                signedDist[x, z] = walkable[x, z] ? toWall[x, z] : -toFloor[x, z];

        Canyon = terrain.GetComponent<CanyonPathGenerator>();
        built = true;
    }

    // Two-pass chamfer distance transform
    // it uses distance from every node to the nearest source node 
    static float[,] Chamfer(bool[,] source, bool edgeIsSource)
    {
        const float Far = 1e9f, Diag = 1.4142136f;
        int w = source.GetLength(0), h = source.GetLength(1);
        float[,] d = new float[w, h];

        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                bool edge = x == 0 || z == 0 || x == w - 1 || z == h - 1;
                d[x, z] = source[x, z] ? 0f : (edgeIsSource && edge ? 1f : Far);
            }

        for (int z = 0; z < h; z++)
            for (int x = 0; x < w; x++)
            {
                float v = d[x, z];
                if (x > 0) v = Mathf.Min(v, d[x - 1, z] + 1f);
                if (z > 0)
                {
                    v = Mathf.Min(v, d[x, z - 1] + 1f);
                    if (x > 0) v = Mathf.Min(v, d[x - 1, z - 1] + Diag);
                    if (x < w - 1) v = Mathf.Min(v, d[x + 1, z - 1] + Diag);
                }
                d[x, z] = v;
            }

        for (int z = h - 1; z >= 0; z--)
            for (int x = w - 1; x >= 0; x--)
            {
                float v = d[x, z];
                if (x < w - 1) v = Mathf.Min(v, d[x + 1, z] + 1f);
                if (z < h - 1)
                {
                    v = Mathf.Min(v, d[x, z + 1] + 1f);
                    if (x < w - 1) v = Mathf.Min(v, d[x + 1, z + 1] + Diag);
                    if (x > 0) v = Mathf.Min(v, d[x - 1, z + 1] + Diag);
                }
                d[x, z] = v;
            }

        return d;
    }
}
