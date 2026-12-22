using UnityEngine;
using System.Collections;

public class SheepSpawner : MonoBehaviour
{

    public int seed = 0;
    public int count = 30;
    public SheepAgent prefab;
    [SerializeField] FlockManager manager;   // settings and level come from here: one place to set them

    [Header("Terrain")]
    [Tooltip("Optional. When set, sheep spawn on open canyon floor and follow the ground.")]
    [SerializeField] TerrainQuery terrain;
    [Tooltip("Optional. Waits for this to finish setting up, since it may move the spawn field.")]
    [SerializeField] StageSource stages;
    [Min(0f)][SerializeField] float minWallClearance = 2f;
     
    [Header("Ground (only use without a terrainQuery)")] 
    [SerializeField] LayerMask groundMask = 1;
    [SerializeField] float rayStartAbove = 50f; 
    [SerializeField] float rayExtraBelow = 50f;
    IEnumerator Start()
    {
        if (terrain != null) yield return new WaitUntil(() => terrain.Ready);
        if (stages != null) yield return new WaitUntil(() => stages.IsReady); 
        Spawn();    
    }

    // Seeded generator drawn in a fixed order, to ensure that the same seed always provides the same flock
    public void Spawn()
    {
        var rng = new System.Random(seed);
        FlockSettings settings = manager.Settings;
        Bounds zone = manager.Level.spawnField;
        bool useTerrain = terrain != null && terrain.Ready; 

        for (int i = 0; i < count; i++)
        {
            Vector3 p;
            if (useTerrain)
            {
                if (!terrain.TryRandomWalkablePoint(zone, rng, minWallClearance, out p))
                    Debug.LogWarning($"SheepSpawner: no open floor found for Sheep_{i:00} in the spawn field. Is it over the canyon?", this);
            }
            else
            {
                p = RaycastSpawn(zone, rng, i);
            }

            float yaw = (float)(rng.NextDouble() * 360.0);
            SheepAgent a = Instantiate(prefab, p, Quaternion.Euler(0f, yaw, 0f), transform);
            a.name = $"Sheep_{i:00}";

            float jitter = 1f + (float)(rng.NextDouble() * 2.0 - 1.0) * settings.speedJitterPercent / 100f;
            a.Init(settings, rng.Next(), jitter, useTerrain ? terrain : null);
            manager.Register(a);
        }
    }

    Vector3 RaycastSpawn(Bounds zone, System.Random rng, int i)
    {
        float x = Mathf.Lerp(zone.min.x, zone.max.x, (float)rng.NextDouble());
        float z = Mathf.Lerp(zone.min.z, zone.max.z, (float)rng.NextDouble());
        Vector3 p = new Vector3(x, zone.center.y, z);

        float rayTop = zone.max.y + rayStartAbove;
        float rayLength = (zone.max.y - zone.min.y) + rayStartAbove + rayExtraBelow;

        if (Physics.Raycast(new Vector3(x, rayTop, z), Vector3.down, out RaycastHit hit,
                            rayLength, groundMask, QueryTriggerInteraction.Ignore))
            p.y = hit.point.y;
        else
            Debug.LogWarning($"SheepSpawner: no ground under Sheep_{i:00} at ({x:F1}, {z:F1}); using zone centre height.", this);

        return p;
    }
}