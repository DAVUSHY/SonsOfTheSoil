using UnityEngine;

// Are where the loose flock is currently working in
// sheep and the flock manager read this with only the round manager and CanyonPenChain writing!
public class LevelData : MonoBehaviour
{
    [Tooltip("World space, x/z used. The field the flock starts in. Replaced each time a stage begins.")] 
    [SerializeField] Bounds fieldBounds = new Bounds(Vector3.zero, new Vector3(80f, 1f, 80f));
    public Bounds spawnField = new Bounds(Vector3.zero, new Vector3(15f, 1f, 15f));
    public LayerMask obstacleMask;   // fences and rocks etc etc

    public Bounds Field => fieldBounds;
    public Pen CurrentPen { get; private set; }

    public void SetStage(LevelStage stage)
    {
        fieldBounds = stage.field;
        CurrentPen = stage.pen; 
    }

    void OnDrawGizmos() 
    {
        Gizmos.color = Color.green; Gizmos.DrawWireCube(fieldBounds.center, fieldBounds.size);
        Gizmos.color = Color.yellow; Gizmos.DrawWireCube(spawnField.center, spawnField.size); 
    }
}