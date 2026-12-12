using System;
using System.Collections.Generic;
using UnityEngine;

// A single pen in a chain put on the pen root  
public class Pen : MonoBehaviour
{
    [SerializeField] Collider area; //  a trigger collider covering the inside of the pen
    [SerializeField] GameObject entryGate; // active = shut
    [SerializeField] GameObject exitGate;
    [Tooltip("World space. Where sheep may roam while this pen is the target. Must also cover the previous pen, since that's where they start.")]
    public Bounds fieldBounds = new Bounds(Vector3.zero, new Vector3(80f, 1f, 80f));

    readonly List<SheepAgent> penned = new List<SheepAgent>();

    public int Count => penned.Count;
    public bool AcceptingSheep { get; private set; }
    public Vector3 Centre => area.bounds.center;

    public event Action<SheepAgent> OnSheepEntered;   // fires once per sheep -> counter, bleat, etc.

    void Awake()
    {
        SetShut(entryGate, true);
        SetShut(exitGate, true);
    }

    public void OpenEntry()
    {
        SetShut(entryGate, false);
        SetShut(exitGate, true);
        AcceptingSheep = true;
    }

    public void CloseEntry()
    {
        AcceptingSheep = false;
        SetShut(entryGate, true);
    }

    // opens the far side and lets the sheep go
    public void Release()
    {
        SetShut(exitGate, false);
        foreach (SheepAgent s in penned) s.LeavePen();
        penned.Clear();
    }

    // called by the FlockManager after each sheep moves. Only ever succeeds once per sheep.
    public bool TryAdmit(SheepAgent s)
    {
        if (!AcceptingSheep || s.Pen != null || !Contains(s.transform.position)) return false;
        s.EnterPen(this);
        penned.Add(s);
        OnSheepEntered?.Invoke(s);
        return true;
    }

    public bool Contains(Vector3 p)
    {
        p.y = area.bounds.center.y;
        return (area.ClosestPoint(p) - p).sqrMagnitude < 1e-6f;   // returns p itself when p is inside
    }

    public Vector3 ClampInside(Vector3 p)
    {
        float y = p.y;
        p.y = area.bounds.center.y;
        p = area.ClosestPoint(p);
        p.y = y;
        return p;
    }

    static void SetShut(GameObject gate, bool shut) { if (gate != null) gate.SetActive(shut); }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green; Gizmos.DrawWireCube(fieldBounds.center, fieldBounds.size);
    }
}