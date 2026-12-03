using NUnit.Framework;
using UnityEngine;
using System.Collections.Generic;

public interface INeighbourQuery
{
    void Rebuild(List<SheepAgent> sheep);
    void Find(SheepAgent self, List<SheepAgent> results);
}

public static class NeighbourFilter
{
    public static bool InRange(SheepAgent self, SheepAgent other, float r2, float nearR2, float cosHalfAngle, bool useAngle) 
    {
        if (ReferenceEquals(self, other)) return false;     

        Vector3 offset = other.transform.position - self.transform.position; 
        offset.y = 0f;
        float d2 = offset.sqrMagnitude;

        if (d2 > r2) return false;  
        if (d2 <= nearR2) return true; 

        if (useAngle && Vector3.Dot(self.transform.forward, offset) < cosHalfAngle * Mathf.Sqrt(d2))
            return false;

        return true;
    }
}
