using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace HeavyLift
{
    // The hull joints are strong because two big rotors bend the body in every hard turn. A crash must still break it up, so a hard hit cracks the joints:
    // most where it struck, less further away. Below 7 m/s square on nothing happens; from about 22 m/s hardly anything holds. Flying loads never touch this.
    static class Crash
    {
        public static float Hardest; public static System.Action<string> Heard;      // for the crash test
        const float Soft = 7f, Hard = 22f, Left = 0.03f;
        static readonly AccessTools.FieldRef<AeroPart, PartJoint[]> JointsOf = AccessTools.FieldRefAccess<AeroPart, PartJoint[]>("joints");
        sealed class Sound { public readonly Dictionary<PartJoint, Vector2> whole = new Dictionary<PartJoint, Vector2>(); }      // what each joint could take before the crash
        static readonly ConditionalWeakTable<Aircraft, Sound> crafts = new ConditionalWeakTable<Aircraft, Sound>();

        public static void Fit(Harmony h)
        {
            try { h.Patch(AccessTools.Method(typeof(AeroPart), "OnCollisionEnter"), postfix: new HarmonyMethod(typeof(Crash), nameof(Struck))); }
            catch (System.Exception x) { Plugin.Log.LogWarning("Crash break-up left as it was: " + x.Message); }
        }

        public static void Struck(AeroPart __instance, Collision collision)
        {
            if (!(__instance.parentUnit is Aircraft a) || !a.LocalSim || !TandemController.IsOurs(a) || collision.contactCount == 0) return;
            if (collision.body != null) { var other = collision.collider.GetComponentInParent<Unit>(); if (other == null || other == a || other is GroundVehicle || other is Container) return; }      // its own pieces and its cargo don't count
            var at = collision.GetContact(0); float v = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, at.normal)); if (v > Hardest) Hardest = v; if (v <= Soft) return; Heard?.Invoke($"HULL HIT {__instance.name} on {collision.collider.name} at {v:0.0} m/s, aircraft {a.persistentID}, height {a.radarAlt:0.0}");
            float near = Mathf.Lerp(1f, Left, Mathf.InverseLerp(Soft, Hard, v)); var s = crafts.GetOrCreateValue(a);
            foreach (var u in a.partLookup)
            {
                if (!(u is AeroPart p) || p == null) continue; var js = JointsOf(p); if (js == null) continue;
                float keep = Mathf.Lerp(near, 1f, Mathf.Clamp01(Vector3.Distance(p.transform.position, at.point) / 30f) * 0.5f);
                foreach (var j in js)
                {
                    if (j == null || j.joint == null) continue;
                    if (!s.whole.TryGetValue(j, out var was)) s.whole[j] = was = new Vector2(j.breakForce, j.breakTorque);
                    if (was.x * keep >= j.breakForce) continue;
                    j.breakForce = was.x * keep; j.breakTorque = was.y * keep;
                    j.joint.breakForce = Mathf.Min(j.joint.breakForce, j.breakForce * 10f); j.joint.breakTorque = Mathf.Min(j.joint.breakTorque, j.breakTorque * 10f);
                }
            }
        }
    }
}
