using System.Collections.Generic;
using UnityEngine;
using FlockingTypes;

public class FlockManager : MonoBehaviour
{
    [SerializeField] FlockSettings settings;
    [SerializeField] LevelData level;
    [Tooltip("Optional. Leave empty until the dog exists, or drag any Transform in to test.")]
    [SerializeField] Transform dog;
    [SerializeField] ScoreManager scoreManager; // optional, for scoring when sheep enter the pen
    [SerializeField] FlockMetrics metrics; // optional
    [SerializeField] FlockState state; // serialised to allow for tracking in the inspector

    public FlockSettings Settings => settings; 
    public LevelData Level => level;
    public FlockState State => state; 
    public IReadOnlyList<SheepAgent> Sheep => sheep;
    public float LastTickMs { get; private set; } 
        
    readonly List<SheepAgent> sheep = new List<SheepAgent>();
    readonly List<SheepAgent> neighbours = new List<SheepAgent>();  
    readonly System.Diagnostics.Stopwatch stopwatch = new System.Diagnostics.Stopwatch();
    INeighbourQuery query;
    PerceptionSettings.NeighbourMode activeMode; 

    // Out of every flight and awareness radius, but finite so directions stay valid 
    static readonly Vector3 NoDog = new Vector3(1e6f, 0f, 1e6f);
    public void Register(SheepAgent a)
    {
        if (!sheep.Contains(a)) sheep.Add(a);
    }

    public void Unregister(SheepAgent a) => sheep.Remove(a);

    void Update() => Tick(Time.deltaTime);

    public void Tick(float dt)
    {
        if (sheep.Count == 0 || dt <= 0f) return;
        stopwatch.Restart();

        if (query == null || activeMode != settings.perception.mode)
            SelectQuery(settings.perception.mode);           // lets you switch mode at runtime 

        query.Rebuild(sheep);
        state = ComputeFlockState();
        Vector3 dogPos = dog != null ? dog.position : NoDog;

        // Pass 1
        // every sheep decides from the same snapshot of positions
        for (int i = 0; i < sheep.Count; i++)
        {
            query.Find(sheep[i], neighbours);
            var ctx = new SteeringContext
            {
                neighbours = neighbours,
                flock = state,
                dogPos = dogPos,
                level = level,
                dt = dt
            };
            sheep[i].PendingSteer = sheep[i].ComputeSteering(ctx);
        }

        // Pass 2
        // every sheep moves    
        Pen pen = level != null ? level.CurrentPen : null;
        for (int i = 0; i < sheep.Count; i++)
        {
            sheep[i].Apply(sheep[i].PendingSteer, dt);
            if (pen != null) pen.TryAdmit(sheep[i]);   // no-op unless the pen is open and this sheep isn't penned yet
        }


        stopwatch.Stop();
        LastTickMs = (float)stopwatch.Elapsed.TotalMilliseconds;

        if (metrics != null) metrics.Sample(state, sheep, dt);
    }

    FlockState ComputeFlockState()
    {
        var fs = new FlockState { count = sheep.Count, furthest = sheep[0] };

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < sheep.Count; i++) sum += sheep[i].transform.position;
        fs.centre = sum / sheep.Count;

        for (int i = 0; i < sheep.Count; i++)
        {
            float d = FlockMath.Flat(sheep[i].transform.position - fs.centre).magnitude;
            if (d > fs.spread) { fs.spread = d; fs.furthest = sheep[i]; }
        }

        // Strombom's f(N): gathered when everyone is within Ra * N^(2/3) of the centre  
        float threshold = settings.weights.separationRadius * Mathf.Pow(fs.count, 2f / 3f);
        fs.cohesive = fs.spread < threshold;
        return fs;
    }

    void SelectQuery(PerceptionSettings.NeighbourMode m)
    {
        activeMode = m;
        query = new BruteForceQuery(settings);
    }
}