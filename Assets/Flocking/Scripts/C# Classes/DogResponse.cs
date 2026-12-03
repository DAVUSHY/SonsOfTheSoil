using UnityEngine;

public class DogResponse
{
    [Min(0f)] public float awarenessRadius = 20f; 
    [Min(0f)] public float baseFlightRadius = 8f; // must fit inside awareness: OnValidate 
    [Min(0f)] public float extraFlightAtFullStress = 6f; // flight zone grows with stress   
    [Min(0f)] public float stressGainPerSec = 0.5f; 
    [Min(0.01f)] public float stressDecayPerSec = 0.1f; // 0 = scared sheep doesnt calm down    
    [Range(0f, 5f)] public float fearCohesion = 1f;  // how quickly stress pulls cohesion to the flock centre (King et al.)
    [Range(0.01f, 1f)] public float calmStress = 0.2f; // if 0 sheep never leave Run  otherwise it walks below calmStress value
}
