using System;
using System.Collections.Generic;
using System.Linq;
using NuclearOption.UIStyleSystem;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HeavyLift
{
    // The Goliath's own cockpit program: one page for each physical screen, drawn when you climb in.
    public class Computer : HUDApp
    {
        // Where each screen's glass sits in the 1024 x 512 picture, from the top left.
        static readonly Rect Main = new Rect(513, 2, 387, 281), S1 = new Rect(5, 377, 250, 126), S2 = new Rect(260, 377, 250, 126), S3 = new Rect(515, 377, 250, 126), S4 = new Rect(771, 377, 249, 126), Low = new Rect(904, 219, 113, 153);
        Aircraft ac; TandemController tc; Canvas canvas; TextMeshProUGUI font; float next, slow, burn, lastFuel, lastFuelAt; bool ready;
        Color on, warn, bad, dim, faint;
        UnitCargo cargo; SlingloadHook hook; LandingGear[] gear; TurbineEngine[] engines; UnitPart frontPart, rearPart; UnitPart[] jetPart; bool[] gearGone; BayDoor ramp; int fits;

        // ---- small drawing kit
        Image Box(Transform p, float x, float y, float w, float h, Color c)
        {
            var i = new GameObject("b", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); i.gameObject.layer = canvas.gameObject.layer; i.raycastTarget = false; i.color = c; Put(i.rectTransform, p, x, y, w, h); return i;
        }
        static void Put(RectTransform r, Transform p, float x, float y, float w, float h) { r.SetParent(p, false); r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, -y); r.sizeDelta = new Vector2(w, h); r.localScale = Vector3.one; r.localRotation = Quaternion.identity; }
        TextMeshProUGUI Text(Transform p, float x, float y, float w, float h, float size, string s, TextAlignmentOptions a = TextAlignmentOptions.MidlineLeft)
        {
            var t = new GameObject("t", typeof(RectTransform)).AddComponent<TextMeshProUGUI>(); t.gameObject.layer = canvas.gameObject.layer; t.font = font.font; t.fontSharedMaterial = font.fontSharedMaterial; t.fontSize = size; t.alignment = a; t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; t.raycastTarget = false; t.color = on; t.text = s; Put(t.rectTransform, p, x, y, w, h); return t;
        }
        void Frame(Transform p, float x, float y, float w, float h, Color c, float k = 1.5f) { Box(p, x, y, w, k, c); Box(p, x, y + h - k, w, k, c); Box(p, x, y, k, h, c); Box(p, x + w - k, y, k, h, c); }
        RectTransform Page(string name, Rect at, Transform owner, string title)
        {
            var c = (RectTransform)canvas.transform; var r = new GameObject("goliath_" + name, typeof(RectTransform)).GetComponent<RectTransform>(); r.gameObject.layer = canvas.gameObject.layer; Put(r, owner, 0, 0, at.width, at.height);
            r.rotation = c.rotation; var q = c.rect; r.position = c.TransformPoint(new Vector3(q.xMin + at.x * q.width / 1024f, q.yMax - at.y * q.height / 512f, 0)); r.localScale = Vector3.one * (q.width / 1024f);
            Frame(r, 0, 0, at.width, at.height, dim); if (title != null) { Box(r, 0, 0, at.width, 17, faint); Text(r, 6, 0, at.width - 12, 17, 13, title); } return r;
        }
        class Bar { public RectTransform fill; public Image img; public float w; public void Set(float v, Color c) { fill.sizeDelta = new Vector2(w * Mathf.Clamp01(v), fill.sizeDelta.y); img.color = c; } }
        Bar HBar(Transform p, float x, float y, float w, float h) { Box(p, x, y, w, h, faint); var i = Box(p, x, y, w, h, on); return new Bar { fill = i.rectTransform, img = i, w = w }; }

        // ---- page contents
        TextMeshProUGUI mode, warn1, warn2, balance, jetMode, jetLever, load1, load2, load3, sink, height, gearText;
        readonly TextMeshProUGUI[] rowText = new TextMeshProUGUI[4]; readonly Bar[] rowBar = new Bar[4]; readonly TextMeshProUGUI[] cell = new TextMeshProUGUI[6], cellName = new TextMeshProUGUI[6]; readonly Image[] cellBox = new Image[6];
        readonly TextMeshProUGUI[] rotorText = new TextMeshProUGUI[2], engText = new TextMeshProUGUI[4], jetText = new TextMeshProUGUI[2], gearCell = new TextMeshProUGUI[4], lamp = new TextMeshProUGUI[5]; readonly Bar[] rotorBar = new Bar[2]; readonly RectTransform[] jetBar = new RectTransform[2]; readonly Image[] jetImg = new Image[2], gearBox = new Image[4], lampBox = new Image[5];
        RectTransform balanceMark, leverMark, sinkMark, bay; Image sinkImg, warnBox; readonly List<Image> boxes = new List<Image>(); string cells = ""; int[] station = new int[6];

        public override void Initialize(Aircraft a)
        {
            try { Build(a); ready = true; } catch (Exception e) { Plugin.Log.LogError("Cockpit pages could not be drawn: " + e); }
        }
        void Build(Aircraft a)
        {
            ac = a; tc = a.GetComponent<TandemController>(); canvas = GetComponentInChildren<Canvas>(true); var ct = canvas.transform; Canvas.ForceUpdateCanvases();
            Transform F(string n) => ct.GetComponentsInChildren<Transform>(true).First(x => x.name == n);
            font = F("Airspeed").GetComponent<TextMeshProUGUI>(); var th = ThemeManager.Active.ColorTheme; on = th.AllClear; warn = th.Warning; bad = th.Alert; dim = on * 0.55f; dim.a = 1; faint = on * 0.16f; faint.a = 1;
            foreach (var p in a.partLookup) { if (p == null) continue; if (p.name == "rotor_F") frontPart = p; if (p.name == "rotor_R") rearPart = p; }
            jetPart = new[] { "jet_L", "jet_R" }.Select(n => a.partLookup.First(p => p != null && p.name == n)).ToArray();
            engines = new[] { "engine_FL", "engine_FR", "engine_RL", "engine_RR" }.Select(n => a.partLookup.First(p => p != null && p.name == n).GetComponentInChildren<TurbineEngine>(true)).ToArray();
            gear = a.partLookup.Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<LandingGear>(true)).Distinct().OrderBy(g => a.transform.InverseTransformPoint(g.transform.position).z < 0 ? 1 : 0).ThenBy(g => a.transform.InverseTransformPoint(g.transform.position).x).Take(4).ToArray(); gearGone = new bool[gear.Length];
            var sets = a.weaponManager.hardpointSets; var bayset = sets.First(h => h.name == "Cargo Bay"); ramp = bayset.hardpoints[0].GetCargoDoor();
            lastFuel = a.GetFuelQuantity(); lastFuelAt = Time.time;

            // Main screen
            var right = F("MainRight"); var m = Page("main", Main, right, null); Box(m, 0, 0, Main.width, 21, faint); Text(m, 6, 0, 200, 21, 16, "VL-85 GOLIATH"); mode = Text(m, 190, 0, 191, 21, 16, "", TextAlignmentOptions.MidlineRight);
            void Stock(string n, float x, float y, float s) { var r = (RectTransform)F(n); var size = r.rect.size; Put(r, m, x, y, size.x, size.y); r.localScale = Vector3.one * s; }
            Stock("StatusPanel", 2, 24, 0.81f); Stock("BasicFlightInstrument", 132, 25, 0.80f);
            for (int i = 0; i < 4; i++) { float y = 27 + 40 * i; Text(m, 268, y, 60, 14, 11.5f, new[] { "WEIGHT", "LIFT USED", "FUEL", "THROTTLE" }[i]).color = dim; rowText[i] = Text(m, 268, y + 13, 114, 15, 13.5f, "", TextAlignmentOptions.MidlineRight); rowBar[i] = HBar(m, 268, y + 29, 114, 5); }
            for (int i = 0; i < 6; i++) { float x = 4 + 63.5f * i; cellBox[i] = Box(m, x, 190, 61, 38, faint); cellName[i] = Text(m, x, 191, 61, 15, 11, "", TextAlignmentOptions.Center); cell[i] = Text(m, x, 206, 61, 20, 12, "", TextAlignmentOptions.Center); }
            warnBox = Box(m, 4, 232, 379, 45, faint); warn1 = Text(m, 4, 233, 379, 22, 17, "", TextAlignmentOptions.Center); warn2 = Text(m, 4, 254, 379, 20, 14, "", TextAlignmentOptions.Center);
            void Slot(int i, string set, string label) { station[i] = Array.FindIndex(sets, h => h.name == set); cellName[i].text = label; cellName[i].color = dim; }
            Slot(0, "Left Outer Pylon", "L OUTER"); Slot(1, "Left Inner Pylon", "L INNER"); Slot(2, "Floor Turret Mount", "GUN"); Slot(3, "Slingload Hook", "HOOK"); Slot(4, "Right Inner Pylon", "R INNER"); Slot(5, "Right Outer Pylon", "R OUTER");

            var strip = F("TelemetryPanel");
            // Rotors
            var r1 = Page("rotors", S1, strip, "ROTORS");
            for (int i = 0; i < 2; i++)
            {
                float x = 6 + 122 * i; Text(r1, x, 19, 116, 14, 12, i == 0 ? "FRONT" : "REAR").color = dim; rotorText[i] = Text(r1, x, 33, 116, 17, 15, ""); rotorBar[i] = HBar(r1, x, 52, 114, 7);
                for (int e = 0; e < 2; e++) engText[i * 2 + e] = Text(r1, x + 58 * e, 63, 57, 15, 11.5f, "");
            }
            Text(r1, 6, 82, 100, 13, 11, "LIFT SHARE").color = dim; balance = Text(r1, 128, 82, 116, 13, 11, "", TextAlignmentOptions.MidlineRight); Box(r1, 8, 106, 234, 3, dim); Box(r1, 124, 100, 2, 15, dim); balanceMark = Box(r1, 124, 99, 6, 17, on).rectTransform;
            // Jets
            var r2 = Page("jets", S2, strip, "CRUISE JETS"); jetMode = Text(r2, 120, 0, 124, 17, 13, "", TextAlignmentOptions.MidlineRight);
            for (int i = 0; i < 2; i++) { float x = i == 0 ? 10 : 196; Text(r2, x - 4, 19, 54, 13, 11.5f, i == 0 ? "LEFT" : "RIGHT", TextAlignmentOptions.Center).color = dim; Box(r2, x + 12, 34, 22, 66, faint); jetImg[i] = Box(r2, x + 12, 34, 22, 66, on); jetBar[i] = jetImg[i].rectTransform; jetText[i] = Text(r2, x - 8, 103, 62, 17, 13, "", TextAlignmentOptions.Center); }
            Text(r2, 70, 24, 110, 13, 11.5f, "LEVER", TextAlignmentOptions.Center).color = dim; jetLever = Text(r2, 70, 40, 110, 22, 18, "", TextAlignmentOptions.Center); Box(r2, 70, 78, 110, 3, dim); Box(r2, 124, 72, 2, 15, dim); leverMark = Box(r2, 122, 71, 6, 17, on).rectTransform; Text(r2, 66, 92, 50, 13, 11, "REV").color = dim; Text(r2, 134, 92, 50, 13, 11, "FWD", TextAlignmentOptions.MidlineRight).color = dim;
            // Load
            var r3 = Page("load", S3, strip, "LOAD"); load1 = Text(r3, 90, 0, 154, 17, 13, "", TextAlignmentOptions.MidlineRight); Frame(r3, 8, 24, 234, 52, dim); bay = new GameObject("bay", typeof(RectTransform)).GetComponent<RectTransform>(); Put(bay, r3, 10, 26, 230, 48); load2 = Text(r3, 6, 80, 238, 17, 13, ""); load3 = Text(r3, 6, 101, 238, 18, 14, "");
            // Landing
            var r4 = Page("landing", S4, strip, "LANDING"); gearText = Text(r4, 100, 0, 143, 17, 13, "", TextAlignmentOptions.MidlineRight);
            for (int i = 0; i < 4; i++) { float x = 8 + 58 * (i % 2), y = 24 + 34 * (i / 2); gearBox[i] = Box(r4, x, y, 54, 30, faint); gearCell[i] = Text(r4, x, y, 54, 30, 11.5f, "", TextAlignmentOptions.Center); }
            Text(r4, 8, 94, 112, 26, 11, "NOSE\nMAIN", TextAlignmentOptions.TopLeft).gameObject.SetActive(false);
            Text(r4, 134, 21, 108, 13, 11.5f, "SINK RATE").color = dim; sink = Text(r4, 134, 34, 108, 20, 17, ""); Box(r4, 134, 58, 108, 5, faint); Box(r4, 134 + 54, 55, 2, 11, warn); Box(r4, 134 + 90, 55, 2, 11, bad); sinkImg = Box(r4, 134, 58, 0, 5, on); sinkMark = sinkImg.rectTransform; Text(r4, 134, 70, 108, 13, 11.5f, "HEIGHT").color = dim; height = Text(r4, 134, 83, 108, 20, 17, "");
            // Lamps on the centre pedestal
            var r5 = Page("lamps", Low, F("wingAngleGauge"), null); for (int i = 0; i < 5; i++) { lampBox[i] = Box(r5, 5, 5 + 29 * i, Low.width - 10, 26, faint); lamp[i] = Text(r5, 5, 5 + 29 * i, Low.width - 10, 26, 13, "", TextAlignmentOptions.Center); }
        }
        void Lamp(int i, string s, bool lit, Color c) { lamp[i].text = s; lamp[i].color = lit ? c : dim; var back = c * 0.38f; back.a = 1f; lampBox[i].color = lit ? back : faint; }
        Gearboxes gearboxes;
        static bool Gone(UnitPart p) => p == null || p.IsDetached();
        static string T(float kg) => $"{kg / 1000f:0.0}";
        static string Short(string s) { s = s.ToUpperInvariant(); return s.Length > 9 ? s.Substring(0, 9) : s; }

        public override void Refresh()
        {
            if (!ready || ac == null || Time.time < next) return; next = Time.time + 0.1f;
            try { Draw(); } catch (Exception e) { ready = false; Plugin.Log.LogError("Cockpit pages stopped: " + e); }
        }
        void Draw()
        {
            if (gearboxes == null) gearboxes = ac.GetComponent<Gearboxes>();
            var alarms = new List<(string, Color)>(); var inp = ac.GetInputs(); float agl = ac.radarAlt, v = ac.speed, vy = ac.rb.linearVelocity.y; bool ground = gear.Where((g, i) => !gearGone[i] && g != null).Any(g => g.WeightOnWheel(0.02f)), slowTick = Time.time > slow; if (slowTick) slow = Time.time + 1f;
            var filter = ac.GetControlsFilter(); bool hover = filter != null && filter.IsAutoHoverEnabled();
            mode.text = ground ? "GROUND" : hover ? "AUTO HOVER" : v < 15 ? "HOVER" : v < 45 ? "TRANSITION" : "CRUISE";

            // weight, lift, fuel
            float mass = ac.partLookup.Where(p => !Gone(p)).Sum(p => p.mass), slung = hook != null && hook.GetSuspendedUnit() != null ? hook.GetSuspendedUnit().GetMass() : 0, total = mass + slung, most = Builder.Def.aircraftInfo.maxWeight, lf = Gone(frontPart) ? 0 : Mathf.Max(0, tc.front.GetThrust()), lr = Gone(rearPart) ? 0 : Mathf.Max(0, tc.rear.GetThrust()), fuel = ac.GetFuelQuantity();
            rowText[0].text = $"{T(total)} / {most / 1000f:0} t"; rowBar[0].Set(total / most, total > most ? bad : total > most * 0.9f ? warn : on); if (total > most) alarms.Add(("OVERWEIGHT", warn));
            float used = (lf + lr) / (most * 9.81f); rowText[1].text = $"{used * 100:0}%"; rowBar[1].Set(used, used > 1f ? bad : used > 0.9f ? warn : on);
            if (Time.time - lastFuelAt > 10f) { float b = (lastFuel - fuel) / (Time.time - lastFuelAt); if (b >= 0) burn = burn <= 0 ? b : Mathf.Lerp(burn, b, 0.5f); lastFuel = fuel; lastFuelAt = Time.time; }
            float level = ac.GetFuelLevel(); rowText[2].text = burn > 0.02f ? $"{T(fuel)} t  {Mathf.Min(999, fuel / burn / 60f):0} min" : $"{T(fuel)} t"; rowBar[2].Set(level, level < 0.1f ? bad : level < 0.2f ? warn : on); if (level < 0.1f) alarms.Add(("FUEL LOW", bad));
            rowText[3].text = $"{inp.throttle * 100:0}%"; rowBar[3].Set(inp.throttle, on);

            // rotors and their engines
            for (int i = 0; i < 2; i++)
            {
                bool lost = Gone(i == 0 ? frontPart : rearPart); var s = i == 0 ? tc.front : tc.rear; float rpm = lost ? 0 : s.GetRPMRatio(), lift = i == 0 ? lf : lr; bool low = !lost && !ground && agl > 3 && rpm < 0.92f;
                rotorText[i].text = lost ? "LOST" : $"{rpm * tc.Turning * 100:0}%  {lift / 9810f:0.0} t"; rotorText[i].color = lost ? bad : low ? warn : on; rotorBar[i].Set(lift / (most * 9.81f * 0.6f), low ? warn : on);
                if (lost) alarms.Insert(0, ((i == 0 ? "FRONT" : "REAR") + " ROTOR LOST", bad)); else if (low) alarms.Add(((i == 0 ? "FRONT" : "REAR") + " ROTOR RPM LOW", rpm < 0.8f ? bad : warn));
                if (!lost && gearboxes != null && gearboxes.Leaking(i)) alarms.Add(((i == 0 ? "FRONT" : "REAR") + " GEARBOX OIL LOW", bad));
                if (!lost && !ground && s.GetVRSFactor() > 0.15f && !alarms.Any(q => q.Item1.StartsWith("SETTLING"))) alarms.Add(("SETTLING - FLY FORWARD", bad));
            }
            for (int i = 0; i < 4; i++) { bool ok = engines[i] != null && engines[i].IsOperable() && !Gone(engines[i].GetComponentInParent<UnitPart>()); engText[i].text = (i % 2 == 0 ? "L " : "R ") + (ok ? $"{engines[i].GetPower() / Mathf.Max(1, engines[i].GetMaxPower()) * 100:0}%" : "OUT"); engText[i].color = ok ? on : bad; if (!ok) alarms.Add((new[] { "FRONT LEFT", "FRONT RIGHT", "REAR LEFT", "REAR RIGHT" }[i] + " ENGINE OUT", bad)); }
            float share = lf + lr > 1000 ? lf / (lf + lr) : 0.5f; balance.text = $"F {share * 100:0} / {100 - share * 100:0} R"; balanceMark.anchoredPosition = new Vector2(122 - (share - 0.5f) * 234f, balanceMark.anchoredPosition.y);

            // jets
            float lev = (inp.customAxis1 - 0.5f) * 2f; jetMode.text = ac.flightAssist ? "AUTO" : "MANUAL"; jetLever.text = tc.ReverseHeld ? "REV HELD" : lev < -0.06f ? $"REV {-lev * 100:0}" : lev > 0.06f ? $"FWD {lev * 100:0}" : "IDLE"; leverMark.anchoredPosition = new Vector2(122 + lev * 52, leverMark.anchoredPosition.y);
            for (int i = 0; i < 2; i++) { var j = jetPart[i] != null ? jetPart[i].GetComponentInChildren<Turbofan>(true) : null; bool lost = Gone(jetPart[i]) || j == null; float t = lost ? 0 : j.GetThrust(), k = Mathf.Clamp01(t / Plugin.JetThrust.Value); jetText[i].text = lost ? "LOST" : $"{t / 1000:0} kN"; jetText[i].color = lost ? bad : on; jetImg[i].color = !lost && jetPart[i].hitPoints < 60 ? warn : on; jetBar[i].sizeDelta = new Vector2(22, 66 * k); jetBar[i].anchoredPosition = new Vector2(jetBar[i].anchoredPosition.x, -34 - 66 * (1 - k)); if (lost) alarms.Add(((i == 0 ? "LEFT" : "RIGHT") + " JET LOST", bad)); }

            // load
            var sets = ac.weaponManager.hardpointSets;
            if (slowTick)
            {
                if (hook == null && fits++ < 8) hook = FindObjectsByType<SlingloadHook>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(h => h.attachedUnit == ac);
                var bg = sets.First(h => h.name == "Cargo Bay").hardpoints[0].GetSpawnedPrefab(); cargo = bg != null ? bg.GetComponent<UnitCargo>() : null; Bay(bg);
                for (int i = 0; i < 6; i++)
                {
                    var hp = station[i] < 0 ? null : sets[station[i]].hardpoints[0]; var g = hp?.GetSpawnedPrefab(); var mt = hp?.mount.WeaponMount; bool lost = hp != null && Gone(hp.part);
                    if (lost) { cell[i].text = "LOST"; cell[i].color = bad; } else if (mt == null) { cell[i].text = "---"; cell[i].color = dim; }
                    else if (i == 3) { cell[i].text = "FITTED"; cell[i].color = on; }
                    else { int n = 0; if (g != null) foreach (var w in g.GetComponentsInChildren<Weapon>()) n += w.GetAmmoTotal(); if (n == 0 && hp.BuiltInWeapons != null) foreach (var w in hp.BuiltInWeapons) if (w != null) n += w.GetAmmoTotal(); bool pod = g != null && g.GetComponentInChildren<Countermeasure>() != null; cell[i].text = pod ? "POD ON" : n > 0 ? n.ToString() : "EMPTY"; cell[i].color = pod || n > 0 ? on : warn; }
                }
            }
            bool open = ramp != null && ramp.IsOpen(); load1.text = open ? "RAMP OPEN" : "RAMP CLOSED"; load1.color = open && v > 45 ? warn : on;
            if (hook == null) { load3.text = "HOOK NOT FITTED"; load3.color = dim; }
            else if (hook.GetSuspendedUnit() is Unit u && u != null) { load3.text = $"HOOK: {Short(u.unitName)} {T(u.GetMass())} t"; load3.color = on; }
            else if (hook.deployState == SlingloadHook.DeployState.Deployed)
            {
                Unit tgt = null; float best = 1e9f; foreach (var q in ac.weaponManager.GetTargetList()) if (q != null) { float dq = (q.transform.position - ac.transform.position).sqrMagnitude; if (dq < best) { best = dq; tgt = q; } }
                if (tgt == null) { load3.text = "HOOK: SELECT A LOAD"; load3.color = warn; }
                else { var top = tgt.transform.position + Vector3.up * tgt.definition.height * 0.5f; float d = Vector3.Distance(hook.winch.position, top), side = Vector3.ProjectOnPlane(hook.winch.position - top, Vector3.up).magnitude, down = d - 15.5f; load3.text = side > 8 ? $"HOOK: MOVE OVER, {side:0} m" : down > 0.5f ? $"HOOK: LOWER {down:0} m" : "HOOK: IN REACH"; load3.color = down > 0.5f || side > 8 ? warn : on; }
            }
            else { load3.text = "HOOK STOWED"; load3.color = dim; }

            // landing
            int down1 = 0; string[] nm = { "NOSE L", "NOSE R", "MAIN L", "MAIN R" };
            for (int i = 0; i < gear.Length; i++)
            {
                if (!gearGone[i] && (gear[i] == null || GoliathGear.Broken(gear[i]))) gearGone[i] = true; string s; Color c;
                if (gearGone[i]) { s = "LOST"; c = bad; } else if (ac.gearState == LandingGear.GearState.LockedExtended) { down1++; bool w = gear[i].WeightOnWheel(0.02f); s = w ? "ON GROUND" : "DOWN"; c = on; } else if (ac.gearState == LandingGear.GearState.LockedRetracted) { s = "UP"; c = dim; } else { s = "MOVING"; c = warn; }
                gearCell[i].text = nm[i] + "\n" + s; gearCell[i].color = c; gearBox[i].color = gearGone[i] ? bad * 0.25f : faint;
            }
            int gone = gearGone.Count(q => q); gearText.text = gone > 0 ? $"{gone} LEG{(gone > 1 ? "S" : "")} LOST" : down1 == 4 ? "GEAR DOWN" : ac.gearState == LandingGear.GearState.LockedRetracted ? "GEAR UP" : "GEAR MOVING"; gearText.color = gone > 0 ? bad : on; if (gone > 0) alarms.Add(($"GEAR LOST: {string.Join(", ", nm.Where((q, i) => i < gearGone.Length && gearGone[i]))}", bad));
            float fall = Mathf.Max(0, -vy); sink.text = UnitConverter.ClimbRateReading(vy); height.text = UnitConverter.AltitudeReading(Mathf.Max(0, agl)); var sc = agl < 60 && fall > 5 ? bad : agl < 60 && fall > 3 ? warn : on; sink.color = sc; sinkImg.color = sc; sinkMark.sizeDelta = new Vector2(108 * Mathf.Clamp01(fall / 6f), 5);
            if (!ground && agl < 60 && fall > 5) alarms.Insert(0, ("SINK RATE", bad)); if (!ground && agl < 25 && v < 25 && vy < -0.3f && down1 + gone < 4) alarms.Insert(0, ("GEAR NOT DOWN", bad));

            Lamp(0, "AUTO HOVER", hover, on); Lamp(1, "AUTO JETS", ac.flightAssist, on); Lamp(2, tc.Steadying ? "STEADY" : "BY HAND", tc.Steadying, on); Lamp(3, "RAMP", open, warn); Lamp(4, ac.Ignition ? "ENGINES" : "ENGINES OFF", ac.Ignition, on);
            // worst first
            var show = alarms.OrderBy(q => q.Item2 == bad ? 0 : 1).ToList(); bool flash = Time.time % 1f < 0.6f;
            warn1.text = show.Count == 0 ? "ALL SYSTEMS NORMAL" : show[0].Item1; warn1.color = show.Count == 0 ? dim : flash || show[0].Item2 != bad ? show[0].Item2 : show[0].Item2 * 0.6f; warn2.text = show.Count < 2 ? "" : show.Count == 2 ? show[1].Item1 : $"{show[1].Item1}  +{show.Count - 2} MORE"; if (show.Count > 1) warn2.color = show[1].Item2; warnBox.color = show.Count == 0 ? faint : show[0].Item2 * 0.2f;
        }
        // The bay from above, nose to the left, with every vehicle or squad where it really stands.
        void Bay(GameObject fitted)
        {
            string key = "none", line = "BAY EMPTY"; IReadOnlyList<UnitDefinition> list = null; IReadOnlyList<Rect> at = null; int left = 0;
            if (cargo != null) { left = cargo.GetAmmoLoaded(); list = R.Get<List<UnitDefinition>>(cargo, "cargoUnits"); at = R.Get<List<Rect>>(cargo, "placedCargo"); if (list != null && at != null && list.Count > 0 && left > 0) { key = "c" + left + list.Count; line = $"{left} ABOARD  {T(cargo.currentMass)} / {cargo.CargoLimits.massLimit / 1000:0} t"; } }
            var squads = fitted != null ? fitted.GetComponentsInChildren<MountedTroops>() : new MountedTroops[0]; if (squads.Length > 0) { int n = squads.Sum(q => q.GetAmmoTotal()); key = "t" + n; line = n > 0 ? $"TROOPS ABOARD: {n}" : "TROOPS OUT"; }
            load2.text = line; load2.color = key == "none" ? dim : on; if (key == cells) return; cells = key; foreach (var b in boxes) if (b != null) Destroy(b.gameObject); boxes.Clear();
            if (key[0] == 'c')
            {
                float L = cargo.CargoLimits.dimensions.z, W = cargo.CargoLimits.dimensions.x; var order = Enumerable.Range(0, list.Count).OrderByDescending(i => at[i].center.y).Take(left);   // rearmost leaves first
                foreach (int i in order) { var q = at[i]; var o = cargo.centeringOffset; float x = (L - (q.yMax + o.y)) / L * 230, y = (q.xMin + o.x) / W * 48; var b = Box(bay, x + 1, y + 1, q.height / L * 230 - 2, q.width / W * 48 - 2, dim); boxes.Add(b); var t = Text(b.transform, 0, 0, q.height / L * 230 - 2, q.width / W * 48 - 2, 10, q.height / L * 230 > 34 ? list[i].code : "", TextAlignmentOptions.Center); t.color = on; }
            }
            else if (key[0] == 't') for (int i = 0; i < squads.Length; i++) boxes.Add(Box(bay, 4 + 230f / squads.Length * i, 8, 230f / squads.Length - 8, 32, squads[i].GetAmmoTotal() > 0 ? dim : faint));
        }
    }

    // Plays the start-up drawing in place of the Tarantula's film.
    public class BootPicture : MonoBehaviour
    {
        public RawImage image; public Texture sheet; float t0; const int Cols = 10, Rows = 6;
        void OnEnable() { t0 = Time.time; if (image != null) { var c = ThemeManager.Active.ColorTheme.AllClear; c.a = 1f; image.color = c; } }
        void LateUpdate() { if (image == null || sheet == null) return; if (image.texture != sheet) image.texture = sheet; int f = Mathf.Clamp((int)((Time.time - t0) / 5f * Cols * Rows), 0, Cols * Rows - 1); image.uvRect = new Rect(f % Cols / (float)Cols, 1f - (f / Cols + 1) / (float)Rows, 1f / Cols, 1f / Rows); }
    }
}
