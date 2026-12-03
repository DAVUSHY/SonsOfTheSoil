using UnityEngine;

public class SheepSpawner : MonoBehaviour
{

    public int seed = 0;
    public int count = 30;
    public SheepAgent prefab;
    [SerializeField] FlockManager manager;   // settings and level come from here: one place to set them

    [Header("Ground")]
    [SerializeField] LayerMask groundMask = 1;
    [SerializeField] float rayStartAbove = 50f; 
    [SerializeField] float rayExtraBelow = 50f;     

    void Start() => Spawn();


    // Seeded generator drawn in a fixed order, to ensure that the same seed always provides the same flock
    public void Spawn()
    {
        var rng = new System.Random(seed);
        FlockSettings settings = manager.Settings;
        Bounds zone = manager.Level.spawnField;

        float rayTop = zone.max.y + rayStartAbove;
        float rayLength = (zone.max.y - zone.min.y) + rayStartAbove + rayExtraBelow;

        for (int i = 0; i < count; i++)
        {
            float x = Mathf.Lerp(zone.min.x, zone.max.x, (float)rng.NextDouble());
            float z = Mathf.Lerp(zone.min.z, zone.max.z, (float)rng.NextDouble());
            float yaw = (float)(rng.NextDouble() * 360.0);

            Vector3 p = new Vector3(x, zone.center.y, z);

            if (Physics.Raycast(new Vector3(x, rayTop, z), Vector3.down, out RaycastHit hit,
                                rayLength, groundMask, QueryTriggerInteraction.Ignore))
            {
                p.y = hit.point.y;
            }
            else
            {
                Debug.LogWarning($"SheepSpawner: no ground under Sheep_{i:00} at ({x:F1}, {z:F1}); using zone centre height.", this);
            }

            SheepAgent a = Instantiate(prefab, p, Quaternion.Euler(0f, yaw, 0f), transform);
            a.name = $"Sheep_{i:00}";

            float jitter = 1f + (float)(rng.NextDouble() * 2.0 - 1.0) * settings.speedJitterPercent / 100f;
            a.Init(settings, rng.Next(), jitter);
            manager.Register(a);
        }
    }
}