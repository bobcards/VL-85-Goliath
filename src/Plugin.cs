using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace HeavyLift
{
    // Adds a new aircraft: Tarantula hull, two big tandem rotors (UH-90 parts), two turbofans (C-75 parts).
    // Nothing in the game's own aircraft is changed; everything is done on copies.
    [BepInPlugin("custom.heavylift", "Heavy Lift", Greet.Version)]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;
        internal static ConfigEntry<BepInEx.Configuration.KeyboardShortcut> ScreenKey;
        internal static ConfigEntry<bool> TellOthers;
        internal static ConfigEntry<float> PitchMix, YawMix, CyclicPitch, JetThrust, LiftNumber, YawForce, Steadiness, TailArea;
        void Awake()
        {
            Log = Logger;
            PitchMix = Config.Bind("Controls", "PitchMix", 0.25f, "How strongly front/rear rotor lift differs to pitch the nose");
            CyclicPitch = Config.Bind("Controls", "CyclicPitch", 0.3f, "How much both rotors also tilt with pitch input");
            YawMix = Config.Bind("Controls", "YawMix", 1.2f, "How strongly the rotors tilt in opposite directions to turn");
            YawForce = Config.Bind("Controls", "YawForce", 42000f, "Extra sideways push at each rotor to turn, in newtons");
            TailArea = Config.Bind("Handling", "TailArea", 12f, "Square metres of tail surface that keeps the nose steady at speed; 0 is the old behaviour");
            Steadiness = Config.Bind("Handling", "Steadiness", 1f, "Hands-off help: 0 is none, 1 is normal, 2 is strong");
            ScreenKey = Config.Bind("Cockpit", "ScreenLock", new BepInEx.Configuration.KeyboardShortcut(KeyCode.RightBracket), "Switches the cockpit screens: by speed, always low speed, always cruise");
            TellOthers = Config.Bind("Online", "TellPlayersWithoutTheMod", true, "When you host, players who join without the Goliath get one chat line saying what they need");
            JetThrust = Config.Bind("Power", "CruiseJetThrust", 55000f, "Thrust of each turbofan in newtons");
            LiftNumber = Config.Bind("Power", "RotorLift", 0.17f, "Lift strength of each rotor blade");
            var h = new Harmony("custom.heavylift");
            h.Patch(AccessTools.Method(typeof(Encyclopedia), "AfterLoad", Type.EmptyTypes), prefix: new HarmonyMethod(typeof(Patches), nameof(Patches.AddAircraft)));
            var hangar = new HarmonyMethod(typeof(Patches), nameof(Patches.AddToHangar)); var clear = new HarmonyMethod(typeof(Patches), nameof(Patches.PadMustBeClear));
            h.Patch(AccessTools.Method(typeof(Hangar), "GetAvailableAircraft"), prefix: hangar);
            h.Patch(AccessTools.Method(typeof(Hangar), "CanSpawnAircraft"), prefix: hangar, postfix: clear);
            h.Patch(AccessTools.Method(typeof(HeloControlsFilter), "Filter"), prefix: new HarmonyMethod(typeof(TandemController), nameof(TandemController.Steady)) { priority = Priority.Low });
            h.Patch(AccessTools.Method(typeof(CargoManagerUI), "Initialize"), prefix: new HarmonyMethod(typeof(Patches), nameof(Patches.OldBoxes)));
            h.Patch(AccessTools.Method(typeof(AeroPart), "CheckAttachment"), prefix: new HarmonyMethod(typeof(Patches), nameof(Patches.HeldRudder)));
            h.Patch(AccessTools.Method(typeof(SwashRotor), "CheckCollisions"), prefix: new HarmonyMethod(typeof(Patches), nameof(Patches.OwnHub)));
            RotorWatch.Fit(h); Crash.Fit(h); BladeTalk.Fit(h);
            h.Patch(AccessTools.Method(typeof(Transmission), "RequestPower"), prefix: new HarmonyMethod(typeof(Governor), nameof(Governor.Request)));
            h.Patch(AccessTools.Method(typeof(CompoundHeloController), "FixedUpdate"), prefix: new HarmonyMethod(typeof(TandemController), nameof(TandemController.AutoThrust)));
            h.Patch(AccessTools.Method(typeof(CargoRamp), "FixedUpdate"), postfix: new HarmonyMethod(typeof(Ramp), nameof(Ramp.Tick))); h.Patch(AccessTools.Method(typeof(CargoRamp), "OpenDoor"), postfix: new HarmonyMethod(typeof(Ramp), nameof(Ramp.Opened)));
            h.Patch(AccessTools.Method(typeof(LandingGear), "BreakWheel"), postfix: new HarmonyMethod(typeof(Drop), nameof(Drop.LegOff)));
            foreach (var t in new[] { typeof(GroundVehicle), typeof(Container) }) h.Patch(AccessTools.Method(t, "InitializeUnit"), postfix: new HarmonyMethod(typeof(Drop), nameof(Drop.Appeared)));
            Online.Install(h); Greet.Fit(h); Shared.Fit(h);
            Log.LogInfo("Heavy Lift loaded.");
        }
    }

    static class Patches
    {
        static readonly FieldInfo Avail = AccessTools.Field(typeof(Hangar), "availableAircraft");
        // The game drops a part that shifts and tilts on its mount. The rudders hidden in the rear tower tilt all the time; only their hinges giving way counts for them.
        public static bool HeldRudder(AeroPart __instance) => !(__instance.name.StartsWith("rudder_") && __instance.parentUnit is Aircraft a && Builder.Def != null && a.definition == Builder.Def);
        // In a hard turn the blades bend up past their own hub, which the game took for a crash and shattered them. Anything further out still counts.
        static readonly FieldInfo Span = AccessTools.Field(typeof(SwashRotor), "span"), Len = AccessTools.Field(typeof(SwashRotor), "length");
        public static bool OwnHub(SwashRotor __instance, ref bool __result)
        {
            if (!(__instance.GetUnit() is Aircraft a) || Builder.Def == null || a.definition != Builder.Def) return true;
            var sp = (Transform)Span.GetValue(__instance); float len = (float)Len.GetValue(__instance); int mask = ~((int)PhysicsLayers.ExclusionZonesMask | (int)PhysicsLayers.IgnoreCollisionsMask | (int)PhysicsLayers.MusicAreaMask); Vector3 p = sp.position, f = sp.forward;
            if (!Physics.Linecast(p, p + f * len, out var hit, mask)) return true;
            var hub = __instance.GetComponentInParent<RotorShaft>(); if (hub == null || hit.collider.GetComponentInParent<RotorShaft>() != hub || len <= 2f) return true;
            if (Physics.Linecast(p + f * 2f, p + f * len, mask)) return true;
            if (Datum.WaterPlane().Raycast(new Ray(p, f), out var wet) && wet > 0f && wet < len) return true;
            __result = false; return false;
        }
        // The loading picture forgets its old boxes when the bay is rebuilt, leaving cargo on show that Clear can't remove.
        public static void OldBoxes(CargoManagerUI __instance, UnitCargo unitCargo)
        {
            if (R.Get<UnitCargo>(__instance, "unitCargo") == unitCargo) return;
            foreach (var o in R.Get<List<GameObject>>(__instance, "cargoVisObjects")) if (o != null) UnityEngine.Object.Destroy(o);
        }
        public static void AddAircraft(Encyclopedia __instance)
        {
            try
            {
                if (Builder.Def == null) Builder.Build(__instance);
                if (Builder.Def != null && !__instance.aircraft.Contains(Builder.Def)) __instance.aircraft.Add(Builder.Def);
            }
            catch (Exception e) { Builder.Def = null; Plugin.Log.LogError("Could not build the aircraft, so it was left out: " + e); }
        }
        // The game does not notice an aircraft parked on a pad it did not launch from there, and would spawn into it.
        public static void PadMustBeClear(Hangar __instance, AircraftDefinition definition, ref bool __result)
        {
            if (!__result || Builder.Def == null || definition != Builder.Def) return;
            var t = __instance.GetSpawnTransform(); if (t == null) return;
            foreach (var u in UnitRegistry.allUnits)
            {
                if (!(u is Aircraft) || u == null) continue;
                var q = Quaternion.Inverse(t.rotation) * (u.transform.position - t.position);
                if (Mathf.Abs(q.x) < 14f && Mathf.Abs(q.z) < 26f && Mathf.Abs(q.y) < 10f) { __result = false; return; }
            }
        }
        // Offered wherever the Tarantula is, unless the server does not have the mod.
        public static void AddToHangar(Hangar __instance)
        {
            if (Builder.Def == null) return;
            var a = (AircraftDefinition[])Avail.GetValue(__instance);
            if (a == null || !a.Contains(Builder.HullDef)) return;
            bool has = a.Contains(Builder.Def), offer = Online.Offered; if (has == offer) return;
            Avail.SetValue(__instance, offer ? a.Append(Builder.Def).ToArray() : a.Where(d => d != Builder.Def).ToArray());
        }
    }

    static class R
    {
        public static void Set(object o, string f, object v)
        {
            var fi = AccessTools.Field(o.GetType(), f) ?? throw new MissingFieldException(o.GetType().Name, f);
            fi.SetValue(o, v);
        }
        public static T Get<T>(object o, string f) => (T)(AccessTools.Field(o.GetType(), f) ?? throw new MissingFieldException(o.GetType().Name, f)).GetValue(o);
    }

    static class Builder
    {
        public static AircraftDefinition Def, HullDef;
        static GameObject holder;
        const float BladeLength = 15f; public const float RPM = 134f; const int Blades = 6;

        static Transform Find(Transform t, string n) =>
            t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n) ?? throw new Exception("part not found: " + n);

        public static void Build(Encyclopedia enc)
        {
            AircraftDefinition D(string prefab) => enc.aircraft.FirstOrDefault(a => a != null && a.unitPrefab != null && a.unitPrefab.name == prefab) ?? throw new Exception("aircraft not found: " + prefab);
            HullDef = D("QuadVTOL1");
            var heli = D("UtilityHelo1").unitPrefab.transform;
            var jet = D("CargoJet1").unitPrefab.transform;

            // Parent is inactive, so the copy never "wakes up" while it is being modified.
            holder = new GameObject("HeavyLiftPrefabs"); holder.SetActive(false); UnityEngine.Object.DontDestroyOnLoad(holder);
            var go = UnityEngine.Object.Instantiate(HullDef.unitPrefab, holder.transform, false);
            go.name = "HeavyLiftTandem1";
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            var root = go.transform; var ac = go.GetComponent<Aircraft>();

            // 1. Propellers off, tilting wings locked level.
            foreach (var n in new[] { "hub_FL", "hub_FR", "hub_RL", "hub_RR" }) UnityEngine.Object.DestroyImmediate(Find(root, n).gameObject);
            foreach (var e in go.GetComponentsInChildren<TurbineEngine>(true))
                R.Set(e, "criticalParts", R.Get<UnitPart[]>(e, "criticalParts").Where(p => p != null).ToArray());
            UnityEngine.Object.DestroyImmediate(go.GetComponentInChildren<TiltWingController>(true));
            foreach (var s in new[] { "FL", "FR", "RL", "RR" })
            {
                var w = Find(root, "wing2_" + s); w.localRotation = Quaternion.identity;
                w.GetComponent<AeroPart>().Joints = new[] { Joint(Find(root, "wing1_" + s).GetComponent<AeroPart>(), 1500000f) };
            }

            // 1b. The bigger body, with a bit more weight in the hull and stronger joints to match.
            Hull.Strip(root); Stretch.Apply(root); Hull.Fit(root, ac);
            foreach (var p in go.GetComponentsInChildren<AeroPart>(true))
                if (p.transform == root || p.name.StartsWith("wall_") || p.name.StartsWith("floor") || p.name.StartsWith("gearbox_") || p.name == "ramp" || p.name == "tail")
                {
                    p.mass *= 1.2f; if (p.Joints == null) continue;
                    // Rotors at the two ends bend the body along its whole length, which the donor's joints were never sized for.
                    foreach (var j in p.Joints) { float f = p.name == "ramp" ? 4f : 3f, min = p.name == "gearbox_F" ? 600000f : 0f; j.breakForce = Mathf.Max(min, j.breakForce * f); j.breakTorque = Mathf.Max(min, j.breakTorque * f); }
                }

            // The wheels hang off the cheeks and side pods, so those take every landing; the cockpit is shaken by them too.
            foreach (var p in go.GetComponentsInChildren<AeroPart>(true))
                if (p.Joints != null && (p.name.StartsWith("cheek_") || p.name.StartsWith("sponson_") || p.name == "cockpit")) foreach (var j in p.Joints) { float f = p.name == "cockpit" ? 4f : 7f; j.breakForce *= f; j.breakTorque *= f; }

            // The rudders steer from inside the rear tower on the donor's light hinges; this much heavier tail needs stronger ones.
            foreach (var p in go.GetComponentsInChildren<AeroPart>(true))
                if (p.Joints != null && p.name.StartsWith("rudder_")) foreach (var j in p.Joints) { j.breakForce *= 8f; j.breakTorque *= 8f; }

            // 2. Turbofans either side of the rear tower.
            foreach (var side in new[] { -1, 1 })
            {
                var mount = Find(root, side < 0 ? "wing1_RL" : "wing1_RR").GetComponent<AeroPart>();
                var e = Graft(jet, "engine2", mount, side < 0 ? "jet_L" : "jet_R", new Vector3(side * 3.22f, 1.75f, -10.2f), ac, root);
                e.localScale = Vector3.one * 0.53f;
                var p = e.GetComponent<AeroPart>(); p.mass = 1350f; p.dragArea = 0.3f;
                p.Joints = new[] { Joint(mount, 500000f) };
                var tf = e.GetComponentInChildren<Turbofan>(true); tf.staticThrust = Plugin.JetThrust.Value;
            }

            // 3. Rotors, placed evenly around the balance point.
            float m = 0, mz = 0;
            foreach (var p in go.GetComponentsInChildren<AeroPart>(true))
            { var c = p.CenterOfMass != null ? p.CenterOfMass.position : p.transform.position; m += p.mass; mz += p.mass * root.InverseTransformPoint(c).z; }
            // The rotors go evenly around the balance point, and the towers are built for one place, so the front gearbox takes up the difference.
            const float Want = -0.2f; float com = mz / m; var box = Find(root, "gearbox_F").GetComponent<AeroPart>(); float bz = root.InverseTransformPoint(box.CenterOfMass != null ? box.CenterOfMass.position : box.transform.position).z;
            float ballast = (Want * m - mz) / (bz - Want); Plugin.Log.LogInfo($"Balance was z={com:0.00}; front gearbox {box.mass:0} kg gets {ballast:0} kg at z={bz:0.0}");
            if (ballast < -0.5f * box.mass || ballast > 9000f) throw new Exception("the hull cannot be balanced"); box.mass += ballast; m += ballast; com = Want;
            Plugin.Log.LogInfo($"Hull {m:0} kg, balance point z={com:0.00}");
            // Cargo weight sits midway between the rotors, so neither one runs out of power first.
            var load = Find(root, "floor").GetComponent<AeroPart>().CenterOfMass;
            if (load != null && load.name == "cargoMassCenter") { var q = root.InverseTransformPoint(load.position); Plugin.Log.LogInfo($"Cargo weight moved from z={q.z:0.00} to {com - 0.15f:0.00}"); load.position = root.TransformPoint(new Vector3(0, q.y, com - 0.15f)); }
            else throw new Exception("cargo weight point not found");
            foreach (var e in go.GetComponentsInChildren<TurbineEngine>(true)) e.maxPower *= 1.25f;
            var tr = go.GetComponentInChildren<Transmission>(true);
            var front = Rotor(heli, "hub_U", "rotor_F", Find(root, "gearbox_F").GetComponent<AeroPart>(), new Vector3(0, 2.4f + Stretch.Tall, com + 10.5f), ac, root, tr);
            var rear = Rotor(heli, "hub_L", "rotor_R", Find(root, "gearbox_R").GetComponent<AeroPart>(), new Vector3(0, 4.2f + Stretch.Tall, com - 10.5f), ac, root, tr);

            GoliathGear.Fit(root); Hull.Caps(root); Sounds.Fit(go); Systems.Damage(root); Systems.Fuel(root, Plugin.JetThrust.Value);

            // 4. Systems that pointed at the propellers.
            var dw = go.GetComponentInChildren<Downwash>(true);
            if (dw != null)
            {
                var old = R.Get<Array>(dw, "downwashSources"); var a = Array.CreateInstance(old.GetType().GetElementType(), 2); int i = 0;
                foreach (var r in new[] { front, rear })
                {
                    var s = old.GetValue(i); var cast = new GameObject("thrustDir").transform; cast.SetParent(r, false); cast.localRotation = Quaternion.Euler(-90, 0, 0);
                    R.Set(s, "thrustSourceObject", r.gameObject); R.Set(s, "castTransform", cast); R.Set(s, "maxThrust", 300000f); a.SetValue(s, i++);
                }
                R.Set(dw, "downwashSources", a); Wash.Fit(dw);
            }
            var ds = AccessTools.Field(typeof(Aircraft), "dopplerSounds");
            if (ds?.GetValue(ac) is List<AudioSource> dl) dl.RemoveAll(x => x == null);
            else if (ds?.GetValue(ac) is AudioSource[] da) ds.SetValue(ac, da.Where(x => x != null).ToArray());

            // 5. Controls: neutral thrust is 0.5 like on the UH-90, and its automatic thrust logic is reused.
            var filter = go.GetComponentInChildren<HeloControlsFilter>(true);
            R.Set(R.Get<object>(filter, "autoHover"), "customAxis1Position", 0.5f);
            R.Set(filter, "flightAssistName", "Auto Thrust"); R.Set(filter, "flightAssistDefault", false);   // the pilot has the jets, as on the UH-90
            var fbw = R.Get<object>(filter, "heloFlyByWire");
            R.Set(fbw, "directControlFactor", new Vector3(1.5f, 4f, 2.2f));
            R.Set(fbw, "pFactor", new Vector3(1.5f, 0.08f, 1.5f));
            R.Set(fbw, "maxAngularVel", new Vector3(0.8f, 0.5f, 1.2f));
            var chc = go.AddComponent<CompoundHeloController>();
            R.Set(chc, "aircraft", ac); R.Set(chc, "failsafeSources", new UnitPart[] { Find(root, "jet_L").GetComponent<UnitPart>(), Find(root, "jet_R").GetComponent<UnitPart>() });
            go.AddComponent<TandemController>();

            // 6. One big bay: 4.5 x 4.5 x 16 m and 40 t, or five infantry squads. The Tarantula's front and rear halves blocked the whole bay, so they go.
            var wmb = go.GetComponentInChildren<WeaponManager>(true); var was = wmb.hardpointSets; var kept = Enumerable.Range(0, was.Length).Where(i => !was[i].name.StartsWith("Cargo Bay") || was[i].name == "Cargo Bay").ToList();
            Halves = Enumerable.Range(0, was.Length).Except(kept).OrderByDescending(i => i).ToList(); if (Halves.Count != 2) throw new Exception("cargo bay halves not found");
            var sets = wmb.hardpointSets = kept.Select(i => was[i]).ToArray();
            foreach (var hs in sets) hs.precludingHardpointSets = (hs.precludingHardpointSets ?? new List<byte>()).Where(b => kept.Contains(b)).Select(b => (byte)kept.IndexOf(b)).ToList();
            foreach (var hs in sets)
            {
                if (!hs.name.StartsWith("Cargo Bay")) continue;
                const float z = -0.11f;
                hs.massLimit = 40000f; hs.dimensions = new Vector3(4.5f, 4.5f, 16f);
                foreach (var hp in hs.hardpoints)
                {
                    var q = root.InverseTransformPoint(hp.transform.position); Plugin.Log.LogInfo($"{hs.name}: mount {hp.transform.name} moved from z={q.z:0.00} to {z:0.00}");
                    hp.transform.position = root.TransformPoint(new Vector3(q.x, q.y, z));
                }
            }
            var bay = sets.First(h => h.name == "Cargo Bay");
            bay.weaponOptions = new List<WeaponMount>(bay.weaponOptions) { Troops(enc) };

            // This body has no side gun door or floor launcher opening, so those choices go.
            foreach (var hs in sets) if (hs.name.StartsWith("Cargo Bay")) hs.weaponOptions = hs.weaponOptions.Where(o => o == null || o.Cargo || o.Troops).ToList();
            Pylons(go, root, enc);

            // Forget links to parts that were removed (paint and damage effects use these lists).
            foreach (var p in go.GetComponentsInChildren<UnitPart>(true))
                if (AccessTools.Field(typeof(UnitPart), "damageMaterial").GetValue(p) is DamageMaterial dm && dm.renderers != null) dm.renderers.RemoveAll(x => x == null);
            // Vehicles that are normally too heavy for the sling.
            HeavyLoads.Defs = enc.vehicles.Where(v => v != null && v.unitPrefab != null && !v.CanSlingLoad && v.unitPrefab.GetComponent<Unit>().GetPrefabMass() is float w && w > 20000f && w < 46000f).ToList();
            Plugin.Log.LogInfo("Extra sling loads: " + string.Join(", ", HeavyLoads.Defs.Select(v => $"{v.unitName} {v.unitPrefab.GetComponent<Unit>().GetPrefabMass():0} kg")));

            // 7. Its own entry in the game's list.
            var id = go.GetComponent<Mirage.NetworkIdentity>(); id.PrefabHash = 0x48565931;
            var d = UnityEngine.Object.Instantiate(HullDef); d.name = "HeavyLiftTandem1";
            d.jsonKey = "HeavyLiftTandem1"; d.WorkshopTag = ""; d.RichPresenceOverride = "VL-85 Goliath";
            d.unitName = "VL-85 Goliath"; d.code = "VL-85";  d.value = 200f; d.radarSize = 8f; d.visibleRange = 6500f; d.width = 30f; d.length = 52f; d.height = 9.5f; d.unitPrefab = go;
            d.description = "A heavy tandem-rotor transport helicopter with two turbofans, a wide ramp, heavy sling hook and custom flight computer.\n\nThis is a test variant.";
            d.aircraftParameters = UnityEngine.Object.Instantiate(HullDef.aircraftParameters); d.aircraftParameters.aircraftName = d.unitName; d.aircraftParameters.rankRequired = 3;   // the Tarantula is 2, the Mercator 4
            Liveries.Add(d.aircraftParameters);
            Systems.Instruments(d.aircraftParameters, D("UtilityHelo1").aircraftParameters, root, holder.transform);
            d.aircraftInfo = new AircraftInfo { emptyWeight = 0, maxSpeed = 480, stallSpeed = 0, maneuverability = 2, maxWeight = 80000 };
            foreach (var l in d.aircraftParameters.StandardLoadouts) Pad(l.loadout); Pad(d.aircraftParameters.DefaultPlayerLoadout);
            ((Unit)ac).definition = d;
            d.aircraftInfo.emptyWeight = go.GetComponentsInChildren<UnitPart>(true).Sum(p => p.mass);
            d.mapIcon = Systems.Icon; Def = d;
            Plugin.Log.LogInfo($"Built {d.unitName}: {d.aircraftInfo.emptyWeight:0} kg empty.");
        }

        static void Pad(NuclearOption.SavedMission.Loadout l) { if (l == null || l.mounts == null) return; foreach (int i in Halves) if (i < l.mounts.Count) l.mounts.RemoveAt(i); while (l.mounts.Count < Sets) l.mounts.Add(NuclearOption.SavedMission.Loadout.Mount.Empty); }
        static int Sets; static List<int> Halves = new List<int>();

        // Four equipment spots: inner pair for pods, outer pair for short-range missiles.
        static void Pylons(GameObject go, Transform root, Encyclopedia enc)
        {
            var wm = go.GetComponentInChildren<WeaponManager>(true); var sets = wm.hardpointSets.ToList();
            WeaponMount M(string key) => enc.weaponMounts.FirstOrDefault(m => m != null && m.jsonKey == key) ?? throw new Exception("equipment not found: " + key);
            List<WeaponMount> L(params string[] k) => new WeaponMount[] { null }.Concat(k.Select(M)).ToList();
            foreach (var side in new[] { "Left", "Right" })
            {
                float g = side == "Left" ? -1 : 1; var part = Find(root, "wing1_F" + side[0]).GetComponent<UnitPart>();
                var inner = sets.First(h => h.name == side + " Sponson Pylon"); inner.name = side + " Inner Pylon"; inner.SymmetryName = "Inner Pylons"; inner.weaponOptions = L("ECMPod1", "Gunpod_25mm_flex", "IRMS1_double");
                var hp = inner.hardpoints[0]; hp.part = part;
                var at = new GameObject("outerPylonMount_" + side[0]).transform; at.SetParent(part.transform, false); at.position = root.TransformPoint(new Vector3(g * 6.05f, -2.1f, 1.9f)); at.rotation = hp.transform.rotation;
                var o = new Hardpoint { transform = at, part = part, bayDoors = new BayDoor[0], BuiltInWeapons = new Weapon[0], BuiltInTurrets = new Turret[0], HardpointIndex = -1 };
                R.Set(o, "pylonOptions", Array.CreateInstance(AccessTools.Field(typeof(Hardpoint), "pylonOptions").FieldType.GetElementType(), 0));
                o.Pylon = hp.Pylon;
                sets.Add(new HardpointSet { name = side + " Outer Pylon", precludingHardpointSets = new List<byte>(), SymmetryWithPrev = g > 0, SymmetryName = "Outer Pylons", weaponOptions = L("IRMS1_double", "AAM3_double"), hardpoints = new List<Hardpoint> { o } });
            }
            wm.hardpointSets = sets.ToArray(); Sets = sets.Count;
            Plugin.Log.LogInfo("Equipment spots: " + string.Join("; ", sets.Select(x => $"{x.name} ({string.Join(", ", x.weaponOptions.Select(q => q == null ? "empty" : q.mountName))})")));
        }

        // Five of the Ibis's infantry squads, seated along the bay.
        static WeaponMount Troops(Encyclopedia enc)
        {
            const string key = "Troopsx40_HeavyLift";
            var have = enc.weaponMounts.FirstOrDefault(m => m != null && m.jsonKey == key); if (have != null) return have;
            var src = enc.weaponMounts.FirstOrDefault(m => m != null && m.jsonKey == "Troopsx8_UtilityHelo1_R") ?? throw new Exception("infantry squad not found");
            var g = new GameObject(key); g.transform.SetParent(holder.transform, false);
            for (int i = 0; i < 5; i++) { var q = UnityEngine.Object.Instantiate(src.prefab, g.transform, false); q.name = "squad" + (i + 1); q.transform.localPosition = new Vector3(0, 0, 5.6f - 2.8f * i); }
            var w = UnityEngine.Object.Instantiate(src); w.name = w.jsonKey = key; w.mountName = "Infantry x40 (5 squads)"; w.prefab = g; w.emptyCost = src.emptyCost * 5f;
            enc.weaponMounts.Add(w); return w;
        }

        static PartJoint Joint(UnitPart to, float strength, int iterations = 6) =>
            new PartJoint { connectedPart = to, breakForce = strength, breakTorque = strength, solverIterations = iterations };

        static Transform Rotor(Transform heli, string src, string name, AeroPart mount, Vector3 pos, Aircraft ac, Transform root, Transmission tr)
        {
            var hub = Graft(heli, src, mount, name, pos, ac, root);
            hub.localRotation = Quaternion.identity;
            foreach (var x in hub.Cast<Transform>().Where(c => c.name == "hub_U" || c.name == "cowl").ToList()) UnityEngine.Object.DestroyImmediate(x.gameObject);
            var part = hub.GetComponent<AeroPart>(); part.mass = 1200f; part.Joints = new[] { Joint(mount, 5000000f, 18) };
            var rs = hub.GetComponent<RotorShaft>(); var vis = R.Get<Transform>(rs, "hubRotator");
            var h = vis.Find("hinge3");
            foreach (var n in new[] { "hinge1", "hinge2" }) UnityEngine.Object.DestroyImmediate(vis.Find(n).gameObject);
            var blades = new List<SwashRotor>();
            for (int i = 0; i < Blades; i++)
            {
                var b = i == 0 ? h : UnityEngine.Object.Instantiate(h.gameObject, vis, false).transform;
                b.name = "hinge" + (i + 1);
                var dir = Quaternion.Euler(0, 360f / Blades * i, 0) * Vector3.forward;
                b.localPosition = dir * 1.078f; b.localRotation = Quaternion.LookRotation(dir, Vector3.up);
                blades.Add(b.GetComponentInChildren<SwashRotor>(true));
            }
            foreach (var s in blades)
            {
                foreach (var c in s.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c);
                s.transform.Find("segment1").localScale = new Vector3(1.75f, 1.8f, BladeLength / 6.9f);
            }
            float each = Plugin.LiftNumber.Value * 4f / Blades, k = each / 0.03f;      // the setting is for four wide blades; six narrower ones share the same work
            void S(string f, object v) => R.Set(rs, f, v);
            S("transmission", tr); S("rotors", blades.ToArray()); S("rotorHinges", Array.CreateInstance(AccessTools.Field(typeof(RotorShaft), "rotorHinges").FieldType.GetElementType(), 0));
            S("bladeLength", BladeLength); S("bladeMass", 330f); S("flapSpringUp", 1060000f); S("flapSpringDown", 1060000f); S("flapDamp", 137000f);
            S("liftNumber", each); S("dragBase", 0.003f * k * 0.8f); S("dragExponent", 0.4f * k * 0.8f);
            S("yawCollective", 0f); S("collectiveMin", -0.1f - TandemController.Reach); S("torqueLimit", 1600000f); S("shaftFriction", 8000f); S("nominalPower", 11800000f); S("nominalRPM", RPM); S("debug", false);
            S("pitch", 0.75f);
            return hub;
        }

        // Copies a part tree from another aircraft and re-points its links at ours.
        static Transform Graft(Transform donor, string part, AeroPart mount, string name, Vector3 posInRoot, Aircraft ac, Transform root)
        {
            var t = UnityEngine.Object.Instantiate(Find(donor, part).gameObject, mount.transform, false).transform;
            t.name = name; t.position = root.TransformPoint(posInRoot); t.rotation = root.rotation;
            foreach (var x in t.GetComponentsInChildren<Renderer>(true)) if (x.name.Contains("LOD")) x.enabled = false;   // far-away shapes; their switch stayed on the donor
            foreach (var c in t.GetComponentsInChildren<MonoBehaviour>(true)) if (c != null) Remap(c, c.GetType(), donor, ac, mount, 0);
            return t;
        }

        static void Remap(object o, Type type, Transform donor, Aircraft ac, AeroPart mount, int depth)
        {
            for (var t = type; t != null && t != typeof(MonoBehaviour) && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var v = f.GetValue(o); if (v == null) continue;
                    if (v is UnityEngine.Object u) { if (Map(u, donor, ac, mount, out var n)) f.SetValue(o, n); }
                    else if (v is IList l && !(v is string))
                        for (int i = 0; i < l.Count; i++)
                        {
                            if (l[i] is UnityEngine.Object lu) { if (Map(lu, donor, ac, mount, out var n)) l[i] = n; }
                            else if (l[i] != null && Ours(l[i].GetType()) && depth < 4) { var b = l[i]; Remap(b, b.GetType(), donor, ac, mount, depth + 1); if (b.GetType().IsValueType) l[i] = b; }
                        }
                    else if (Ours(v.GetType()) && depth < 4) { Remap(v, v.GetType(), donor, ac, mount, depth + 1); if (v.GetType().IsValueType) f.SetValue(o, v); }
                }
        }
        static bool Ours(Type t) => t.Assembly == typeof(Aircraft).Assembly && !t.IsEnum && !t.IsPrimitive;
        static bool Map(UnityEngine.Object u, Transform donor, Aircraft ac, AeroPart mount, out UnityEngine.Object n)
        {
            n = null; if (u == null) return false;
            var tr = u is Component c ? c.transform : u is GameObject g ? g.transform : null;
            if (tr == null || !tr.IsChildOf(donor)) return false;
            if (u is Aircraft) n = ac;
            else if (u is Rigidbody) n = ac.GetComponent<Rigidbody>();
            else if (u is UnitPart) n = mount;
            else if (u is Transmission) n = ac.GetComponentInChildren<Transmission>(true);
            else Plugin.Log.LogInfo($"Dropped link to donor part {u.name} ({u.GetType().Name})");
            return true;
        }
    }

    // The heaviest vehicles can only be hooked while you are flying this aircraft; the setting is put back afterwards.
    static class HeavyLoads
    {
        public static List<VehicleDefinition> Defs = new List<VehicleDefinition>();
        public static void Allow(bool on) { foreach (var d in Defs) if (d != null) d.CanSlingLoad = on; }
    }

    // Turns the pilot's inputs into separate commands for the front rotor, rear rotor and jets.
    [DefaultExecutionOrder(-50)]
    public class TandemController : MonoBehaviour, IWingAngleGauge
    {
        public Aircraft ac; public RotorShaft front, rear; public Turbofan[] jets;
        readonly ControlInputs f = new ControlInputs(), r = new ControlInputs(), j = new ControlInputs();
        public bool ReverseHeld { get; private set; }
        ControlInputs input; float auto, revSafe = 1f, push2, nextWeigh, tonnes = 40000f;
        AeroPart fp, rp; bool roped; float nextLook; int looks;
        void Awake()
        {
            ac = GetComponent<Aircraft>();
            foreach (var s in GetComponentsInChildren<RotorShaft>(true)) if (s.name == "rotor_F") front = s; else rear = s;
            jets = GetComponentsInChildren<Turbofan>(true);
        }
        void Start()
        {
            fp = front.GetComponent<AeroPart>(); rp = rear.GetComponent<AeroPart>();
            input = ac.GetInputs(); j.customAxis1 = 1f;
            if (input.customAxis1 == 0f || input.customAxis1 == 1f) input.customAxis1 = 0.5f;
            R.Set(front, "inputs", f); R.Set(rear, "inputs", r);
            foreach (var t in jets) R.Set(t, "controlInputs", j);
            ours[ac] = this; if (ac.Player != null) { flown = true; HeavyLoads.Allow(true); }
        }
        bool flown;
        // Stability system: with the stick centred it rolls level, keeps its heading and stops the nose drifting. Any stick movement overrides it.
        static readonly Dictionary<Aircraft, TandemController> ours = new Dictionary<Aircraft, TandemController>(); static readonly AccessTools.FieldRef<ControlsFilter, Aircraft> whose = AccessTools.FieldRefAccess<ControlsFilter, Aircraft>("aircraft");
        float heading, nose, calm; bool holdHeading, holdNose; public bool Steadying { get; private set; }
        public static void Steady(HeloControlsFilter __instance, ControlInputs inputs)
        {
            var a = whose(__instance); if (a == null || !ours.TryGetValue(a, out var t) || t == null || a.Player == null || !a.LocalSim || a.disabled) return; t.Heft(inputs, __instance); t.Settle(inputs, __instance);
            t.rollWant = -inputs.roll * 1.2f; t.wantAt = R.Get<bool>(R.Get<object>(__instance, "autoHover"), "Active") ? -9f : Time.time;
        }
        static float Deg(float x) => x > 180f ? x - 360f : x;
        void Settle(ControlInputs c, HeloControlsFilter filter)
        {
            var e = transform.eulerAngles; float down = Deg(e.x), bank = Deg(e.z); bool hover = R.Get<bool>(R.Get<object>(filter, "autoHover"), "Active");
            if (hover || ac.radarAlt < 1.5f) { holdHeading = holdNose = Steadying = false; calm = 0; return; }
            // Hands off, it stays exactly as you left it: nose, bank and all. Nothing levels it for you. This only stops the slow drift that would follow.
            const float free = 0.04f; Steadying = Mathf.Abs(c.pitch) < free && Mathf.Abs(c.roll) < free && Mathf.Abs(c.yaw) < free; var spin = transform.InverseTransformDirection(ac.rb.angularVelocity);
            if (!Steadying) { calm = 0f; holdNose = holdHeading = false; return; }
            // It takes note of where you left it only once it has stopped moving, and until the help is fully in it keeps following, so there is never a tug back.
            bool still = Mathf.Abs(spin.x) < 0.03f && Mathf.Abs(spin.y) < 0.05f && Mathf.Abs(spin.z) < 0.03f; calm = calm >= 1f || still ? Mathf.MoveTowards(calm, 1f, Time.fixedDeltaTime) : 0f;
            if (calm < 1f || Mathf.Abs(bank) > 45f || Mathf.Abs(down) > 75f) { nose = down; tilt = bank; heading = e.y; push = 0f; return; }
            push = Mathf.MoveTowards(push, Plugin.Steadiness.Value, Time.fixedDeltaTime * 0.5f); holdNose = Mathf.Abs(tilt) < 30f; holdHeading = Mathf.Abs(tilt) < 2f;
            if (holdNose) c.pitch = Mathf.Clamp((nose - down) * 0.02f, -0.12f, 0.12f) * push;
            c.roll = Mathf.Clamp((bank - tilt) * 0.02f, -0.12f, 0.12f) * push;
            if (holdHeading) c.yaw = Mathf.Clamp(Mathf.DeltaAngle(e.y, heading) * 0.02f, -0.12f, 0.12f) * push;
        }
        float tilt, push;
        // Auto Thrust: the jets come in only on a clear nose-down push and go out again as soon as the pilot slows down.
        // Below 215 km/h it is a helicopter: jets only while the nose is held well down. Above that they hold the cruise until the nose comes up.
        static readonly FieldInfo ModeOf = AccessTools.Field(typeof(CompoundHeloController), "thrustMode"), TargetOf = AccessTools.Field(typeof(CompoundHeloController), "inputTarget"); static readonly AccessTools.FieldRef<CompoundHeloController, Aircraft> Craft = AccessTools.FieldRefAccess<CompoundHeloController, Aircraft>("aircraft");
        static readonly MethodInfo SetMode = AccessTools.Method(typeof(CompoundHeloController), "UpdateThrustMode"); float asked, eased;
        public static bool AutoThrust(CompoundHeloController __instance)
        {
            var a = Craft(__instance); if (a == null || !ours.TryGetValue(a, out var t) || t == null || t.input == null) return true;
            const int Forward = 0, Reverse = 1, Neutral = 2, Failsafe = 3; int now = Convert.ToInt32(ModeOf.GetValue(__instance)), next = now; if (now > Failsafe) return true;
            float down = Vector3.Angle(t.transform.forward, Vector3.up) - 90f, v = a.speed, dt = Time.fixedDeltaTime; bool cruise = v > 60f;
            if (now != Failsafe)
            {
                t.asked = down > 7f && t.input.throttle > 0.25f && v > 35f ? t.asked + dt : 0f;
                t.eased = (cruise ? down < -3f : down < 3f) || t.input.throttle < 0.1f && down < 3f ? t.eased + dt : 0f;
                if (now == Forward) { if (v < 33f || t.eased > 0.6f) next = Neutral; }
                else if (now == Reverse) { if (v < 35f || down > -2f || t.input.throttle > 0.3f) next = Neutral; }
                else if (t.asked > 1f) next = Forward;
                else if (v > 38f && down < -5f && t.input.throttle < 0.25f) next = Reverse;
                if (next != now) { t.asked = t.eased = 0f; SetMode.Invoke(__instance, new[] { Enum.ToObject(ModeOf.FieldType, next) }); }
            }
            t.input.customAxis1 += Mathf.Clamp((float)TargetOf.GetValue(__instance) - t.input.customAxis1, -0.5f * dt, 0.3f * dt); return false;
        }
        // With the jets idling, two stopped engines and two huge rotor discs hold it back. Nothing is taken from it under power or with the nose down to go faster.
        UnitPart hull; float coast; Vector3 middle;
        void Coast(float forward, float reverse)
        {
            if (hull is null) hull = ac.partLookup.FirstOrDefault(p => p != null && p.name.StartsWith("HeavyLiftTandem1")); if (hull == null || hull.rb == null || !ac.LocalSim || tonnes <= 0f || middle == Vector3.zero) return;
            float down = Vector3.Angle(transform.forward, Vector3.up) - 90f, want = forward > 0.05f || reverse > 0f || ac.radarAlt < 3f ? 0f : Mathf.InverseLerp(7f, 2f, down); coast = Mathf.MoveTowards(coast, want, Time.fixedDeltaTime * 0.5f); if (coast <= 0f) return;
            var air = ac.rb.linearVelocity; float along = Vector3.Dot(air, transform.forward); if (along < 5f) return;
            hull.rb.AddForceAtPosition(-transform.forward * coast * Mathf.Min(0.5f * 1.225f * ac.airDensity / 1.225f * along * along * 17f, tonnes * 9.81f * 0.10f), transform.TransformPoint(middle));
        }
        // In fast flight the rotors turn slower, so the blades swinging forward stay below the speed of sound; the jets do the pushing. Every player's copy works this out from the speed alone.
        static readonly FieldInfo Working = AccessTools.Field(typeof(RotorShaft), "angularSpeedNominal"); public float Turning { get; private set; } = 1f; public static float SlowTo = 0.82f;
        void SlowRotors(float ahead)
        {
            Turning = Mathf.MoveTowards(Turning, Mathf.Lerp(1f, SlowTo, Mathf.InverseLerp(95f, 122f, ahead)), Time.fixedDeltaTime * 0.03f);
            foreach (var s in new[] { front, rear }) if (s != null) Working.SetValue(s, Builder.RPM * 0.10472f * Turning);
        }
        // Past about 430 km/h the blades swinging forward near the speed of sound, and their drag climbs steeply. This is what sets the top speed, about 480 km/h.
        void TipDrag()
        {
            if (hull is null) hull = ac.partLookup.FirstOrDefault(p => p != null && p.name.StartsWith("HeavyLiftTandem1")); if (hull == null || hull.rb == null || !ac.LocalSim || tonnes <= 0f || middle == Vector3.zero) return;
            var air = ac.rb.linearVelocity; float over = Vector3.Dot(air, transform.forward) - 120f; if (over <= 0f) return;
            float turning = Mathf.Clamp01((front.GetRPMRatio() + rear.GetRPMRatio()) * 0.5f);
            hull.rb.AddForceAtPosition(-transform.forward * Mathf.Min(164f * over * over * turning * ac.airDensity / LevelInfo.GetAirDensity(0f), tonnes * 9.81f * 0.6f), transform.TransformPoint(middle));
        }
        // The pylons and rear engine mounts are the Tarantula's wings underneath: 52 square metres that held up more than half the weight with the lever right down, so it glided
        // like an aeroplane. They still steady the nose, but their lift is taken away again: a helicopter is carried by its rotors.
        public static bool WingsLift = false; public float WingLift { get; private set; } AeroPart[] wings; Airfoil[] foils; static readonly FieldInfo FoilOf = AccessTools.Field(typeof(AeroPart), "airfoil"), Works = AccessTools.Field(typeof(AeroPart), "wingEffectiveness");
        void NoWings(float tail)
        {
            if (!ac.LocalSim || tonnes <= 0f || middle == Vector3.zero || hull == null || hull.rb == null) return;
            if (wings == null) { foils = (((Unit)ac).definition as AircraftDefinition).aircraftParameters.airfoils; wings = ac.partLookup.OfType<AeroPart>().Where(p => p != null && p.name.StartsWith("wing1_") && p.WingArea > 0f && (int)FoilOf.GetValue(p) >= 0).ToArray(); }
            float sum = tail;
            foreach (var w in wings)
            {
                if (w == null || w.rb == null || w.IsDetached() || w.LiftNormal == null) continue; var v = w.rb.linearVelocity; if (v.sqrMagnitude < 25f) continue;
                var n = w.LiftNormal; var l = n.InverseTransformDirection(v); float c = foils[(int)FoilOf.GetValue(w)].liftCoef.Evaluate(Mathf.Atan2(l.y, l.z));
                sum += Vector3.Dot(-Vector3.Cross(v, n.right).normalized * (c * ac.airDensity * v.sqrMagnitude * 0.5f * w.WingArea * (float)Works.GetValue(w)), transform.up);
            }
            WingLift = sum;
            if (!WingsLift) hull.rb.AddForceAtPosition(-transform.up * sum, transform.TransformPoint(middle));
        }
        // Coming straight down into the rotors' own air. It starts when the sink passes about half the speed at which the rotors push air down, which grows with weight.
        // Once caught, more lever only stirs the air harder: lift alone does not get the aircraft out, flying forward does. The rotors also shake when they work near their limits.
        float caught, stirred;
        void OwnAir(float load, Vector3 flow)
        {
            if (!ac.LocalSim || tonnes <= 0f) return; float thin = Mathf.Max(0.4f, 1.225f * ac.airDensity / LevelInfo.GetAirDensity(0f)), down = Mathf.Sqrt(Mathf.Max(tonnes, 30000f) * 9.81f * 0.5f / (2f * thin * 707f)), dt = Time.fixedDeltaTime;
            float across = new Vector2(flow.x, flow.z).magnitude, trap = Mathf.InverseLerp(0.5f, 0.75f, -flow.y / down) * (1f - Mathf.InverseLerp(0.5f, 1f, across / down)) * Mathf.InverseLerp(5f, 15f, ac.radarAlt);
            caught = Mathf.MoveTowards(caught, trap, dt * (trap > caught ? 0.5f : 0.7f));
            float past = Mathf.InverseLerp(1.2f, 1.5f, -flow.y / down);      // falling faster than this it drops out of the bottom of the stirred air, so the sink levels off
            stirred = caught > 0.2f ? Mathf.Clamp(stirred + (load - Mathf.Lerp(0.93f, 1.15f, past)) * caught * 3f * dt, 0f, 4f) : Mathf.MoveTowards(stirred, 0f, dt * 3f);
            foreach (var s in new[] { front, rear }) if (s != null) { RingNow.SetValue(s, caught); RingPower.SetValue(s, down * (0.4f + stirred + (s == front ? 0.1f : -0.1f) * Mathf.Sin(Time.time * 4.1f))); }
            float slow = Mathf.InverseLerp(4f, 9f, flow.z) * (1f - Mathf.InverseLerp(14f, 22f, flow.z)) * 0.003f, hard = Mathf.InverseLerp(1.9f, 2.8f, load) * 0.006f, fast = Mathf.InverseLerp(125f, 140f, flow.z) * 0.003f;
            float shake = ac.radarAlt > 3f ? Mathf.Max(slow, hard, fast) + caught * 0.01f : 0f; if (shake > 0.0005f) ac.ShakeAircraft(shake, 0f);
        }
        static readonly FieldInfo RingNow = AccessTools.Field(typeof(RotorShaft), "VRSSmoothed"), RingPower = AccessTools.Field(typeof(RotorShaft), "VRSStrength");
        // Weight on the controls: the stick asks for calmer turns than on a small helicopter, and the aircraft takes a moment to start and to stop them.
        Vector3 heft;
        void Heft(ControlInputs c, HeloControlsFilter filter)
        {
            if (R.Get<bool>(R.Get<object>(filter, "autoHover"), "Active")) { heft = Vector3.zero; return; }
            float dt = Time.fixedDeltaTime; float Ease(float have, float want) => Mathf.MoveTowards(have, want, dt * (Mathf.Abs(want) > Mathf.Abs(have) ? 0.45f : 1.1f));
            heft = new Vector3(Ease(heft.x, c.pitch * 0.70f), Ease(heft.y, c.yaw * 0.80f), Ease(heft.z, c.roll * 0.52f)); c.pitch = heft.x; c.yaw = heft.y; c.roll = heft.z;
        }
        // Two big rotors on tall masts keep rolling once started, and at speed a bank pushes them further over than the blades can answer.
        // This works against any roll the pilot did not ask for, through the stub wings, and leaves the bank where the stick left it.
        float rollWant, wantAt = -9f, rollHold, rollMass; UnitPart wl, wr;
        void SteadyRoll()
        {
            if (wl == null || wr == null) { if (wl is null) foreach (var p in ac.partLookup) if (p != null) { if (p.name == "wing1_FL") wl = p; else if (p.name == "wing1_FR") wr = p; } if (wl == null || wr == null) return; }
            if (!ac.LocalSim || Time.time - wantAt > 0.1f || ac.radarAlt < 2f || rollMass <= 0f || wl.rb == null || wr.rb == null || wl.IsDetached() || wr.IsDetached()) { rollHold = 0f; return; }
            const float most = 2.5f; float off = transform.InverseTransformDirection(ac.rb.angularVelocity).z - rollWant, ask = -3f * off + rollHold;
            if (Mathf.Abs(ask) < most || rollHold * off > 0f) rollHold = Mathf.Clamp(rollHold - 6f * off * Time.fixedDeltaTime, -most, most);
            float span = Mathf.Max(4f, Vector3.Distance(wl.transform.position, wr.transform.position)), push = Mathf.Clamp(Mathf.Clamp(ask, -most, most) * rollMass / span, -120000f, 120000f) * Mathf.InverseLerp(2f, 6f, ac.radarAlt);
            wr.rb.AddForceAtPosition(transform.up * push, wr.transform.position); wl.rb.AddForceAtPosition(-transform.up * push, wl.transform.position);
        }
        // The lever: gentler when the aircraft is light, quicker to stop a climb or a sink, and with a lower bottom end at speed so it can come down without diving.
        public const float Reach = 0.14f; float gain = 0.85f, lagging, below, slowLever;
        float Lever(float lever, float load, float ahead)
        {
            gain = Mathf.MoveTowards(gain, Mathf.Lerp(0.85f, 1f, Mathf.InverseLerp(40000f, 70000f, tonnes)), Time.fixedDeltaTime * 0.15f); slowLever = ac.radarAlt < 3f ? lever : Mathf.MoveTowards(slowLever, lever, Time.fixedDeltaTime * 0.6f); lever = slowLever;      // the big blades change their bite over a second or so
            float want = lever * Mathf.Lerp(gain, 1f, Mathf.InverseLerp(0.6f, 1f, lever)), air = Mathf.InverseLerp(3f, 8f, ac.radarAlt);
            lagging += (want - lagging) * Time.fixedDeltaTime; float lead = Mathf.Clamp(want - lagging, -0.15f, 0.15f) * air;
            float down = Reach * Mathf.InverseLerp(20f, 60f, ahead) * Mathf.InverseLerp(3f, 15f, ac.radarAlt) * Mathf.InverseLerp(0.1f, 0.6f, load) * (1f - Mathf.Clamp01(lever / 0.3f));
            below = Mathf.MoveTowards(below, down, Time.fixedDeltaTime * 0.3f); 
            // Air coming down through the discs in a climb takes lift away, so a climb dies out unless the pilot keeps asking for it. Sinking and full lever are left alone.
            float rising = 0.006f * Mathf.Clamp(ac.rb.linearVelocity.y, 0f, 20f) * air * (1f - Mathf.InverseLerp(0.6f, 0.95f, lever)); return want + lead - below - rising;
        }
        // Big blades take their time: about 25 seconds to full speed, no lift before that, and the load comes onto the rotors gradually.
        static readonly FieldInfo Progress = AccessTools.Field(typeof(RotorShaft), "startupProgress"); readonly float[] wound = new float[2]; float raised = -1f, relief; bool starting;
        float StartUp(float want)
        {
            starting = false;
            for (int i = 0; i < 2; i++)
            {
                var s = i == 0 ? front : rear; if (s == null) continue; float p = (float)Progress.GetValue(s); if (p >= 1f) { wound[i] = 1f; continue; }
                if (p < wound[i]) wound[i] = p;
                if (s.GetRPMRatio() < 0.95f) { p = Mathf.Min(p, wound[i] + 0.006f * Time.fixedDeltaTime); Progress.SetValue(s, p); }
                wound[i] = p; if (ac.radarAlt < 3f) starting = true;
            }
            if (starting) { raised = 0f; return 0f; }
            if (raised < 0f) raised = want;
            raised = want > raised && ac.radarAlt < 3f ? Mathf.MoveTowards(raised, want, Time.fixedDeltaTime * 0.2f) : want; return raised;
        }
        static readonly FieldInfo Spin = AccessTools.Field(typeof(RotorShaft), "angularSpeed"); float guard, rearing;
        public static bool IsOurs(Aircraft a) => ours.ContainsKey(a);
        void OnDestroy() { ours.Remove(ac); if (flown) HeavyLoads.Allow(false); }
        void FixedUpdate()
        {
            if (input == null) return;
            // A 40 t load needs a stronger rope than the standard one. Only this aircraft's own hook is changed.
            if (!roped && Time.time > nextLook)
            {
                nextLook = Time.time + 2f; looks++;
                foreach (var h in FindObjectsByType<SlingloadHook>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (h.attachedUnit == ac) { R.Set(h, "breakForce", R.Get<float>(h, "breakForce") * 2f); roped = true; }
                if (looks > 5) roped = true;
            }
            // Rotor governor: air rushing up through the blades in a hard pull must not spin them far past their working speed.
            foreach (var s in new[] { front, rear }) if (s != null && s.GetRPMRatio() > 1.06f) { float w = (float)Spin.GetValue(s), top = w / s.GetRPMRatio() * 1.06f; Spin.SetValue(s, Mathf.Lerp(w, top, Time.fixedDeltaTime * 12f)); }
            // Pull limit: the stick's nose-up half fades out as the load nears 3.5 g or the belly turns into the wind, and past that the nose is eased down.
            float stick = input.pitch, load = (front.GetThrust() + rear.GetThrust()) / (Mathf.Max(tonnes, 20000f) * 9.81f); var flow = transform.InverseTransformDirection(ac.rb.linearVelocity);
            if (ac.radarAlt > 3f && flow.z > 25f)
            {
                float belly = Mathf.Atan2(-flow.y, flow.z) * Mathf.Rad2Deg, risk = Mathf.Max(Mathf.InverseLerp(2.2f, 3.5f, load), Mathf.InverseLerp(12f, 25f, belly));
                guard = Mathf.MoveTowards(guard, risk, Time.fixedDeltaTime * (risk > guard ? 6f : 1.5f));
            }
            else guard = Mathf.MoveTowards(guard, 0f, Time.fixedDeltaTime * 1.5f);
            if (stick < 0f) stick *= 1f - guard; stick = Mathf.Min(1f, stick + Mathf.InverseLerp(0.6f, 1f, guard) * 0.4f);
            // At speed a fast nose-up swing is damped, so a hard pull builds up instead of snapping.
            float swing = -transform.InverseTransformDirection(ac.rb.angularVelocity).x; if (flow.z > 40f && swing > 0.2f) stick = Mathf.Min(1f, stick + Mathf.Clamp((swing - 0.2f) * 2.5f, 0f, 0.8f) * Mathf.InverseLerp(40f, 90f, flow.z));
            OwnAir(load, flow); SlowRotors(flow.z);
            float d = Plugin.PitchMix.Value * stick, y = Plugin.YawMix.Value * input.yaw;
            // Above about 2 g of rotor lift the blades are eased off, as the pilot of a 40 tonne helicopter would.
            float pull = (front.GetThrust() + rear.GetThrust()) / (Mathf.Max(tonnes, 20000f) * 9.81f), over = Mathf.Clamp01((pull - 2.0f) / 1.8f) * 0.9f; relief = Mathf.MoveTowards(relief, over, Time.fixedDeltaTime * (over > relief ? 5f : 0.8f));
            SteadyRoll(); float lift = Lever(StartUp(input.throttle), load, flow.z) - relief, cf = lift - d, cr = lift + d; if (starting) { cf = cr = 0f; }
            // At speed near full lift one rotor is already at its stop and can't help hold the nose, so the other one eases off instead. Without this a heavy load reared up and went over backwards.
            float quick = Mathf.InverseLerp(25f, 60f, flow.z), spareR = Mathf.Max(cr - 1.1f, 0f) * quick, spareF = Mathf.Max(cf - 1.1f, 0f) * quick; cf -= spareR; cr -= spareF;
            // The nose coming up by itself, with the stick left alone or held forward: both rotors ease off until it stops.
            rearing = Mathf.MoveTowards(rearing, input.pitch > -0.05f ? Mathf.Clamp((swing - 0.08f) * 2.5f, 0f, 0.7f) * quick : 0f, Time.fixedDeltaTime * 3f); cf -= rearing; cr -= rearing * 0.4f;
            float tailUp = 0f;
            if (Plugin.TailArea.Value > 0f)
            {
                // Fast flight needs so little rotor pitch that one rotor soon hits its stop. What it can't give, the other one takes over.
                float lf = Mathf.Min(cf + below, 0f), lr = Mathf.Min(cr + below, 0f); cf -= lr; cr -= lf;
                // The rear tower and its fins act as a tail: any swing of the nose meets a push back that grows with speed.
                if (ac.LocalSim && rp != null && rp.rb != null && !rp.IsDetached())
                {
                    var at = rear.transform.position; var air = transform.InverseTransformDirection(rp.rb.GetPointVelocity(at)); float q = 0.5f * 1.2f * ac.airDensity * (air.y * air.y + air.z * air.z);
                    if (air.z > 15f) { tailUp = q * Plugin.TailArea.Value * 4f * Mathf.Clamp(Mathf.Atan2(-air.y, air.z), -0.25f, 0.25f); rp.rb.AddForceAtPosition(transform.up * tailUp, at); }
                }
            }
            f.throttle = Reach + Mathf.Clamp(cf, -below, 1.1f); r.throttle = Reach + Mathf.Clamp(cr, -below, 1.1f);
            f.pitch = r.pitch = stick * Plugin.CyclicPitch.Value;
            f.roll = Mathf.Clamp(input.roll + y, -1f, 1f); r.roll = Mathf.Clamp(input.roll - y, -1f, 1f);
            float a = input.customAxis1, fwd = Mathf.Clamp01((a - 0.56f) / 0.44f), rev = Mathf.Clamp01((0.44f - a) / 0.44f);      // a clear "off" in the middle
            // Auto Thrust: a heavy load gets help from the jets to gather way, but only with the nose held well down.
            float v = ac.speed; bool push = ac.flightAssist && rev == 0f && v > 10f && ac.radarAlt > 5f && tonnes > 55000f && Vector3.Angle(transform.forward, Vector3.up) > 97f && Vector3.Dot(ac.rb.linearVelocity, transform.forward) > 8f;
            auto = Mathf.MoveTowards(auto, push && v < 45f ? 1f : 0f, Time.fixedDeltaTime * (push ? 0.3f : 0.15f)); if (rev > 0f) auto = 0f;
            fwd = Mathf.Max(fwd, auto);
            // Rotor sideways push for turning, only as strong as the rotors are actually lifting.
            if (ac.LocalSim && fp != null && rp != null && fp.rb != null && rp.rb != null && !fp.IsDetached() && !rp.IsDetached())
            {
                float n = Mathf.Clamp(input.yaw, -1f, 1f) * Plugin.YawForce.Value * Mathf.Clamp01(Mathf.Min(front.GetThrust(), rear.GetThrust()) / 100000f);
                fp.rb.AddForceAtPosition(transform.right * n, front.transform.position); rp.rb.AddForceAtPosition(-transform.right * n, rear.transform.position);
            }
            // The jets build up over several seconds and are held back at low speed, so 40 tonnes gathers way like 40 tonnes. Full thrust at cruise keeps the top speed.
            if (fp != null && Time.time > nextWeigh) { nextWeigh = Time.time + 1f; tonnes = 0; rollMass = 0; var sum = Vector3.zero; foreach (var p in ac.partLookup) if (p != null && !p.IsDetached()) { tonnes += p.mass; if (p.rb != null) { sum += p.mass * transform.InverseTransformPoint(p.rb.worldCenterOfMass); var q = transform.InverseTransformPoint(p.rb.worldCenterOfMass) - transform.InverseTransformPoint(ac.rb.worldCenterOfMass); rollMass += p.mass * (q.x * q.x + q.y * q.y + 0.8f); } } if (tonnes > 0f) middle = sum / tonnes; }
            fwd = Mathf.Min(fwd, Mathf.Clamp01(tonnes * 1.3f / (2f * Plugin.JetThrust.Value) + Mathf.InverseLerp(40f, 125f, v))); push2 = Mathf.MoveTowards(push2, fwd, Time.fixedDeltaTime * (fwd > push2 ? 0.12f : 0.5f)); fwd = push2; Coast(fwd, rev); TipDrag(); NoWings(tailUp);
            // Reverse lets go in a hard turn, a hard pull or a fast sink, where it would bleed off the speed that keeps the aircraft up.
            float lean = Vector3.Angle(transform.up, Vector3.up), pulling = Mathf.Abs(transform.InverseTransformDirection(ac.rb.angularVelocity).x), sinking = ac.radarAlt > 3f ? -ac.rb.linearVelocity.y : 0f;
            float safe = Mathf.Min(1f - Mathf.InverseLerp(20f, 40f, lean), 1f - Mathf.InverseLerp(0.2f, 0.45f, pulling), 1f - Mathf.InverseLerp(6f, 12f, sinking)); revSafe = Mathf.MoveTowards(revSafe, safe, Time.fixedDeltaTime * (safe < revSafe ? 3f : 0.4f)); ReverseHeld = rev > 0.05f && revSafe < 0.6f;
            j.throttle = rev > 0f ? rev * revSafe : fwd; j.customAxis1 = rev > 0f ? 0f : 1f;
        }
        public float GetWingAngle() => input == null ? 0f : (input.customAxis1 - 0.5f) * 180f;
        public float GetLowerAngleLimit() => -90f;
        public float GetUpperAngleLimit() => 90f;
    }
}
