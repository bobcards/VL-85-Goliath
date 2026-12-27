using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace HeavyLift
{
    // The game keeps a ramp open above 5 m until the lift lever goes past 90%. The Goliath hovers at about 37%, so its ramp never closed.
    // Ours closes a few seconds after the last load has gone, and pulls harder when the long ramp is slow to reach its lock.
    static class Ramp
    {
        class State { public float idle, closing, retry, spring; public int tries; }
        static readonly ConditionalWeakTable<CargoRamp, State> states = new ConditionalWeakTable<CargoRamp, State>();
        static readonly AccessTools.FieldRef<CargoRamp, Aircraft> Craft = AccessTools.FieldRefAccess<CargoRamp, Aircraft>("aircraft");
        static readonly AccessTools.FieldRef<BayDoor, float> Timer = AccessTools.FieldRefAccess<BayDoor, float>("openTimer");
        static readonly AccessTools.FieldRef<CargoRamp, float> Spring = AccessTools.FieldRefAccess<CargoRamp, float>("hingeSpring");
        static readonly FieldInfo Mode = AccessTools.Field(typeof(CargoRamp), "rampState");
        const float Wait = 3f;

        public static void Tick(CargoRamp __instance)
        {
            var a = Craft(__instance); if (a == null || !TandemController.IsOurs(a)) return;
            var s = states.GetOrCreateValue(__instance); if (s.spring <= 0f) s.spring = Spring(__instance);
            string mode = Mode.GetValue(__instance).ToString(); float dt = Time.fixedDeltaTime;
            if (mode == "open")
            {
                s.closing = 0f; Spring(__instance) = s.spring;
                s.idle = Timer(__instance) <= 0f ? s.idle + dt : 0f;      // every new drop sets the timer again
                if (s.idle > Wait) { s.idle = 0f; Mode.SetValue(__instance, Enum.Parse(Mode.FieldType, "closing")); }
            }
            else if (mode == "closing")
            {
                s.closing += dt; Spring(__instance) = s.spring * Mathf.Lerp(1f, 2.5f, Mathf.InverseLerp(4f, 10f, s.closing));
                // Something is in the way: let it down again to clear it, then have another go.
                if (s.closing > 16f && s.tries < 3) { s.tries++; s.closing = 0f; Spring(__instance) = s.spring; __instance.OpenDoor(1f); }
            }
            else { s.closing = s.idle = 0f; Spring(__instance) = s.spring; }
        }
        // A new drop starts the count of tries again; our own retry (one second) does not.
        public static void Opened(CargoRamp __instance, float duration) { if (duration > 1f && states.TryGetValue(__instance, out var s)) s.tries = 0; }
    }

    // A load dropped in flight must not hit the aircraft it came from. The game only sees to that after the load has appeared, and on other
    // players' screens leaves the turret out, which was enough to knock the tail off. Ours is told the moment the load appears.
    static class Drop
    {
        public static void Appeared(Unit __instance)
        {
            if (!(__instance is GroundVehicle) && !(__instance is Container)) return;
            foreach (var u in UnitRegistry.allUnits)
                if (u is Aircraft a && !a.disabled && TandemController.IsOurs(a) && (a.transform.position - __instance.transform.position).sqrMagnitude < 35f * 35f)
                {
                    if (a.radarAlt > 5f) __instance.StartCoroutine(Apart(a, __instance));
                    else if (OnGround && Inside(a, __instance)) __instance.StartCoroutine(DownRamp(a, __instance));
                }
        }
        // On the ground a tall or long vehicle tips as it goes over the edge of the ramp, and its roof used to jam under the tail.
        // It still rolls over the floor and the ramp, but the rest of the hull lets it through until it is clear.
        internal static bool OnGround = true;
        internal static bool Inside(Aircraft a, Unit load)
        {
            var bay = Bay(a); if (bay == null) return false; var at = bay.InverseTransformPoint(load.transform.position);
            return Mathf.Abs(at.x) < 2.5f && Mathf.Abs(at.y) < 5f && at.z < 9f && at.z > -14f;
        }
        internal static Transform Bay(Aircraft a) { foreach (var hs in a.weaponManager.hardpointSets) if (hs.name == "Cargo Bay") return hs.hardpoints[0].transform; return null; }
        internal static System.Collections.Generic.HashSet<Collider> Floor(Aircraft a, Collider[] ours)
        {
            var floor = new System.Collections.Generic.HashSet<Collider>(); var bay = Bay(a);
            foreach (var c in ours) if (c != null && c.GetComponentInParent<UnitPart>() is UnitPart p && p.name == "ramp") floor.Add(c);
            // a ray that starts inside a solid does not strike it, so only what is truly underfoot is found
            for (float z = -8f; z <= 8f; z += 1f) for (float x = -1.2f; x <= 1.3f; x += 1.2f)
            {
                var ray = new Ray(bay.TransformPoint(new Vector3(x, 0.4f, z)), -bay.up); Collider best = null; float near = 1f;
                foreach (var c in ours) if (c != null && c.Raycast(ray, out var hit, near)) { near = hit.distance; best = c; }
                if (best != null) floor.Add(best);
            }
            return floor;
        }
        static System.Collections.IEnumerator DownRamp(Aircraft a, Unit load)
        {
            var ours = Solid(a); var floor = Floor(a, ours); var rest = Array.FindAll(ours, c => !floor.Contains(c)); var theirs = Solid(load);
            Set(rest, theirs, true);
            while (a != null && !a.disabled && load != null && (a.transform.position - load.transform.position).sqrMagnitude < 24f * 24f) yield return new WaitForSeconds(0.5f);
            Set(rest, theirs, false);
        }
        static System.Collections.IEnumerator Apart(Aircraft a, Unit load)
        {
            var ours = Solid(a); var theirs = Solid(load);
            Set(ours, theirs, true);
            float t0 = Time.time; while (a != null && !a.disabled && (Time.time - t0 < 3f || (a.transform.position - load.transform.position).sqrMagnitude < 45f * 45f)) yield return new WaitForSeconds(0.5f);
            Set(ours, theirs, false);
        }
        // A leg that tears off starts inside the hull. The long legs would push the side panels loose, so it falls clear instead.
        public static void LegOff(LandingGear __instance)
        {
            var part = R.Get<AeroPart>(__instance, "attachedPart"); var a = part != null ? part.parentUnit as Aircraft : null; var leg = R.Get<Transform>(__instance, "gearHinge");
            if (a != null && leg != null && TandemController.IsOurs(a)) Set(Solid(a), leg.GetComponentsInChildren<Collider>(), true);
        }
        // In flight the parts of an aircraft are no longer children of it, so they are asked one by one.
        internal static Collider[] Solid(Unit u)
        {
            var all = new System.Collections.Generic.HashSet<Collider>(u.GetComponentsInChildren<Collider>());
            foreach (var p in u.partLookup) if (p != null && !p.IsDetached()) all.UnionWith(p.GetComponentsInChildren<Collider>());
            all.RemoveWhere(c => !c.enabled); var x = new Collider[all.Count]; all.CopyTo(x); return x;
        }
        static void Set(Collider[] ours, Collider[] theirs, bool ignore)
        {
            foreach (var x in ours) if (x != null) foreach (var y in theirs) if (y != null) Physics.IgnoreCollision(x, y, ignore);
        }
    }
}
