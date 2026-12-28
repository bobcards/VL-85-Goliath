using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace HeavyLift
{
    // Longer legs with long, soft travel, a firm cushion near the end, and dampers sized for 80 tonnes.
    // The leg pulls itself short again while folding, so the wheels still fit their bays.
    public class GoliathGear : MonoBehaviour
    {
        public const float Longer = 0.55f, Heavy = 80000f;
        public LandingGear gear; public Transform bump, axle, cast; public AeroPart part; public float travel, radius, stop, room, damp, longer; public float[] links;
        [NonSerialized] public float now, peak, force; float last;
        static readonly System.Reflection.FieldInfo Comp = AccessTools.Field(typeof(LandingGear), "compressionDistance"), Fold = AccessTools.Field(typeof(LandingGear), "foldAmount");

        public static void Fit(Transform root)
        {
            foreach (var g in root.GetComponentsInChildren<LandingGear>(true))
            {
                T F<T>(string n) => R.Get<T>(g, n);
                var b = F<GameObject>("bumpStop").transform; var u = F<GameObject>("unsprung").transform; var p = F<AeroPart>("attachedPart"); var c = F<Transform>("castPoint"); if (c == null) c = b;
                float t0 = F<float>("suspensionTravel"), k0 = F<float>("springRate"), d0 = F<float>("dampingRate"), m0 = F<float>("maxCompression"), r = F<float>("wheelRadius");
                bool main = root.InverseTransformPoint(b.position).z < 0; float share = main ? 0.31f : 0.19f, weight = share * Heavy;
                float t = t0 + Longer, k = weight * 9.81f / 0.30f, d = 0.7f * Mathf.Sqrt(k * weight);
                R.Set(g, "suspensionTravel", t); R.Set(g, "springRate", k); R.Set(g, "dampingRate", d); R.Set(g, "maxCompression", t * 0.99f);
                var x = g.gameObject.AddComponent<GoliathGear>(); x.gear = g; x.bump = b; x.axle = u; x.cast = c; x.part = p; x.travel = t; x.radius = r; x.stop = k * 3f; x.room = Mathf.Max(0.4f, t - (root.InverseTransformPoint(c.position).y + 4.70f)); x.damp = d; x.longer = Longer;
                // folding links are made longer in step, or they could no longer reach the wheels
                var js = R.Get<Array>(g, "joints"); var len = new List<float>();
                foreach (var j in js)
                {
                    var h1 = R.Get<Transform>(j, "hinge1"); var h2 = R.Get<Transform>(j, "hinge2"); var e = R.Get<Transform>(j, "elbow"); float a = Vector3.Distance(h1.position, e.position), q = Vector3.Distance(h2.position, e.position), f = (a + q + Longer) / (a + q);
                    len.Add(a * f); len.Add(q * f); foreach (var h in new[] { h1, h2 }) h.localScale = Vector3.Scale(h.localScale, new Vector3(1, 1, f));
                }
                x.links = len.ToArray();
                Hull.Piston(root, u, b, main ? 0.10f : 0.075f, Longer + 0.40f);
                Plugin.Log.LogInfo($"Gear {p.name}: travel {t0:0.00}->{t:0.00} m, spring {k0:0}->{k:0}, damper {d0:0}->{d:0}, snapped at {m0:0.00}->{t * 0.99f:0.00}, wheel {r:0.00}, belly touches at {x.room:0.00}, links {js.Length}");
            }
        }
        bool broken; public static bool Broken(LandingGear g) { var x = g.GetComponent<GoliathGear>(); return x != null && x.broken; }
        // The game keeps quiet when a leg is torn off, so tell the pilot and mark it on the damage picture.
        void Lost(LandingGear g)
        {
            if (broken) return; broken = true; var a = part != null ? part.parentUnit as Aircraft : null; if (a == null || !GameManager.IsLocalAircraft(a)) return;
            var c = a.transform.InverseTransformPoint(bump.position); string msg = $"{(c.z < 0 ? "MAIN" : "NOSE")} {(c.x < 0 ? "LEFT" : "RIGHT")} GEAR LOST"; var d = FindObjectsByType<StatusDisplay>(FindObjectsSortMode.None).FirstOrDefault();
            if (d != null) { if (R.Get<Dictionary<string, GameObject>>(d, "failureIndicatorsLookup").TryGetValue(msg, out var light)) light.SetActive(true); R.Set(d, "displayTimer", 10f); d.enabled = true; }
            SceneSingleton<AircraftActionsReport>.i.ReportText(msg.AddColor(NuclearOption.UIStyleSystem.ThemeManager.Active.ColorTheme.Alert), 5f);
        }
        void Start()
        {
            gear.onGearBreak += Lost;
            var js = R.Get<Array>(gear, "joints"); int i = 0;
            foreach (var j in js) { R.Set(j, "a", links[i++]); R.Set(j, "b", links[i++]); }
        }
        void FixedUpdate()
        {
            if (gear == null || !gear.enabled || part == null || part.rb == null) return;
            now = (float)Comp.GetValue(gear); peak = Mathf.Max(peak, now);
            // Coming down faster than 12 m/s is more than the legs are built for: they fold, and the belly takes what is left. The game's own limit does the breaking.
            if (now > 0f && !broken && -part.rb.linearVelocity.y > 12f) { R.Set(gear, "maxCompression", 0f); return; }
            // Cushion: the last 45% of the stroke before the belly touches gets stiffer and stiffer instead of hitting a hard end.
            float into = now - 0.55f * room, speed = (now - last) / Time.fixedDeltaTime; last = now; force = 0;
            if (into <= 0) return;
            force = Mathf.Max(0f, stop * into * into / (0.45f * room) + (speed > 0 ? 0.5f * damp * speed * into / (0.45f * room) : 0f));
            part.rb.AddForceAtPosition(bump.up * force, cast.position);
        }
        // The front legs fold up beside the cargo bay, where the crew could see a wheel through the lining. Once folded, with the doors shut, they are not drawn.
        List<Renderer> leg; bool stowed;
        void Stow(bool on)
        {
            if (on == stowed) return; stowed = on;
            if (leg == null)
            {
                leg = new List<Renderer>(); var a = part != null ? part.parentUnit as Aircraft : null; if (a == null || a.transform.InverseTransformPoint(bump.position).z < 0) return;
                var doors = new List<Transform>(); foreach (var d in R.Get<System.Collections.IList>(gear, "gearDoors")) { var t = R.Get<Transform>(d, "transform"); if (t != null) doors.Add(t); }
                foreach (var r in gear.GetComponentsInChildren<MeshRenderer>(true)) if (!doors.Any(d => r.transform.IsChildOf(d))) leg.Add(r);
                Plugin.Log.LogInfo($"Front leg {part.name}: {leg.Count} pieces hidden while folded, {doors.Count} doors kept");
            }
            foreach (var r in leg) if (r != null) r.forceRenderingOff = on;
        }
        void LateUpdate()
        {
            if (gear == null || axle == null) return; float f = (float)Fold.GetValue(gear); Stow(f >= 1f && !gear.enabled && !broken); if (f <= 0f) return;
            axle.position = bump.position - bump.up * (travel - radius - longer * Mathf.Clamp01(f * 2f));
        }
    }
}
