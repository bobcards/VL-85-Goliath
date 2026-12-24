using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HeavyLift
{
    // Swaps a part's skin for the torn one while it is badly hit, so what is underneath shows. Goes back after repairs.
    public class TornSkin : MonoBehaviour
    {
        public Mesh whole, torn; MeshFilter f; bool open;
        public void Show(bool on) { if (on == open || torn == null) return; if (f == null) f = GetComponent<MeshFilter>(); if (f == null) return; f.sharedMesh = on ? torn : whole; open = on; }
    }

    // The empty cabin has nothing vital in it. The rotor gearboxes do: once one is holed it loses oil, and its rotor slowly loses power.
    public class Gearboxes : MonoBehaviour
    {
        const float Holed = 55f, Oil = 40f;      // hit points where the oil starts to go, and seconds until a wrecked box has lost all it is going to lose
        readonly UnitPart[] box = new UnitPart[2]; readonly RotorShaft[] rotor = new RotorShaft[2]; readonly float[] before = { -1f, -1f }; Aircraft ac; float next;
        public bool Leaking(int i) => box[i] != null && !box[i].IsDetached() && box[i].hitPoints < Holed;
        void Awake()      // before the game splits the aircraft into separate pieces
        {
            ac = GetComponent<Aircraft>(); foreach (var p in GetComponentsInChildren<UnitPart>(true)) { if (p.name == "gearbox_F") box[0] = p; else if (p.name == "gearbox_R") box[1] = p; }
            foreach (var r in GetComponentsInChildren<RotorShaft>(true)) rotor[r.name == "rotor_F" ? 0 : 1] = r;
        }
        void FixedUpdate()
        {
            if (Time.time < next) return; next = Time.time + 0.25f; if (ac == null || !ac.LocalSim || ac.disabled) return;
            for (int i = 0; i < 2; i++)
            {
                if (box[i] == null || rotor[i] == null) continue; float now = R.Get<float>(rotor[i], "condition");
                if (Leaking(i))
                {
                    if (before[i] < 0f) before[i] = now;
                    float left = Mathf.Lerp(0.3f, 0.9f, Mathf.InverseLerp(-40f, Holed, box[i].hitPoints)); if (now > left) R.Set(rotor[i], "condition", Mathf.MoveTowards(now, left, 0.25f / Oil));
                }
                else if (before[i] >= 0f && box[i].hitPoints > 85f) { R.Set(rotor[i], "condition", Mathf.Max(now, before[i])); before[i] = -1f; }      // repaired
            }
        }
    }
}
