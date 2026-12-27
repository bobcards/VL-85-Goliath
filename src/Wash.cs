using HarmonyLib;
using UnityEngine;

namespace HeavyLift
{
    // Rotor wash to suit two 30 m rotors holding up to 80 t: dust and spray start higher, reach much further out and come up thicker. For show only, as in the rest of the game.
    static class Wash
    {
        const float Reach = 1.6f;
        public static void Fit(Downwash dw)
        {
            try
            {
                R.Set(dw, "downwashRange", R.Get<float>(dw, "downwashRange") * Reach);
                var done = new System.Collections.Generic.HashSet<ParticleSystem>(); var water = R.Get<Transform>(dw, "waterSprayTransform");      // the spray hangs under the dust, so each one is only changed once
                foreach (var field in new[] { "dustTransform", "waterSprayTransform" })
                {
                    var t = R.Get<Transform>(dw, field); if (t == null) continue;
                    foreach (var p in t.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        if (!done.Add(p)) continue; bool wet = water != null && p.transform.IsChildOf(water);
                        float Wide = wet ? 2.4f : 1.9f, Puff = wet ? 2.2f : 1.8f, Fast = wet ? 2.1f : 1.7f, Thick = wet ? 1.8f : 3.5f;
                        var m = p.main; var e = p.emission; var s = p.shape; string was = $"size {m.startSizeMultiplier:0.0}, speed {m.startSpeedMultiplier:0.0}, rate {e.rateOverTimeMultiplier:0}, radius {s.radius:0.0} {s.shapeType}, most {m.maxParticles}, life {m.startLifetimeMultiplier:0.0}, tint {m.startColor.color}";
                        if (!wet) { var c = m.startColor.color; c.a = Mathf.Min(1f, c.a * 2.5f); m.startColor = c; m.startLifetimeMultiplier *= 1.5f; }
                        if (m.startSize3D) { m.startSizeXMultiplier *= Puff; m.startSizeYMultiplier *= Puff; m.startSizeZMultiplier *= Puff; } else m.startSizeMultiplier *= Puff;
                        m.startSpeedMultiplier *= Fast; e.rateOverTimeMultiplier *= Thick; m.maxParticles = Mathf.CeilToInt(m.maxParticles * Thick); if (s.enabled) s.radius *= Wide;
                        Plugin.Log.LogInfo($"Rotor wash {field}/{p.name}: {was} -> size {m.startSizeMultiplier:0.0}, speed {m.startSpeedMultiplier:0.0}, rate {e.rateOverTimeMultiplier:0}, radius {s.radius:0.0}, tint {m.startColor.color}");
                    }
                }
                var f = R.Get<ParticleSystemForceField>(dw, "forceField"); if (f != null) { f.endRange *= Reach; f.length *= Reach; }
            }
            catch (System.Exception x) { Plugin.Log.LogWarning("Rotor wash left as it was: " + x.Message); }
        }
    }
}
