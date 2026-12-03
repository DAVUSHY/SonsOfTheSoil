using System.Collections.Generic;
using UnityEngine;

public class PenChain : StageSource
{
    [SerializeField] List<Pen> pens = new List<Pen>(); // the pens in order of the run 

    public override bool TryGetNext(int index, LevelStage previous, out LevelStage next)
    {
        next = default; 
        if (index >= pens.Count) return false; 
         
        next.pen = pens[index];
        // each pen owns the field beyond it (where the sheep are released)
        // stage 0 is the played in the starting field
        next.field = previous.pen != null ? previous.pen.fieldBounds : previous.field;
        return true;
    }
}