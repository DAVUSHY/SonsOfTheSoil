using UnityEngine;
using FlockingTypes;

[CreateAssetMenu(fileName = "FlockSettings", menuName = "Scriptable Objects/FlockSettings")]
public class FlockSettings : ScriptableObject
{
    public PerceptionSettings perception = new PerceptionSettings();
    public RulesWeights weights = new RulesWeights();

    public StateMovement graze = new StateMovement
    {
        maxSpeed = 0.3f,
        maxForce = 1f,
        alignmentScale = 0.2f,
        cohesionScale = 0.5f,
        wanderStrength = 1f,
        wanderRate = 1.5f
    };
    public StateMovement walk = new StateMovement { maxSpeed = 1.2f, maxForce = 2f, alignmentScale = 0.7f, cohesionScale = 1f };
    public StateMovement run = new StateMovement { maxSpeed = 4f, maxForce = 6f, alignmentScale = 1.5f, cohesionScale = 1.2f };

    public DogResponse dog = new DogResponse();
    public CopySettings copying = new CopySettings();
    public StateTiming timing = new StateTiming();
    [Range(0f, 50f)] public float speedJitterPercent = 10f;

    public StateMovement ForState(SheepState s) => s switch
    {
        SheepState.Graze => graze,
        SheepState.Walk => walk,
        SheepState.Run => run,
        _ => throw new System.ArgumentOutOfRangeException(nameof(s), s, "No StateMovement for this state")
    };

    void OnValidate()
    {
        // Crossfield limits since a sliders ends are fixed numbers
        weights.separationRadius = Mathf.Min(weights.separationRadius, perception.neighbourRadius * 0.95f);


        // base flight + full stress extra must stay inside the awareness radius
        float maxFlight = dog.awarenessRadius * 0.95f;
        dog.baseFlightRadius = Mathf.Min(dog.baseFlightRadius, maxFlight);
        dog.extraFlightAtFullStress = Mathf.Min(dog.extraFlightAtFullStress, maxFlight - dog.baseFlightRadius);

        // most probably a mistake so ive added some warnings 
        if (!(graze.maxSpeed < walk.maxSpeed && walk.maxSpeed < run.maxSpeed))
            Debug.LogWarning($"{name}: max speeds usually rise graze < walk < run.", this);
    }
}
