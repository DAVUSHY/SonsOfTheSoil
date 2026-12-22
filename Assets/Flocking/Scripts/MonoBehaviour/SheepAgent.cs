using System.Collections.Generic;
using UnityEngine;
using FlockingTypes;

// I have removed the update from the agent instead having the flock manager handling ComputeSteering and Apply in a controlled order 
// This is important because the flocking rules are read only in pass 1, and the sheep must all see the same state of the flock when computing their steering 
public class SheepAgent : MonoBehaviour
{
    [SerializeField] float bodyRadius = 0.4f;  // size for the obstacle sphere cast
    [SerializeField] float turnSpeedDeg = 270f;

    public FlockSettings Settings { get; private set; }
    public Vector3 Velocity { get; private set; }
    public SheepState State { get; private set; }
    public float Stress => stress;
    public Vector3 PendingSteer { get; set; }    // written to in pass 1 then applied in pass 2

    TerrainQuery terrain; // optional if this field is null it will default to flat plane behaviour 

    float timeInState;
    float stress;
    float speedJitter = 1f;
    Vector3 wanderTarget;
    System.Random rng;

    float lastDogDistance = float.MaxValue;
    Vector3 lastDogDirection;
    int runningNeighbours;
    float lastDistanceToCentre;

    public Pen Pen { get; private set; } // set on entry cleared on exit  
    public void EnterPen(Pen p) => Pen = p;
    public void LeavePen() => Pen = null;

    public void Init(FlockSettings s, int seed, float jitter, TerrainQuery terrainQuery)
    {
        terrain = terrainQuery;
        Settings = s;
        rng = new System.Random(seed);
        speedJitter = jitter;
        State = SheepState.Graze;
        timeInState = 0f;
        stress = 0f;
        Velocity = Vector3.zero;
        float a = (float)(rng.NextDouble() * 2.0 * System.Math.PI);
        wanderTarget = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
    }

    //  ---------- Pass 1: decide ----------  

    public Vector3 ComputeSteering(SteeringContext ctx)
    {
        StateMovement m = Settings.ForState(State);
        RulesWeights w = Settings.weights;
        Vector3 pos = transform.position;
        // if in a pen, use the pen centre for cohesion and rejoining! 
        Vector3 centre = Pen != null ? Pen.Centre : ctx.flock.centre;
        Vector3 toDog = FlockMath.Flat(ctx.dogPos - pos);

        lastDogDistance = toDog.magnitude;
        lastDogDirection = lastDogDistance > 1e-4f ? toDog / lastDogDistance : transform.forward;

        lastDistanceToCentre = FlockMath.Flat(centre - pos).magnitude;
        runningNeighbours = 0;
        foreach (SheepAgent n in ctx.neighbours)
            if (n.State == SheepState.Run) runningNeighbours++;

        Vector3 steer = Vector3.zero;
        steer += Norm(Separation(ctx.neighbours, pos, w.separationRadius), m) * w.separation;
        steer += Norm(Alignment(ctx.neighbours, m), m) * (w.alignment * m.alignmentScale);

        steer += Norm(Cohesion(ctx.neighbours, centre, pos, m), m) * (w.cohesion * m.cohesionScale);

        if (lastDogDistance < FlightRadius())
            steer += Norm(ToSteer(pos - ctx.dogPos, m), m) * w.flee;

        if (State == SheepState.Graze)
            steer += Norm(Wander(ctx.dt, m), m) * m.wanderStrength;

        steer += Norm(Containment(ctx.level, pos, w, m), m) * w.containment;
        //steer += TerrainContainment(pos, w, m) * w.terrainWalls;    
        steer = SlideAlongWalls(steer, pos, w);

        Vector3 avoid = ObstacleAvoidance(ctx.level, pos, w);
        if (avoid.sqrMagnitude > 0f)
            steer = avoid.normalized * w.obstacle;     // fences have priority over the flock because otherwise they can walk through walls 

        steer.y = 0f;
        return steer;
    }

    Vector3 Separation(List<SheepAgent> neighbours, Vector3 pos, float radius)
    {
        Vector3 push = Vector3.zero;
        foreach (SheepAgent n in neighbours)
        {
            Vector3 offset = FlockMath.Flat(pos - n.transform.position);
            float d = offset.magnitude;
            if (d > 0f && d < radius) push += (offset / d) * (radius / d - 1f);
        }
        return Vector3.ClampMagnitude(push, 3f);
    }

    Vector3 Alignment(List<SheepAgent> neighbours, StateMovement m)
    {
        Vector3 sum = Vector3.zero;
        foreach (SheepAgent n in neighbours) sum += n.Velocity;
        return ToSteer(sum, m);  // only the dir matters here
    }

    Vector3 Cohesion(List<SheepAgent> neighbours, Vector3 flockCentre, Vector3 pos, StateMovement m)
    {
        Vector3 local = flockCentre;
        if (neighbours.Count > 0)
        {
            local = Vector3.zero;
            foreach (SheepAgent n in neighbours) local += n.transform.position;
            local /= neighbours.Count;
        }
        float fear = Mathf.Clamp01(stress * Settings.dog.fearCohesion);
        return ToSteer(Vector3.Lerp(local, flockCentre, fear) - pos, m);   // based on King et al.: scared sheep head for the centre 
    }

    Vector3 Wander(float dt, StateMovement m)
    {
        float a = (float)(rng.NextDouble() * 2.0 * System.Math.PI);
        float r = Mathf.Sqrt((float)rng.NextDouble());
        Vector3 nudge = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
        // sqrt(dt) since a random walk scaled by dt drifts more and more as time goes on, but its best if the wander to be independent of frame rate
        wanderTarget = (wanderTarget + nudge * m.wanderRate * Mathf.Sqrt(dt)).normalized;
        return ToSteer(FlockMath.Flat(transform.forward) * 2f + wanderTarget, m);
    }

    Vector3 Containment(LevelData level, Vector3 pos, RulesWeights w, StateMovement m)
    {
        Vector3 predicted = pos + Velocity * w.containmentLookAhead;

        if (Pen != null)   // penned: the pen replaces the field
            return Pen.Contains(predicted) ? Vector3.zero : ToSteer(Pen.Centre - pos, m);

        if (level == null) return Vector3.zero;
        Bounds field = level.Field;
        if (FlockMath.ContainsXZ(field, predicted)) return Vector3.zero;

        // Push straight back across the nearest edge rather than towards the centre,
        // which in a winding canyon can be on the other side of a rock wall    
        Vector3 inside = field.ClosestPoint(new Vector3(predicted.x, field.center.y, predicted.z));
        return ToSteer(inside - predicted, m);
    }

    // Pushes away from canyon walls before the sheep gets there 
    // It samples where the sheep is about to be, so it can turn  early 
    Vector3 TerrainContainment(Vector3 pos, RulesWeights w, StateMovement m)
    {
        if (terrain == null || !terrain.Ready) return Vector3.zero;

        Vector3 predicted = pos + Velocity * w.containmentLookAhead;
        if (!terrain.WallPush(predicted, w.wallMargin, out Vector3 away, out float strength))
            return Vector3.zero;

        return Norm(ToSteer(away, m), m) * strength;
    }

    // when near a wall, drop the part of the steering that points into it, pushing out
    // Flee or cohesion when at a rock makes them run along it and round the bend
    // whereas before the sheep just ran into them and could get stuck
    Vector3 SlideAlongWalls(Vector3 steer, Vector3 pos, RulesWeights w)
    {
        if (terrain == null || !terrain.Ready) return steer;

        Vector3 predicted = pos + Velocity * w.containmentLookAhead;
        if (!terrain.WallPush(predicted, w.wallMargin, out Vector3 away, out float strength))
            return steer;

        float into = Vector3.Dot(steer, away);
        if (into < 0f) steer -= away * (into * strength);

        return steer + away * (w.terrainWalls * strength);
    }

    // has a limit for when the dog or the crowd overpowers steering
    // The step slides along the wall instead of stoppingto prevent old bugs where the sheep would pile up
    Vector3 KeepOnWalkable(Vector3 from, Vector3 to)
    {
        // If Already off the floor? Let the wall push bring it back 
        if (terrain.IsWalkable(to) || !terrain.IsWalkable(from)) return to;

        if (terrain.WallPush(to, 1f, out Vector3 n, out _))
        {
            Vector3 step = to - from;
            float stepIn = Vector3.Dot(step, n);
            if (stepIn < 0f) step -= n * stepIn;

            float velIn = Vector3.Dot(Velocity, n);
            if (velIn < 0f) Velocity -= n * velIn;

            Vector3 slid = from + step;
            if (terrain.IsWalkable(slid)) return slid;
        }

        return from;
    }

    Vector3 ObstacleAvoidance(LevelData level, Vector3 pos, RulesWeights w)
    {
        if (level == null || Velocity.sqrMagnitude < 1e-4f) return Vector3.zero;

        Vector3 fwd = Velocity.normalized;
        if (!Physics.SphereCast(pos + Vector3.up * bodyRadius, bodyRadius, fwd, out RaycastHit hit,
                                w.lookAheadDistance, level.obstacleMask, QueryTriggerInteraction.Ignore))
            return Vector3.zero;

        Vector3 n = FlockMath.Flat(hit.normal);
        Vector3 away = n - Vector3.Dot(n, fwd) * fwd;  // keep only the sideways part
        if (away.sqrMagnitude < 1e-4f) away = new Vector3(fwd.z, 0f, -fwd.x);   // head on  turn right
        return away;
    }

    // Reynolds: desired velocity minus current 
    // Jitter scales the desired speed so it works both ways 
    Vector3 ToSteer(Vector3 direction, StateMovement m)
    {
        direction.y = 0f;

        if (direction.sqrMagnitude < 1e-8f) return Vector3.zero;
        return direction.normalized * (m.maxSpeed * speedJitter) - Velocity;
    }

    // Found that normalising small vectors to 1 can cause jittery behaviour
    // Went for scaling by max speed and capping at 1 and has proven stable without much jitter if any 
    Vector3 Norm(Vector3 v, StateMovement m) =>
        Vector3.ClampMagnitude(v / Mathf.Max(m.maxSpeed, 0.01f), 1f);

    float FlightRadius() =>
        Settings.dog.baseFlightRadius + Settings.dog.extraFlightAtFullStress * stress;

    // ---------- Pass 2: act ----------

    public void Apply(Vector3 steer, float dt)
    {
        StateMovement m = Settings.ForState(State);
        bool onTerrain = terrain != null && terrain.Ready;

        // like our dog the sheep will be affected by long grass and water 
        float ground = onTerrain ? terrain.SpeedMultiplier(transform.position, Settings.weights.terrainCostInfluence) : 1f;

        Vector3 force = Vector3.ClampMagnitude(steer, m.maxForce);
        Vector3 v = Vector3.ClampMagnitude(Velocity + force * dt, m.maxSpeed * speedJitter * ground);
        v.y = 0f;
        Velocity = v;

        Vector3 p = transform.position + Velocity * dt;

        if (onTerrain)
            p.y = KeepOnWalkable(transform.position, p).y;

        if (Pen != null)
        {
            // hard limit, since steering alone can be overwhelmed by the dog or the crowd 
            Vector3 inside = Pen.ClampInside(p);
            Vector3 back = FlockMath.Flat(inside - p);
            if (back.sqrMagnitude > 1e-8f)
            {
                Vector3 n = back.normalized;
                float outward = Vector3.Dot(Velocity, n); // negative = heading out     
                if (outward < 0f) Velocity -= n * outward; // keep the slide along the edge 
                p = inside;
            }
        }

        // to folow terrain, this includes the lake beds which ive found to look quite good when they move through it
        // Shame about the nature of our camera not being able to show it very well
        if (onTerrain)
            p.y = terrain.GroundY(p);

        transform.position = p;

        if (lastDogDistance < Settings.dog.awarenessRadius && lastDogDistance >= FlightRadius())
            TurnTowards(lastDogDirection, dt);  // watching the dog, no state change
        else if (Velocity.magnitude > m.maxSpeed * 0.25f)
            TurnTowards(Velocity, dt);

        UpdateStress(dt);
        UpdateState(dt);
    }

    void TurnTowards(Vector3 dir, float dt)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-6f) return;
        Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeedDeg * dt);
    }

    void UpdateStress(float dt)
    {
        DogResponse d = Settings.dog;
        stress += (lastDogDistance < FlightRadius() ? d.stressGainPerSec : -d.stressDecayPerSec) * dt;
        stress = Mathf.Clamp01(stress);
    }

    void UpdateState(float dt)
    {
        timeInState += dt;
        SheepState next = State;
        StateTiming t = Settings.timing;
        DogResponse d = Settings.dog;

        if (lastDogDistance < FlightRadius())
        {
            next = SheepState.Run;  // the dog skips the timer, with it being the players interface with the game, I dont want the same responsiveness issues as flock 2009
        }
        else if (timeInState >= t.minTimeInState)
        {
            CopySettings c = Settings.copying;
            float runChance = (c.baseRunChancePerSec + c.extraPerRunningNeighbour * runningNeighbours) * dt;

            if (State != SheepState.Run && Chance(runChance))
                next = SheepState.Run; // Ginelli: running spreads 
            else if (State == SheepState.Run && stress < d.calmStress)
                next = SheepState.Walk;
            else if (State == SheepState.Walk && stress < d.calmStress
                     && lastDistanceToCentre <= t.rejoinDistance
                     && Chance(t.walkToGrazeChancePerSec * dt))
                next = SheepState.Graze;
            else if (State == SheepState.Graze
                     && (lastDistanceToCentre > t.rejoinDistance || Chance(t.grazeToWalkChancePerSec * dt)))
                next = SheepState.Walk;
        }

        if (next != State) { State = next; timeInState = 0f; }
    }

    bool Chance(float p) => rng.NextDouble() < p;

    void OnDrawGizmosSelected()
    {
        if (Settings == null) return;
        Vector3 p = transform.position;
        Gizmos.color = Color.cyan; Gizmos.DrawWireSphere(p, Settings.perception.neighbourRadius);
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(p, Settings.weights.separationRadius);
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(p, FlightRadius());
        Gizmos.color = Color.white; Gizmos.DrawLine(p, p + Velocity);
    }
}