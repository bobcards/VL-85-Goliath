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
}
