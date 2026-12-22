using System.Collections.Generic;
using UnityEngine;


// Moves the scenes pens onto the generated canyon when it exists
public class CanyonPenChain : StageSource
{
    [SerializeField] TerrainQuery terrain;
    [SerializeField] LevelData level;
    [Tooltip("Pens in run order. Each pen's forward (blue axis) is turned to face down the canyon meaning its entry gate should be on its back.")]
    [SerializeField] List<Pen> pens = new List<Pen>();

    [Header("Layout (fractions along the main canyon path)")]
    [Range(0f, 0.5f)][SerializeField] float spawnAt = 0.08f;
    [Range(0f, 1f)][SerializeField] float firstPenAt = 0.3f;
    [Range(0f, 1f)][SerializeField] float lastPenAt = 0.92f;
    [Tooltip("How many path samples a pen may slide from even spacing to find a narrow spot.")]
    [Min(0)][SerializeField] int searchWindow = 15;
    [Tooltip("Extra path samples kept clear around a branch that rejoins the canyon.")]
    [Min(0)][SerializeField] int junctionMargin = 10;

    [Header("Fields")]
    [SerializeField] Vector3 spawnSize = new Vector3(10f, 1f, 10f);
    [Tooltip("Sideways padding. The canyon walls do the real containment so this can be generous.")]
    [Min(0f)][SerializeField] float fieldPadSide = 25f;
    [Tooltip("Padding along the canyon. Keep it small or sheep can wander past the target pen.")]
    [Min(0f)][SerializeField] float fieldPadAlong = 4f;

    [Header("Map edges")]
    [Tooltip("Put the last pen straight across the far edge of the map, where the canyon always leaves.")]
    [SerializeField] bool lastPenAtFarEdge = true;
    [Tooltip("A cap to block the gap left at the start of the level.")]
    [SerializeField] Transform startCap;
    [Tooltip("How far the middle of each edge object sits in from the map edge. 0 = straddling the border.")]
    [SerializeField] float edgeInset = 0f;

    readonly List<int> penIndex = new List<int>();
    IReadOnlyList<Vector3> path;
    int spawnIndex;
    bool placed;

    public override bool IsReady
    {
        get
        {
            if (!placed && terrain != null && terrain.Ready) Place();
            return placed;
        }
    }

    public override bool TryGetNext(int index, LevelStage previous, out LevelStage next)
    {
        next = default;
        if (!IsReady || index >= pens.Count) return false;

        int from = index == 0 ? 0 : penIndex[index - 1];
        next.pen = pens[index];
        next.field = SectionBounds(from, penIndex[index]);
        return true;
    }

    void Place()
    {
        path = terrain.Canyon.SmoothPath;
        int last = path.Count - 1;
        bool[] blocked = BypassSpans();

        spawnIndex = Mathf.RoundToInt(spawnAt * last);

        penIndex.Clear();
        int prev = spawnIndex;
        for (int i = 0; i < pens.Count; i++)
        {
            int best;
            if (lastPenAtFarEdge && i == pens.Count - 1)
            {
                best = last;
                PlaceAcrossEdge(pens[i].transform, last, true);
            }
            else
            {
                float f = pens.Count == 1
                    ? lastPenAt
                    : Mathf.Lerp(firstPenAt, lastPenAt, i / (float)(pens.Count - 1));

                best = PickNarrowest(Mathf.RoundToInt(f * last), prev + 10, last - 1, blocked);
                PlacePen(pens[i], best);
            }

            penIndex.Add(best);
            prev = best;
        }

        if (startCap != null) PlaceAcrossEdge(startCap, 0, false);

        // this is just to keep field bounds useful for if we want to have the regular pen chain free of the canyon
        for (int i = 0; i < pens.Count; i++)
            pens[i].fieldBounds = SectionBounds(penIndex[i], i + 1 < pens.Count ? penIndex[i + 1] : last);

        Vector3 spawnCentre = terrain.LocalToWorld(path[spawnIndex]);
        spawnCentre.y = terrain.GroundY(spawnCentre);
        level.spawnField = new Bounds(spawnCentre, spawnSize);
        level.SetStage(new LevelStage { field = SectionBounds(0, penIndex.Count > 0 ? penIndex[0] : last) });

        Physics.SyncTransforms();   // pen colliders must be in their new place before TryAdmit runs    
        placed = true;
    }

    // I need the narrowest part of the floor to try and get the plen to seal the end of the canyon 
    int PickNarrowest(int target, int min, int max, bool[] blocked)
    {
        min = Mathf.Min(min, max);
        int best = Mathf.Clamp(target, min, max);
        float bestScore = float.MaxValue;

        for (int i = Mathf.Max(min, target - searchWindow); i <= Mathf.Min(max, target + searchWindow); i++)
        {
            if (blocked[i]) continue;
            float clearance = terrain.Clearance(terrain.LocalToWorld(path[i])); 
            if (clearance <= 0f) continue;

            float score = clearance + 0.01f * Mathf.Abs(i - target); 
            if (score < bestScore) { bestScore = score; best = i; }
        }

        if (bestScore == float.MaxValue) 
            Debug.LogWarning($"CanyonPenChain: no clear spot near sample {target}; the pen may sit beside a branch.", this);
        return best;
    }

    // this ensures that a branch's junctions are kept clear of pens  
    bool[] BypassSpans()
    {
        bool[] blocked = new bool[path.Count];
        foreach (List<Vector3> branch in terrain.Canyon.Branches)
        {
            if (branch.Count < 2) continue;
            int a = NearestSample(branch[0], out _);
            int b = NearestSample(branch[branch.Count - 1], out float endGap);
            if (endGap > 1f) continue;   // dead end: no  way round 
            if (a > b) (a, b) = (b, a);

            for (int i = Mathf.Max(0, a - junctionMargin); i <= Mathf.Min(path.Count - 1, b + junctionMargin); i++)
                blocked[i] = true;
        }
        return blocked;
    }

    int NearestSample(Vector3 p, out float gap)
    {
        int best = 0;
        float bestD = float.MaxValue;
        for (int i = 0; i < path.Count; i++)
        {
            float dx = path[i].x - p.x, dz = path[i].z - p.z;
            float d = dx * dx + dz * dz;
            if (d < bestD) { bestD = d; best = i; }
        }
        gap = Mathf.Sqrt(bestD);
        return best;
    }

    // rests the lowest part of the pen on the floor 
    void PlacePen(Pen pen, int i)
    {
        Transform t = pen.transform;

        // I measure before moving because turning about the vertical axis doesnt change heights    
        float baseOffset = TryGetBottom(t, out float bottom) ? t.position.y - bottom : 0f;

        Vector3 along = path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)];
        Vector3 fwd = terrain.Terrain.transform.TransformDirection(along);
        float yaw = Mathf.Atan2(fwd.x, fwd.z) * Mathf.Rad2Deg;

        Vector3 pos = terrain.LocalToWorld(path[i]);
        pos.y = terrain.GroundY(pos) + baseOffset;

        t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f) * t.rotation);
    }

    static bool TryGetBottom(Transform root, out float bottom)
    {
        bottom = float.MaxValue;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            bottom = Mathf.Min(bottom, r.bounds.min.y);
        return bottom < float.MaxValue;
    }

    // Should end up just past the target pen   
    Bounds SectionBounds(int from, int to)
    {
        Vector3 min = path[from], max = path[from];
        for (int i = from; i <= to; i++)
        {
            min = Vector3.Min(min, path[i]);
            max = Vector3.Max(max, path[i]);
        }
        min -= new Vector3(fieldPadSide, 50f, fieldPadAlong);
        max += new Vector3(fieldPadSide, 50f, fieldPadAlong);

        Transform t = terrain.Terrain.transform;
        Bounds b = new Bounds(t.TransformPoint(min), Vector3.zero);
        for (int c = 1; c < 8; c++)
            b.Encapsulate(t.TransformPoint(new Vector3(
                (c & 1) == 0 ? min.x : max.x,
                (c & 2) == 0 ? min.y : max.y,
                (c & 4) == 0 ? min.z : max.z)));
        return b;
    }

    // After testing some of the most consistant ways to cover the end of the canyon I found this
    // It puts the objects middle on the canyon where it crosses a map edge and rests it on the floor 
    // With the right prefab for the pen you can consistantly provide a solid goal for the sheep
    // additionally rotation and scale are left as they are set in the scene to aid with coverage 
    void PlaceAcrossEdge(Transform t, int sample, bool farEdge)
    {
        if (!TryGetBounds(t, out Bounds b)) return;
        Transform terrainT = terrain.Terrain.transform;

        // path[0] sits on z = 0 and the last sample on z = worldZ 
        float edgeZ = path[sample].z;
        float z = farEdge ? edgeZ - edgeInset : edgeZ + edgeInset;
        Vector3 target = terrainT.TransformPoint(new Vector3(path[sample].x, 0f, z));

        // dont want to try and sample te edge of the map and miss so sample a step inside of the map
        float inside = farEdge ? edgeZ - 1f : edgeZ + 1f;
        float groundY = terrain.GroundY(terrainT.TransformPoint(new Vector3(path[sample].x, 0f, inside)));

        Vector3 pos = t.position + (target - b.center);
        pos.y = groundY + (t.position.y - b.min.y);
        t.position = pos;
    }

    // combined bounds of everything visable on the object
    static bool TryGetBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return found;
    }
}
