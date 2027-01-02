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
        // Square displays, a strip of lamps in the hood, a large hook camera in the middle and a small standby window beside the horizon ball.
        static readonly Rect PA = new Rect(4, 4, 250, 236), PB = new Rect(258, 4, 250, 236), PC = new Rect(516, 4, 250, 236), PD = new Rect(770, 4, 250, 236), Strip = new Rect(4, 250, 400, 60), Big = new Rect(516, 250, 250, 236), Standby = new Rect(770, 250, 160, 160);
        const float FastAt = 43f, SlowAt = 38f;      // m/s: about 155 and 137 km/h, apart so the screens do not flicker between the two
        bool fast; int held; GameObject[] slowSet, fastSet; GameObject mapPane, hookPane, targetPicture; RawImage hookView, landView, bigView; Eye hookEye, landEye; readonly TextMeshProUGUI[] spare = new TextMeshProUGUI[3]; TextMeshProUGUI clock, hookLine, bigLine, setText, threat1, threat2, threat3;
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
        RectTransform Page(string name, Rect at, Transform owner, string title, float size = 1f)
        {
            var c = (RectTransform)canvas.transform; var r = new GameObject("goliath_" + name, typeof(RectTransform)).GetComponent<RectTransform>(); r.gameObject.layer = canvas.gameObject.layer; Put(r, owner, 0, 0, at.width, at.height);
            r.rotation = c.rotation; var q = c.rect; r.position = c.TransformPoint(new Vector3(q.xMin + at.x * q.width / 1024f, q.yMax - at.y * q.height / 512f, 0)); r.localScale = Vector3.one * (q.width / 1024f * size * c.lossyScale.x / owner.lossyScale.x);
            Frame(r, 0, 0, at.width, at.height, dim); if (title != null) { Box(r, 0, 0, at.width, 17, faint); Text(r, 6, 0, at.width - 12, 17, 13, title); } return r;
        }
        class Bar { public RectTransform fill; public Image img; public float w; public void Set(float v, Color c) { fill.sizeDelta = new Vector2(w * Mathf.Clamp01(v), fill.sizeDelta.y); img.color = c; } }
        Bar HBar(Transform p, float x, float y, float w, float h) { Box(p, x, y, w, h, faint); var i = Box(p, x, y, w, h, on); return new Bar { fill = i.rectTransform, img = i, w = w }; }

        // ---- page contents
        TextMeshProUGUI mode, warn1, warn2, balance, jetMode, jetLever, load1, load2, load3, sink, height, gearText;
        readonly TextMeshProUGUI[] rowText = new TextMeshProUGUI[4]; readonly Bar[] rowBar = new Bar[4]; readonly TextMeshProUGUI[] cell = new TextMeshProUGUI[6], cellName = new TextMeshProUGUI[6]; readonly Image[] cellBox = new Image[6];
        readonly TextMeshProUGUI[] rotorText = new TextMeshProUGUI[2], engText = new TextMeshProUGUI[4], jetText = new TextMeshProUGUI[2], gearCell = new TextMeshProUGUI[4], lamp = new TextMeshProUGUI[5]; readonly Bar[] rotorBar = new Bar[2]; readonly RectTransform[] jetBar = new RectTransform[2]; readonly Image[] jetImg = new Image[2], gearBox = new Image[4], lampBox = new Image[5];
        RectTransform balanceMark, leverMark, sinkMark, bay, driftDot; TextMeshProUGUI drift; bool toldHover; string hoverKey; Image sinkImg, warnBox; readonly List<Image> boxes = new List<Image>(); string cells = ""; int[] station = new int[6];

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

            // Flight: always there
            var right = F("MainRight"); var m = Page("main", PA, right, null); Box(m, 0, 0, 250, 21, faint); Text(m, 6, 0, 130, 21, 14, "VL-85 GOLIATH"); mode = Text(m, 120, 0, 125, 21, 14, "", TextAlignmentOptions.MidlineRight);
            void Stock(string n, Transform on, float x, float y, float k) { var r = (RectTransform)F(n); var size = r.rect.size; Put(r, on, x, y, size.x, size.y); r.localScale = Vector3.one * k; }
            Stock("BasicFlightInstrument", m, 2, 23, 0.80f);
            for (int i = 0; i < 4; i++) { float y = 24 + 39 * i; Text(m, 138, y, 60, 14, 11.5f, new[] { "WEIGHT", "LIFT USED", "FUEL", "THROTTLE" }[i]).color = dim; rowText[i] = Text(m, 138, y + 13, 108, 15, 13.5f, "", TextAlignmentOptions.MidlineRight); rowBar[i] = HBar(m, 138, y + 29, 108, 5); }
            warnBox = Box(m, 3, 186, 244, 46, faint); warn1 = Text(m, 3, 187, 244, 23, 15, "", TextAlignmentOptions.Center); warn2 = Text(m, 3, 209, 244, 20, 12, "", TextAlignmentOptions.Center);

            // Map and target picture, fast
            var map = Page("map", PB, right, null); map.gameObject.AddComponent<RectMask2D>(); mapPane = map.gameObject; var left = (RectTransform)F("MainLeft"); var was = left.rect.size; Put(left, map, -10, -40, was.x, was.y); left.localScale = Vector3.one * (236f / was.y);
            var bt = left.Find("Buttons"); if (bt != null) bt.gameObject.SetActive(false); var tac = GetComponent<TacScreen>(); targetPicture = R.Get<GameObject>(tac, "targetCamDisplay");
            foreach (var n in new[] { "targetCamDisplay", "landingCamDisplay" }) { var d = (RectTransform)R.Get<GameObject>(tac, n).transform; Put(d, map, 1, 1, 248, 234); }
            clock = R.Get<TextMeshProUGUI>(tac, "timeDisplay"); if (clock != null) { Put(clock.rectTransform, map, 6, 216, 90, 14); clock.enableAutoSizing = false; clock.fontSize = 11.5f; clock.alignment = TextAlignmentOptions.MidlineLeft; }
            // Start-up: the checks scroll in the left half of the pilot's screen, the drawing turns in the right half
            var bh = GetComponentInChildren<BootHandler>(true);
            if (bh != null)
            {
                var bt1 = R.Get<TextMeshProUGUI>(bh, "bootText"); var home = bt1.transform.parent; var cr = (RectTransform)canvas.transform; float u = cr.rect.width / 1024f;
                void At(RectTransform r, Transform on, float x, float y, float w, float h, float k) { Put(r, on, 0, 0, w / k, h / k); r.rotation = cr.rotation; r.position = cr.TransformPoint(new Vector3(cr.rect.xMin + x * u, cr.rect.yMax - y * u, 0)); r.localScale = Vector3.one * (u * k * cr.lossyScale.x / on.lossyScale.x); }
                var hold = new GameObject("goliath_boot", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>(); hold.gameObject.layer = canvas.gameObject.layer; At(hold, home, 8, 36, 262, 200, 1f);
                At(bt1.rectTransform, hold, 8, 36, 262, 200, 0.8f); bt1.enableAutoSizing = false; bt1.enableWordWrapping = false; bt1.overflowMode = TextOverflowModes.Overflow; bt1.alignment = TextAlignmentOptions.BottomLeft;
                var pr = R.Get<RawImage>(bh, "bootVideoImage").rectTransform; foreach (var f in pr.GetComponents<AspectRatioFitter>()) DestroyImmediate(f); foreach (var f in pr.GetComponents<ContentSizeFitter>()) DestroyImmediate(f);
                var show = new GameObject("goliath_boot_picture", typeof(RectTransform)).GetComponent<RectTransform>(); show.gameObject.layer = canvas.gameObject.layer; At(show, home.parent, 276, 40, 228, 192, 1f); show.SetSiblingIndex(home.GetSiblingIndex() + 1); var sheet = pr.GetComponent<BootPicture>()?.sheet; float shape = sheet != null ? (sheet.height / 6f) / (sheet.width / 10f) : 0.6f, ph = Mathf.Min(192, 228 * shape), pw = ph / shape;
                At(pr, show, 276 + (228 - pw) / 2, 40 + (192 - ph) / 2, pw, ph, 1f); Plugin.Log.LogInfo($"Start-up drawing {pw:0}x{ph:0}, parts {string.Join(",", pr.GetComponents<Component>().Select(c => c.GetType().Name))}");
            }
            // Hook camera, slow
            var hp0 = Page("hook", PB, right, null); hookPane = hp0.gameObject; hookView = View(hp0); Frame(hp0, 105, 98, 40, 40, on * 0.8f, 1f); Box(hp0, 124.5f, 88, 1, 60, on * 0.8f); Box(hp0, 95, 117.5f, 60, 1, on * 0.8f); Bar2(hp0, 0, 17); Text(hp0, 6, 0, 120, 17, 13, "HOOK CAMERA"); Bar2(hp0, 214, 22); hookLine = Text(hp0, 4, 214, 242, 22, 13.5f, "", TextAlignmentOptions.Center);

            var strip = F("TelemetryPanel"); var half = new Rect(PC.x + 7, PC.y, 250, 126); var half2 = new Rect(PC.x + 7, PC.y + 118, 250, 126);
            // Rotors
            var r1 = Page("rotors", half, strip, "ROTORS", 0.93f);
            for (int i = 0; i < 2; i++)
            {
                float x = 6 + 122 * i; Text(r1, x, 19, 116, 14, 12, i == 0 ? "FRONT" : "REAR").color = dim; rotorText[i] = Text(r1, x, 33, 116, 17, 15, ""); rotorBar[i] = HBar(r1, x, 52, 114, 7);
                for (int e = 0; e < 2; e++) engText[i * 2 + e] = Text(r1, x + 58 * e, 63, 57, 15, 11.5f, "");
            }
            Text(r1, 6, 82, 100, 13, 11, "LIFT SHARE").color = dim; balance = Text(r1, 128, 82, 116, 13, 11, "", TextAlignmentOptions.MidlineRight); Box(r1, 8, 106, 234, 3, dim); Box(r1, 124, 100, 2, 15, dim); balanceMark = Box(r1, 124, 99, 6, 17, on).rectTransform;
            // Jets
            var r2 = Page("jets", half2, strip, "CRUISE JETS", 0.93f); jetMode = Text(r2, 120, 0, 124, 17, 13, "", TextAlignmentOptions.MidlineRight);
            for (int i = 0; i < 2; i++) { float x = i == 0 ? 10 : 196; Text(r2, x - 4, 19, 54, 13, 11.5f, i == 0 ? "LEFT" : "RIGHT", TextAlignmentOptions.Center).color = dim; Box(r2, x + 12, 34, 22, 66, faint); jetImg[i] = Box(r2, x + 12, 34, 22, 66, on); jetBar[i] = jetImg[i].rectTransform; jetText[i] = Text(r2, x - 8, 103, 62, 17, 13, "", TextAlignmentOptions.Center); }
            Text(r2, 70, 24, 110, 13, 11.5f, "LEVER", TextAlignmentOptions.Center).color = dim; jetLever = Text(r2, 70, 40, 110, 22, 18, "", TextAlignmentOptions.Center); Box(r2, 70, 78, 110, 3, dim); Box(r2, 124, 72, 2, 15, dim); leverMark = Box(r2, 122, 71, 6, 17, on).rectTransform; Text(r2, 66, 92, 50, 13, 11, "REV").color = dim; Text(r2, 134, 92, 50, 13, 11, "FWD", TextAlignmentOptions.MidlineRight).color = dim;
            // Load
            var r3 = Page("load", half2, strip, "LOAD", 0.93f); load1 = Text(r3, 90, 0, 154, 17, 13, "", TextAlignmentOptions.MidlineRight); Frame(r3, 8, 24, 234, 52, dim); bay = new GameObject("bay", typeof(RectTransform)).GetComponent<RectTransform>(); Put(bay, r3, 10, 26, 230, 48); load2 = Text(r3, 6, 80, 238, 17, 13, ""); load3 = Text(r3, 6, 101, 238, 18, 14, "");
            // Landing camera, slow, with the wheels and height written over it
            var r4 = Page("landing", PD, strip, null); landView = View(r4); Bar2(r4, 0, 17); Text(r4, 6, 0, 120, 17, 13, "LANDING"); gearText = Text(r4, 100, 0, 143, 17, 13, "", TextAlignmentOptions.MidlineRight);
            Frame(r4, 95, 82, 60, 60, on * 0.7f, 1f); Box(r4, 124.5f, 82, 1, 60, on * 0.7f); Box(r4, 95, 111.5f, 60, 1, on * 0.7f); driftDot = Box(r4, 121, 108, 8, 8, warn).rectTransform; drift = Text(r4, 6, 20, 238, 16, 13, "", TextAlignmentOptions.Center); Bar2(r4, 160, 76);
            Text(r4, 6, 162, 60, 13, 11.5f, "SINK RATE").color = dim; sink = Text(r4, 6, 175, 110, 20, 16, ""); Box(r4, 6, 197, 108, 4, faint); Box(r4, 60, 194, 2, 9, warn); Box(r4, 96, 194, 2, 9, bad); sinkImg = Box(r4, 6, 197, 0, 4, on); sinkMark = sinkImg.rectTransform;
            Text(r4, 134, 162, 60, 13, 11.5f, "HEIGHT").color = dim; height = Text(r4, 134, 175, 112, 20, 16, "");
            for (int i = 0; i < 4; i++) { float x = 4 + 61 * i; gearBox[i] = Box(r4, x, 206, 59, 27, faint); gearCell[i] = Text(r4, x, 206, 59, 27, 10f, "", TextAlignmentOptions.Center); }
            // Threats and stores, fast
            var r6 = Page("stores", PD, right, "THREATS + STORES"); Stock("StatusPanel", r6, 14, 20, 0.62f);
            Text(r6, 140, 24, 100, 13, 11.5f, "INCOMING").color = dim; threat1 = Text(r6, 140, 37, 106, 20, 16, ""); Text(r6, 140, 62, 100, 13, 11.5f, "NEAREST").color = dim; threat2 = Text(r6, 140, 75, 106, 18, 14, ""); Text(r6, 140, 98, 100, 13, 11.5f, "FROM").color = dim; threat3 = Text(r6, 140, 111, 106, 18, 14, "");
            for (int i = 0; i < 6; i++) { float x = 4 + 81.5f * (i % 3), y = 160 + 37 * (i / 3); cellBox[i] = Box(r6, x, y, 79, 35, faint); cellName[i] = Text(r6, x, y + 1, 79, 14, 11, "", TextAlignmentOptions.Center); cell[i] = Text(r6, x, y + 15, 79, 18, 12, "", TextAlignmentOptions.Center); }
            void Slot(int i, string set, string label) { station[i] = Array.FindIndex(sets, h => h.name == set); cellName[i].text = label; cellName[i].color = dim; }
            Slot(0, "Left Outer Pylon", "L OUTER"); Slot(1, "Floor Turret Mount", "GUN"); Slot(2, "Right Outer Pylon", "R OUTER"); Slot(3, "Slingload Hook", "HOOK"); Slot(4, "Left Inner Pylon", "L INNER"); Slot(5, "Right Inner Pylon", "R INNER");
            slowSet = new[] { hookPane, r3.gameObject, r4.gameObject }; fastSet = new[] { mapPane, r2.gameObject, r6.gameObject };
            // Lamps on the console
            var r5 = Page("lamps", Strip, F("wingAngleGauge"), null); for (int i = 0; i < 5; i++) { lampBox[i] = Box(r5, 4 + 79 * i, 4, 76, 26, faint); lamp[i] = Text(r5, 4 + 79 * i, 4, 76, 26, 11.5f, "", TextAlignmentOptions.Center); } setText = Text(r5, 4, 33, 392, 22, 14, "", TextAlignmentOptions.Center);
            // The large middle screen keeps the hook camera up at any speed
            var r7 = Page("bighook", Big, F("wingAngleGauge"), null); bigView = View(r7); Frame(r7, 105, 98, 40, 40, on * 0.8f, 1f); Box(r7, 124.5f, 88, 1, 60, on * 0.8f); Box(r7, 95, 117.5f, 60, 1, on * 0.8f); Bar2(r7, 0, 17); Text(r7, 6, 0, 120, 17, 13, "HOOK CAMERA"); Bar2(r7, 214, 22); bigLine = Text(r7, 4, 214, 242, 22, 13.5f, "", TextAlignmentOptions.Center);
            // Height, speed and heading beside the horizon ball
            var r8 = Page("standby", Standby, F("wingAngleGauge"), null); for (int i = 0; i < 3; i++) { Text(r8, 7, 8 + 50 * i, 50, 44, 18, new[] { "ALT", "SPD", "HDG" }[i]).color = dim; spare[i] = Text(r8, 40, 8 + 50 * i, 113, 44, 24, "", TextAlignmentOptions.MidlineRight); }
            foreach (var e in a.partLookup.Where(p => p != null).SelectMany(p => p.GetComponentsInChildren<Eye>(true)).Distinct()) if (e.which == "hook") hookEye = e; else landEye = e;
            Plugin.Log.LogInfo($"Cockpit pages: canvas {((RectTransform)canvas.transform).rect.size}, left {was}, cameras {hookEye != null}/{landEye != null}"); Pick();
        }
        RawImage View(RectTransform p) { var i = new GameObject("view", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); i.gameObject.layer = canvas.gameObject.layer; i.raycastTarget = false; i.color = Color.black; Put(i.rectTransform, p, 1, 1, 248, 234); return i; }
        void Bar2(RectTransform p, float y, float h) { var c = faint; c.a = 1f; Box(p, 1, y, 248, h, c); }
        // Which half of the pages is up: by speed, unless the pilot has locked one. A chosen target's picture takes the map's place at any speed while the hook is not in use.
        void Pick()
        {
            float v = ac.speed; fast = held == 1 ? false : held == 2 ? true : fast ? v > SlowAt : v > FastAt; bool hooking = hook != null && hook.deployState != SlingloadHook.DeployState.Retracted, target = targetPicture != null && targetPicture.activeSelf && !hooking;
            foreach (var g in slowSet) Show(g, g == hookPane ? !fast && !target : !fast); foreach (var g in fastSet) Show(g, g == mapPane ? fast || target : fast);
            if (clock != null) clock.enabled = !target; setText.text = held == 0 ? (fast ? "SCREENS: AUTO - CRUISE" : "SCREENS: AUTO - LOW SPEED") : held == 1 ? "SCREENS: LOCKED LOW SPEED" : "SCREENS: LOCKED CRUISE"; setText.color = held == 0 ? dim : on;
            bool inside = CameraStateManager.cameraMode == CameraMode.cockpit; Look(hookView, hookEye, inside && hookPane.activeSelf); Look(bigView, hookEye, inside); Look(landView, landEye, inside && !fast);
        }
        static void Show(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }
        void Look(RawImage i, Eye e, bool on) { if (e == null) { i.texture = null; i.color = Color.black; } else if (on) { i.texture = e.Watch(); i.color = new Color(0.5f, 0.55f, 0.5f); } }
        // The shortcut's own check refuses the key while any other key is down, and in flight one nearly always is.
        static bool Pressed() { var k = Plugin.ScreenKey.Value; if (k.MainKey == KeyCode.None || !BepInEx.UnityInput.Current.GetKeyDown(k.MainKey)) return false; foreach (var m in k.Modifiers) if (!BepInEx.UnityInput.Current.GetKey(m)) return false; return true; }
        void Update() { if (ready && Pressed()) { held = (held + 1) % 3; Pick(); } }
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
        // Coming in to land: which way you are sliding, and how to get auto hover to do the holding still. It only shows things; nothing here touches the controls.
        void Guide(bool ground, bool hover, float agl, float v, float vy, List<(string, Color)> alarms)
        {
            var flat = Quaternion.Inverse(Quaternion.Euler(0, ac.transform.eulerAngles.y, 0)) * ac.rb.linearVelocity; float side = flat.x, ahead = flat.z, slide = Mathf.Sqrt(side * side + ahead * ahead);
            var at = Vector2.ClampMagnitude(new Vector2(side, ahead) * 8f, 40f); driftDot.anchoredPosition = new Vector2(121 + at.x, -108 + at.y);
            var c = agl > 40 || ground ? on : slide > 4f ? bad : slide > 1.5f ? warn : on; driftDot.GetComponent<Image>().color = c;
            drift.text = ground ? "ON THE GROUND" : slide < 0.6f ? "HOLDING STILL" : $"DRIFT {(Mathf.Abs(side) > Mathf.Abs(ahead) ? side > 0 ? "RIGHT" : "LEFT" : ahead > 0 ? "FORWARD" : "BACK")} {slide:0.0} m/s"; drift.color = c;
            if (ground) { if (v < 2f) toldHover = false; return; }
            if (agl > 80f || v > 25f || agl < 2f) return;
            if (hoverKey == null) hoverKey = HoverKey();
            if (hover) alarms.Add((vy < -0.4f ? "AUTO HOVER - COMING DOWN" : "AUTO HOVER - LOWER THROTTLE TO LAND", on)); else alarms.Add(($"HOLD {hoverKey} FOR AUTO HOVER", on));
            if (toldHover || hover || vy > 0.5f || !GameManager.IsLocalAircraft(ac)) return;
            toldHover = true; SceneSingleton<AircraftActionsReport>.i?.ReportText($"Landing? Hold <b>{hoverKey}</b> for auto hover, then lower the throttle", 8f);
        }
        static string HoverKey()
        {
            try { var m = GameManager.playerInput.controllers.maps.GetFirstElementMapWithAction("Flight Assist", true); if (m != null && !string.IsNullOrEmpty(m.elementIdentifierName)) return m.elementIdentifierName.ToUpperInvariant(); } catch (Exception) { }
            return "FLIGHT ASSIST";
        }
        void Draw()
        {
            if (gearboxes == null) gearboxes = ac.GetComponent<Gearboxes>(); Pick();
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

            hookLine.text = bigLine.text = load3.text; hookLine.color = bigLine.color = load3.color;
            spare[0].text = UnitConverter.AltitudeReading(Mathf.Max(0, agl)); spare[1].text = UnitConverter.SpeedReading(v); spare[2].text = $"{Mathf.RoundToInt(ac.transform.eulerAngles.y) % 360:000}";
            var inbound = ac.GetMissileWarningSystem().knownMissiles.Where(q => q != null).OrderBy(q => (q.transform.position - ac.transform.position).sqrMagnitude).ToList(); threat1.text = inbound.Count == 0 ? "NONE" : inbound.Count == 1 ? "1 MISSILE" : $"{inbound.Count} MISSILES"; threat1.color = inbound.Count == 0 ? dim : bad;
            if (inbound.Count == 0) threat2.text = threat3.text = "---"; else { var to = inbound[0].transform.position - ac.transform.position; var lo = ac.transform.InverseTransformDirection(to); threat2.text = UnitConverter.DistanceReading(to.magnitude); threat3.text = $"{(Mathf.RoundToInt(Mathf.Atan2(lo.x, lo.z) * Mathf.Rad2Deg / 30f) + 11) % 12 + 1} O'CLOCK"; alarms.Insert(0, ("MISSILE - " + threat3.text, bad)); } threat2.color = threat3.color = inbound.Count == 0 ? dim : bad;

            // landing
            int down1 = 0; string[] nm = { "NOSE L", "NOSE R", "MAIN L", "MAIN R" };
            for (int i = 0; i < gear.Length; i++)
            {
                if (!gearGone[i] && (gear[i] == null || GoliathGear.Broken(gear[i]))) gearGone[i] = true; string s; Color c;
                if (gearGone[i]) { s = "LOST"; c = bad; } else if (ac.gearState == LandingGear.GearState.LockedExtended) { down1++; bool w = gear[i].WeightOnWheel(0.02f); s = w ? "ON GROUND" : "DOWN"; c = on; } else if (ac.gearState == LandingGear.GearState.LockedRetracted) { s = "UP"; c = dim; } else { s = "MOVING"; c = warn; }
                gearCell[i].text = nm[i] + "\n" + s; gearCell[i].color = c; gearBox[i].color = gearGone[i] ? bad * 0.25f : faint;
            }
            int gone = gearGone.Count(q => q); gearText.text = gone > 0 ? $"{gone} LEG{(gone > 1 ? "S" : "")} LOST" : down1 == 4 ? "GEAR DOWN" : ac.gearState == LandingGear.GearState.LockedRetracted ? "GEAR UP" : "GEAR MOVING"; gearText.color = gone > 0 ? bad : on; if (gone > 0) alarms.Add(($"GEAR LOST: {string.Join(", ", nm.Where((q, i) => i < gearGone.Length && gearGone[i]))}", bad));
            float fall = Mathf.Max(0, -vy); sink.text = UnitConverter.ClimbRateReading(vy); height.text = UnitConverter.AltitudeReading(Mathf.Max(0, agl)); var sc = agl < 60 && fall > 5 ? bad : agl < 60 && fall > 3 ? warn : on; sink.color = sc; sinkImg.color = sc; sinkMark.sizeDelta = new Vector2(108 * Mathf.Clamp01(fall / 6f), 4);
            if (!ground && agl < 60 && fall > 5) alarms.Insert(0, ("SINK RATE", bad)); if (!ground && agl < 25 && v < 25 && vy < -0.3f && down1 + gone < 4) alarms.Insert(0, ("GEAR NOT DOWN", bad));

            Guide(ground, hover, agl, v, vy, alarms);
            Lamp(0, "AUTO HOVER", hover, on); Lamp(1, "AUTO JETS", ac.flightAssist, on); Lamp(2, tc.Steadying ? "STEADY" : "BY HAND", tc.Steadying, on); Lamp(3, "RAMP", open, warn); Lamp(4, ac.Ignition ? "ENGINES" : "ENGINES OFF", ac.Ignition, on);
            // worst first
            var show = alarms.OrderBy(q => q.Item2 == bad ? 0 : q.Item2 == warn ? 1 : 2).ToList(); bool flash = Time.time % 1f < 0.6f;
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
