using System.Collections.Generic;
using UnityEngine;

// now takes the whole settings asset so it can read the separation radius  
public class BruteForceQuery : INeighbourQuery
{
    readonly FlockSettings settings;
    List<SheepAgent> all;

    public BruteForceQuery(FlockSettings settings) => this.settings = settings;

    public void Rebuild(List<SheepAgent> sheep) => all = sheep;

    public void Find(SheepAgent self, List<SheepAgent> results)
    {
        results.Clear();
        PerceptionSettings p = settings.perception;
        float r = p.neighbourRadius;
        float near = settings.weights.separationRadius;
        float cosHalf = Mathf.Cos(p.viewAngleDeg * 0.5f * Mathf.Deg2Rad);
        bool useAngle = p.viewAngleDeg < 360f;

        for (int i = 0; i < all.Count; i++)
            if (NeighbourFilter.InRange(self, all[i], r * r, near * near, cosHalf, useAngle))
                results.Add(all[i]);
    }
}