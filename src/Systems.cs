using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NuclearOption.PhysicalHUD;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeavyLift
{
    // Toughness, fuel, instruments and chin gun. Everything here is changed on copies made for this aircraft.
    static class Systems
    {
        static Transform Find(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n) ?? throw new Exception("part not found: " + n);

        // ---- Toughness: a thinner skin than the Tarantula, with the rotor towers and jets as the places to aim for.
        public static void Damage(Transform root)
        {
            void Set(UnitPart p, float armor, float blastArmor, float pierce, float blast, float comesOff)
            {
                var o = R.Get<ArmorProperties>(p, "armorProperties");
                R.Set(p, "armorProperties", new ArmorProperties { pierceArmor = armor, blastArmor = blastArmor, fireArmor = o.fireArmor, pierceTolerance = pierce, blastTolerance = blast, fireTolerance = o.fireTolerance, overpressureLimit = o.overpressureLimit });
                R.Set(p, "structuralThreshold", comesOff);
            }
            int n = 0;
            foreach (var p in root.GetComponentsInChildren<AeroPart>(true))
            {
                var s = p.name; n++;
                if (p.transform == root) Set(p, 8, 60, 5, 4, R.Get<float>(p, "structuralThreshold"));
                else if (s.StartsWith("gearbox_")) Set(p, 12, 55, 9, 6, -75);          // holds a rotor and two engines
                else if (s.StartsWith("rotor_")) Set(p, 20, 55, 6, 4, -150);
                else if (s.StartsWith("jet_")) Set(p, 9, 40, 9, 6, -120);
                else if (s.StartsWith("engine_")) Set(p, 14, 55, 9, 7, -100);
                else if (s.StartsWith("wall_")) Set(p, 8, 60, 7, 2.5f, -100);
                else if (s.StartsWith("floor") || s.StartsWith("roof")) Set(p, 8, 60, 6, 3, -100);
                else if (s.StartsWith("sponson_") || s.StartsWith("cheek_")) Set(p, 8, 60, 5, 2.5f, -80);
                else if (s.StartsWith("wing1_F")) Set(p, 5, 50, 4.5f, 3.5f, -50);
                else if (s.StartsWith("wing1_R")) Set(p, 8, 50, 6, 4, -80);
                else if (s == "tail" || s.StartsWith("ramp")) Set(p, 8, 60, 5, 2.5f, -60);
                else n--;                                                               // cockpit, nose and fins as they were
            }
            // Say which one failed, so the picture and voice line point at the right place.
            foreach (var r in root.GetComponentsInChildren<RotorShaft>(true)) R.Set(r, "failureMessage", r.name == "rotor_F" ? "FRONT ROTOR DAMAGE" : "REAR ROTOR DAMAGE");
            foreach (var j in root.GetComponentsInChildren<Turbofan>(true)) R.Set(j, "failureMessage", j.GetComponentInParent<AeroPart>(true).name == "jet_L" ? "LEFT JET FAIL" : "RIGHT JET FAIL");
            root.gameObject.AddComponent<DamageLook>(); root.gameObject.AddComponent<Gearboxes>();
            Plugin.Log.LogInfo($"Toughness set on {n} parts.");
        }

        // ---- Fuel: consumption follows the engines' real size, and the tanks sit where the body has room.
        public static void Fuel(Transform root, float jetThrust)
        {
            foreach (var e in root.GetComponentsInChildren<TurbineEngine>(true)) R.Set(e, "maxFuelConsumption", R.Get<float>(e, "maxFuelConsumption") * 1.25f * 2.2f);   // four big engines turning the largest rotors in the game
            // The big jets on the C-75 burn 3.4 kg/s for 940 kN; small ones are a little thirstier for their size.
            foreach (var t in root.GetComponentsInChildren<Turbofan>(true)) { float full = jetThrust / 1000f * 3.4f / 940f * 1.15f * 3.5f; R.Set(t, "fuelConsumptionMax", full); R.Set(t, "fuelConsumptionMin", full * 0.12f); }
            var kg = new Dictionary<string, float> { ["sponson_L"] = 3550, ["sponson_R"] = 3550, ["cheek_L"] = 1200, ["cheek_R"] = 1200, ["wing1_FL"] = 500, ["wing1_FR"] = 500 };
            var tanks = root.GetComponentsInChildren<FuelTank>(true); float sum = 0, mz = 0; var seen = new HashSet<string>();
            foreach (var t in tanks)
            {
                if (kg.TryGetValue(t.name, out float c)) { R.Set(t, "fuelCapacity", c); seen.Add(t.name); }
                else if (t.name.StartsWith("wing1_R") || t.name == "wall_L" || t.name == "wall_R" || t.name == "floor _F")      // no fuel in the cabin or the engine arms
                    { foreach (var o in tanks) if (o != t) { var l = R.Get<FuelTank[]>(o, "connectedTanks"); if (l != null) R.Set(o, "connectedTanks", l.Where(x => x != t).ToArray()); } UnityEngine.Object.DestroyImmediate(t); continue; }
                c = t.FuelCapacity; var p = t.GetComponent<AeroPart>(); sum += c; Plugin.Log.LogInfo($"   tank {t.name} {c:0} kg at z={root.InverseTransformPoint(p != null && p.CenterOfMass != null ? p.CenterOfMass.position : t.transform.position).z:0.00}"); mz += c * root.InverseTransformPoint(p != null && p.CenterOfMass != null ? p.CenterOfMass.position : t.transform.position).z;
            }
            if (seen.Count != kg.Count) throw new Exception("fuel tanks not found: " + string.Join(", ", kg.Keys.Except(seen)));
            Plugin.Log.LogInfo($"Fuel {sum:0} kg in {root.GetComponentsInChildren<FuelTank>(true).Length} tanks, weight centred at z={mz / sum:0.00}");
        }

        // ---- Pictures made from the hull itself.
        static Dictionary<string, Sprite> pics;
        static void Load()
        {
            pics = new Dictionary<string, Sprite>();
            using (var b = new BinaryReader(new MemoryStream(Hull.Asset("status.bin"))))
                for (int k = b.ReadInt32(); k > 0; k--)
                {
                    var n = Encoding.ASCII.GetString(b.ReadBytes(b.ReadInt32())); var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "goliath_" + n, wrapMode = TextureWrapMode.Clamp };
                    if (!t.LoadImage(b.ReadBytes(b.ReadInt32()))) throw new Exception("picture did not load: " + n);
                    pics[n] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f); pics[n].name = t.name;
                }
        }
        static RectTransform Place(Component c, float x, float y, float w, float h)
        {
            var r = (RectTransform)c.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = new Vector2(w, h); r.anchoredPosition = new Vector2(x, y); r.localScale = Vector3.one; r.localRotation = Quaternion.identity; return r;
        }
        static GameObject Copy(GameObject g, Transform holder, string name) { var o = UnityEngine.Object.Instantiate(g, holder, false); o.name = name; return o; }

        public static void Instruments(AircraftParameters ap, AircraftParameters heli, Transform root, Transform holder)
        {
            Load();
            ap.StatusDisplay = Picture(ap.StatusDisplay, holder, root);
            // The Ibis is also rotors plus forward thrust, so its flight display fits: rotor speed, descent warning and a jet lever.
            ap.HUDExtras = Hud(heli.HUDExtras, holder); ap.physicalHUDExtras = Hud(heli.physicalHUDExtras, holder);
            var ck = root.GetComponentInChildren<Cockpit>(true); R.Set(ck, "tacScreenUIPrefab", Screen(R.Get<GameObject>(ck, "tacScreenUIPrefab"), holder));
            Plugin.Log.LogInfo("Instruments fitted.");
        }

        static GameObject Hud(GameObject src, Transform holder)
        {
            var g = Copy(src, holder, src.name.Replace("UtilityHelo1", "HeavyLift")); int k = 0;
            foreach (var c in g.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (c is SpeedGauge || c is PhysicalSpeedGauge) { R.Set(c, "overspeedThreshold", 180f); k++; }
                if (c is RPMGauge || c is VRSWarning || c is PhysicalRPMGauge) { R.Set(c, "sourceNames", new[] { "rotor_F", "rotor_R" }); k++; }
                if (c is RPMGauge) { R.Set(c, "maxRPM", 134f); R.Set(c, "warningThreshold", 120f); }
                if (c is PhysicalRPMGauge) { R.Set(c, "maxRpm", 134f); R.Set(c, "rpmWarningThreshold", 120f); }
            }
            if (k < 2) throw new Exception("flight display parts not found in " + src.name); return g;
        }

        const float Span = 36.4f, Mid = 0.7f;   // what the drawing covers, in metres
        static GameObject Picture(GameObject src, Transform holder, Transform root)
        {
            var g = Copy(src, holder, "StatusDisplay_HeavyLift"); var sd = g.GetComponent<StatusDisplay>(); var list = R.Get<List<PartStatusDisplay>>(sd, "statusDisplays");
            foreach (var o in list.Select(d => d.partImage).Where(i => i != null).Select(i => i.gameObject).ToList()) if (o != null) UnityEngine.Object.DestroyImmediate(o);
            list.Clear();
            var bg = R.Get<Image>(sd, "aircraftBackground"); bg.sprite = pics["#outline"]; float size = 200f, k = size / Span;
            var fails = R.Get<List<GameObject>>(sd, "failureIndicators"); fails.RemoveAll(f => f == null); var names = new HashSet<string>(root.GetComponentsInChildren<UnitPart>(true).Select(p => p.name));
            foreach (var kv in pics)
            {
                if (kv.Key[0] == '#') continue; if (!names.Contains(kv.Key)) throw new Exception("damage picture has no part " + kv.Key);
                var im = new GameObject(kv.Key, typeof(RectTransform), typeof(Image)).GetComponent<Image>(); im.transform.SetParent(g.transform, false); im.gameObject.layer = g.layer;
                im.sprite = kv.Value; im.color = new Color(1, 1, 0, 0); im.raycastTarget = false; Place(im, 0, 0, size, size); list.Add(new PartStatusDisplay { partImage = im, redStatusThreshold = 30f });
            }
            var model = fails[0]; int model0 = model.GetComponentInChildren<Text>(true).fontSize;
            void Fail(string msg, string text, float x, float z, float w, float h, float tx, float ty)
            {
                var f = fails.FirstOrDefault(q => q.name == msg); if (f == null) { f = UnityEngine.Object.Instantiate(model, g.transform, false); f.name = msg; fails.Add(f); }
                float px = x * k, py = (z - Mid) * k; Place(f.GetComponent<Image>(), px, py, w * k, h * k); f.transform.SetAsLastSibling();
                var t = f.GetComponentInChildren<Text>(true); t.text = text; Place(t, tx - px, ty - py, 160, 30); t.alignment = TextAnchor.MiddleCenter; t.resizeTextForBestFit = false; t.fontSize = Mathf.Max(8, Mathf.RoundToInt(model0 * 0.55f));
            }
            Fail("FRONT LEFT ENGINE FAIL", "FL ENG FAIL", -0.45f, 8.9f, 0.9f, 2.4f, -68, 62); Fail("FRONT RIGHT ENGINE FAIL", "FR ENG FAIL", 0.45f, 8.9f, 0.9f, 2.4f, 68, 62);
            Fail("REAR LEFT ENGINE FAIL", "RL ENG FAIL", -0.5f, -12.0f, 0.9f, 2.4f, -68, -82); Fail("REAR RIGHT ENGINE FAIL", "RR ENG FAIL", 0.5f, -12.0f, 0.9f, 2.4f, 68, -82);
            Fail("LEFT JET FAIL", "L JET FAIL", -3.22f, -10.3f, 1.4f, 3.4f, -68, -58); Fail("RIGHT JET FAIL", "R JET FAIL", 3.22f, -10.3f, 1.4f, 3.4f, 68, -58);
            Fail("NOSE LEFT GEAR LOST", "NL GEAR", -2.0f, 7.0f, 1.0f, 1.8f, -68, 40); Fail("NOSE RIGHT GEAR LOST", "NR GEAR", 2.0f, 7.0f, 1.0f, 1.8f, 68, 40);
            Fail("MAIN LEFT GEAR LOST", "ML GEAR", -3.0f, -7.2f, 1.2f, 2.6f, -68, -34); Fail("MAIN RIGHT GEAR LOST", "MR GEAR", 3.0f, -7.2f, 1.2f, 2.6f, 68, -34);
            Fail("FRONT ROTOR DAMAGE", "F ROTOR DMG", 0, 10.3f, 1.2f, 1.2f, 0, 106); Fail("REAR ROTOR DAMAGE", "R ROTOR DMG", 0, -10.7f, 1.2f, 1.2f, 0, -106);
            return g;
        }

        static GameObject Screen(GameObject src, Transform holder)
        {
            var g = Copy(src, holder, "tacScreen_HeavyLift"); var t = g.transform; var mgr = g.GetComponentInChildren<MFDAppManager>(true); var apps = R.Get<HUDApp[]>(mgr, "apps").ToList();
            // Off with the Tarantula's pages: four engine boxes, wing dial, load panel and fuel column. Radar, cameras, horizon and weapon status stay.
            foreach (var x in t.GetComponentsInChildren<EngineTelemetry>(true).Select(c => c.gameObject).ToList()) if (x != null) UnityEngine.Object.DestroyImmediate(x);
            foreach (var n in new[] { "WeaponPanel", "StatusGauges", "RightScreenBorder" }) UnityEngine.Object.DestroyImmediate(Find(t, n).gameObject);
            foreach (var x in t.GetComponentsInChildren<Transform>(true).Where(q => q.name.EndsWith("ScreenBorder")).Select(q => q.gameObject).ToList()) UnityEngine.Object.DestroyImmediate(x);
            var wa = Find(t, "wingAngleGauge"); foreach (var c in wa.GetComponents<HUDApp>()) UnityEngine.Object.DestroyImmediate(c); foreach (var c in wa.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(c.gameObject); foreach (var c in wa.GetComponents<Graphic>()) c.enabled = false;
            var tp = Find(t, "TelemetryPanel"); foreach (var c in tp.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(c.gameObject); foreach (var c in tp.GetComponents<LayoutGroup>()) UnityEngine.Object.DestroyImmediate(c); foreach (var c in tp.GetComponents<Graphic>()) c.enabled = false;
            apps.RemoveAll(a => a == null); apps.Add(g.AddComponent<Computer>()); R.Set(mgr, "apps", apps.ToArray());

            // Its own start-up: drawing, name and checks.
            var bh = t.GetComponentInChildren<BootHandler>(true); var bp = R.Get<RawImage>(bh, "bootVideoImage"); var pic = bp.gameObject.AddComponent<BootPicture>(); pic.image = bp; pic.sheet = pics["#boot"].texture; bp.texture = pic.sheet;
            var seq = UnityEngine.Object.Instantiate(R.Get<BootSequence>(bh, "bootSequence")); seq.name = "Goliath"; seq.bootTitleText = "GOLIATH_OS 2.1 / LOADING <b>{platform_name}</b>.lift"; int added = 0;
            foreach (var e in seq.sequence)
            {
                var lines = new List<string>(); foreach (var l in e.text.Split('\n')) { int at = l.IndexOf("ENGINE"); if (at < 0 || l.Trim().StartsWith(">")) { lines.Add(l); continue; } foreach (var n in new[] { "ROTORS F/R", "ENGINES 1-4", "CRUISE JETS", "LANDING GEAR", "RAMP + WINCH" }) lines.Add(l.Substring(0, at) + n + l.Substring(at + 6).Remove(0, Mathf.Min(n.Length - 6, l.Substring(at + 6).TakeWhile(c => c == ' ').Count() - 1))); added++; }
                e.text = string.Join("\n", lines);
            }
            R.Set(bh, "bootSequence", seq); if (added == 0) Plugin.Log.LogWarning("Start-up checks list not found, so the standard one is shown.");
            return g;
        }
        public static Sprite Icon => pics["#icon"];
    }

    // Soot, holes and darker paint on whichever panels have been hit. Clears again after repairs.
    public class DamageLook : MonoBehaviour
    {
        struct Panel { public UnitPart part; public Renderer r; public TornSkin torn; public int shown; }
        readonly List<Panel> panels = new List<Panel>(); Color paint = new Color(0.62f, 0.66f, 0.66f); MaterialPropertyBlock block; float next; Texture2D own;
        void Start() => Collect();
        void Collect()
        {
            if (panels.Count > 0) return;
            foreach (var p in GetComponent<Aircraft>().partLookup) if (p != null)
                foreach (var r in p.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Goliath_skin") && r.GetComponentInParent<UnitPart>(true) == p) panels.Add(new Panel { part = p, r = r, torn = r.GetComponent<TornSkin>(), shown = 0 });
        }
        public int SetPaint(Color c, Texture2D picture = null) { paint = c; own = picture; Collect(); for (int i = 0; i < panels.Count; i++) Show(i, true); return panels.Count; }
        Aircraft wearer; int worn = -1;
        // Looks at the aircraft's own livery number, so it is right for other players, spare parts and the picker too.
        void Wear()
        {
            if (wearer == null) wearer = GetComponent<Aircraft>(); if (wearer == null) return; var k = wearer.NetworkLiveryKey; int n = k.Type == LiveryKey.KeyType.Builtin ? k.Index : 1000; if (n == worn) return; worn = n;
            var s = Liveries.For(wearer); int on = s != null ? SetPaint(s.main, s.Paint) : SetPaint(Liveries.Standard(n)); if (s != null) Liveries.Small(wearer, s.main); Plugin.Log.LogInfo($"Livery {n} {(s == null ? "standard" : s.name)} on {on} panels");
        }
        void Update() { if (Time.unscaledTime < next) return; next = Time.unscaledTime + 0.4f; Wear(); for (int i = 0; i < panels.Count; i++) Show(i, false); }
        void Show(int i, bool force)
        {
            var q = panels[i]; if (q.part == null || q.r == null) return; if (q.torn != null) q.torn.Show(q.part.hitPoints <= 55f); int stage = q.part.hitPoints > 85f ? 0 : q.part.hitPoints > 55f ? 1 : q.part.hitPoints > 10f ? 2 : 3; if (stage == q.shown && !force) return;
            if (block == null) block = new MaterialPropertyBlock(); q.r.GetPropertyBlock(block); float k = stage == 0 ? 1f : stage == 1 ? 0.9f : stage == 2 ? 0.72f : 0.5f;
            bool pic = own != null && stage == 0; block.SetColor("_BaseColor", pic ? new Color(0.72f, 0.72f, 0.72f) : new Color(paint.r * k, paint.g * k, paint.b * k, 1f)); block.SetTexture("_BaseMap", pic ? own : stage == 0 ? Hull.Paint : Hull.PaintHit); q.r.SetPropertyBlock(block); q.shown = stage; panels[i] = q;
        }
    }
}
