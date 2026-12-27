using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HeavyLift
{
    // Rotor speed control. The game's own asks for full power or none within a 3% change of speed; with blades this heavy and engines that need
    // half a second to answer, it never settles and the whole aircraft whines up and down. This one asks for what the blades really use plus a small correction.
    static class Governor
    {
        const float Aim = 1.02f, Firm = 1.5f;
        static readonly AccessTools.FieldRef<RotorShaft, float> Speed = AccessTools.FieldRefAccess<RotorShaft, float>("angularSpeed"), Normal = AccessTools.FieldRefAccess<RotorShaft, float>("angularSpeedNominal"),
            Drag = AccessTools.FieldRefAccess<RotorShaft, float>("torqueFromRotors"), Inertia = AccessTools.FieldRefAccess<RotorShaft, float>("momentOfInertia"), Power = AccessTools.FieldRefAccess<RotorShaft, float>("nominalPower"), Friction = AccessTools.FieldRefAccess<RotorShaft, float>("shaftFriction");
        sealed class Use { public float watts = -1f; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<RotorShaft, Use> uses = new System.Runtime.CompilerServices.ConditionalWeakTable<RotorShaft, Use>();

        public static void Request(IPowerOutput output, ref float powerRequested)
        {
            if (powerRequested <= 0f || !(output is RotorShaft s) || s.aircraft == null || !TandemController.IsOurs(s.aircraft)) return;
            float w = Speed(s), n = Normal(s), now = w / n; var u = uses.GetOrCreateValue(s);
            float used = Mathf.Max(0f, (Friction(s) - Drag(s)) * w); u.watts = u.watts < 0f ? used : Mathf.Lerp(u.watts, used, Time.fixedDeltaTime / 0.4f);
            if (now < 0.9f) return;                                   // winding up, or badly overloaded: everything the engines have, as before
            float low = Aim - now, ask = u.watts + Firm * Inertia(s) * n * n * low + Mathf.Max(0f, low - 0.03f) * 30f * Power(s);
            powerRequested = Mathf.Clamp(ask, 0f, Power(s) * 1.1f);
        }
    }

    // The rotors turn slower in fast flight on purpose. The cockpit warning and the game's autopilot compare them with a fixed speed and took that for failing rotors, so their limits follow along.
    static class RotorWatch
    {
        public static void Fit(Harmony h)
        {
            void On(Type t, string method, string with)
            {
                try { h.Patch(AccessTools.GetDeclaredMethods(t).Single(m => m.Name == method), prefix: new HarmonyMethod(typeof(RotorWatch), with)); } catch (Exception x) { Plugin.Log.LogWarning($"Rotor speed limit in {t.Name}.{method} left as it was: {x.Message}"); }
            }
            On(typeof(RPMGauge), "Refresh", nameof(Gauge)); On(typeof(NuclearOption.PhysicalHUD.PhysicalRPMGauge), "Refresh", nameof(Glass));
            On(typeof(AutopilotHelo), "BoresightAim", nameof(Pilot)); On(typeof(AutopilotHelo), "AutoAim", nameof(Pilot));
        }
        static bool Slowed(Aircraft a, out float turning)
        {
            turning = 1f; if (a == null || !TandemController.IsOurs(a)) return false;
            var c = a.GetComponentInChildren<TandemController>(); if (c == null) return false; turning = c.Turning; return true;
        }
        public static void Gauge(Aircraft ___aircraft, ref float ___warningThreshold, ref float ___maxRPM) { if (Slowed(___aircraft, out float t)) { ___warningThreshold = 120f * t; ___maxRPM = Builder.RPM * t; } }
        public static void Glass(Aircraft ___aircraft, ref float ___rpmWarningThreshold, ref float ___maxRpm) { if (Slowed(___aircraft, out float t)) { ___rpmWarningThreshold = 120f * t; ___maxRpm = Builder.RPM * t; } }
        public static void Pilot(Aircraft ___aircraft, ref float ___nominalRPM) { if (Slowed(___aircraft, out float t)) ___nominalRPM = Builder.RPM * 1.06f * 0.92f * t; }
    }

    // A slow, heavy blade slap in place of the light helicopter's rotor sound, and a turbine note that stays put when the power changes.
    static class Sounds
    {
        static AudioClip outside, inside;
        static AudioClip Load(string file)
        {
            var d = Hull.Asset(file); var x = new float[d.Length / 2]; for (int i = 0; i < x.Length; i++) x[i] = BitConverter.ToInt16(d, i * 2) / 32768f;
            var c = AudioClip.Create("goliath_" + file, x.Length, 1, 44100, false); c.SetData(x, 0); c.hideFlags = HideFlags.DontUnloadUnusedAsset; return c;
        }
        public static void Fit(GameObject go)
        {
            try
            {
                if (outside == null) { outside = Load("rotor_out.pcm"); inside = Load("rotor_in.pcm"); }
                foreach (var s in go.GetComponentsInChildren<RotorShaft>(true))
                {
                    R.Set(s, "exteriorSound", outside); R.Set(s, "interiorSound", inside); R.Set(s, "pitch", 1.06f / 1.02f); R.Get<AudioSource>(s, "rotorSource").clip = outside;   // plays at its own speed when the rotor is at its working speed
                }
                foreach (var e in go.GetComponentsInChildren<TurbineEngine>(true)) { R.Set(e, "pitch", 0.12f); R.Set(e, "volume", R.Get<float>(e, "volume") * 0.7f); }
                Plugin.Log.LogInfo("Rotor and turbine sounds fitted.");
            }
            catch (Exception x) { Plugin.Log.LogWarning("Keeping the standard sounds: " + x.Message); }
        }
    }
}
