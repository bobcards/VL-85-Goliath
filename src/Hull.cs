using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace HeavyLift
{
    // The Goliath's own body. Each panel hangs on the matching original part, so damage, doors, landing gear
    // and the ramp keep working. The Tarantula's cockpit, wheels and struts stay; its other shapes are removed.
    static class Hull
    {
        static Dictionary<string, Mesh> meshes, torn, far; static Dictionary<string, Vector3[]> shapes; static Vector3[] around;   // around the cockpit: angle from straight down, place in the paint, where the body's skin ends
        static Vector4[] profile;   // z, half width, top, bottom
        public static Material Skin; public static Texture2D Paint, PaintHit; static Mesh empty;
        static readonly string[] KeepPrefix = { "gear_", "bogey", "wheel_", "chocks", "rampStrut", "spotlight" };

        static Transform Find(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n) ?? throw new Exception("part not found: " + n);
        public static byte[] Asset(string end)
        {
            var a = typeof(Hull).Assembly; var n = a.GetManifestResourceNames().First(x => x.EndsWith(end));
            using (var s = a.GetManifestResourceStream(n)) { var d = new byte[s.Length]; int o = 0, r; while ((r = s.Read(d, o, d.Length - o)) > 0) o += r; return d; }
        }
        static void Load()
        {
            meshes = new Dictionary<string, Mesh>(); torn = new Dictionary<string, Mesh>(); far = new Dictionary<string, Mesh>(); shapes = new Dictionary<string, Vector3[]>();
            var all = new MemoryStream(); using (var z = new GZipStream(new MemoryStream(Asset("hull.bin")), CompressionMode.Decompress)) z.CopyTo(all); all.Position = 0;
            using (var b = new BinaryReader(all))
            {
                string Name() => Encoding.ASCII.GetString(b.ReadBytes(b.ReadInt32()));
                Vector3 V3() => new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                void Parts(Dictionary<string, Mesh> into, bool distant)
                {
                for (int k = b.ReadInt32(); k > 0; k--)
                {
                    var n = Name(); int nv = b.ReadInt32(), nt = b.ReadInt32(), outer = b.ReadInt32(); var v = new Vector3[nv]; var m = new Vector3[nv]; var u = new Vector2[nv]; var t = new int[nt];
                    for (int i = 0; i < nv; i++) { v[i] = V3(); m[i] = V3(); u[i] = new Vector2(b.ReadSingle(), b.ReadSingle()); }
                    for (int i = 0; i < nt; i++) t[i] = b.ReadInt32();
                    into[n] = new Mesh { name = "goliath_" + n, vertices = v, normals = m, uv = u, triangles = t };
                    if (distant && outer < nt) { int top = 0; for (int i = 0; i < outer; i++) top = Math.Max(top, t[i] + 1); far[n] = new Mesh { name = "goliath_" + n + "_far", vertices = v.Take(top).ToArray(), normals = m.Take(top).ToArray(), uv = u.Take(top).ToArray(), triangles = t.Take(outer).ToArray() }; }      // without the machinery
                }
                }
                Parts(meshes, true);
                for (int k = b.ReadInt32(); k > 0; k--) { var n = Name(); var v = new Vector3[b.ReadInt32()]; for (int i = 0; i < v.Length; i++) v[i] = V3(); shapes[n] = v; }
                profile = new Vector4[b.ReadInt32()]; for (int i = 0; i < profile.Length; i++) profile[i] = new Vector4(b.ReadSingle(), b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                around = new Vector3[b.ReadInt32()]; for (int i = 0; i < around.Length; i++) around[i] = V3();
                Parts(torn, false);
            }
            var built = new Dictionary<string, Mesh>(meshes); Edited.Apply(meshes);
            foreach (var k in built.Keys) if (meshes[k] != built[k]) { torn.Remove(k); far.Remove(k); }      // a part someone reshaped keeps their shape
        }

        // Step 1, before stretching: drop the shapes that will not be used.
        public static void Strip(Transform root)
        {
            var cockpit = Find(root, "cockpit");
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (!mf.transform.IsChildOf(cockpit) && !KeepPrefix.Any(mf.name.StartsWith)) mf.sharedMesh = null;
        }

        // The wheel bay doors swing on the old hinges, which sit well above the bottom of these deeper pods, so an open door hung in the air beside the pod.
        // Each hinge moves to the edge of its own door: the outer edge for the outer doors (two letters after the bay's), the inner edge for the inner ones.
        static List<(Transform at, Quaternion was)> Hinges(Transform root)
        {
            var back = new List<(Transform, Quaternion)>();
            foreach (var g in root.GetComponentsInChildren<LandingGear>(true))
                foreach (var d in R.Get<List<LandingGear.GearDoor>>(g, "gearDoors"))
                {
                    if (d.transform == null) continue; var key = d.transform.GetComponentsInChildren<Transform>(true).Select(x => x.name).FirstOrDefault(n => n.StartsWith("gearDoor_") && meshes.ContainsKey(n));
                    if (key == null) { Plugin.Log.LogWarning($"Gear door {d.transform.name}: no matching panel"); continue; }
                    back.Add((d.transform, d.transform.localRotation)); d.transform.localEulerAngles = d.closedAngle;
                    var v = meshes[key].vertices; bool outer = key.Substring("gearDoor_".Length).Length == 3; float edge = outer ? v.Max(q => Mathf.Abs(q.x)) : v.Min(q => Mathf.Abs(q.x));
                    var rim = v.Where(q => Mathf.Abs(Mathf.Abs(q.x) - edge) < 0.02f).ToArray(); var to = new Vector3(rim.Average(q => q.x), rim.Max(q => q.y), rim.Average(q => q.z)); var from = root.InverseTransformPoint(d.transform.position);
                    d.transform.position = root.TransformPoint(to);
                    Plugin.Log.LogInfo($"Gear door {key}: hinge {from:0.00} -> {to:0.00}, rim {rim.Min(q => q.y):0.00}..{rim.Max(q => q.y):0.00}, swings {d.closedAngle:0} -> {d.openAngle:0}");
                }
            return back;
        }

        // Step 2, after stretching: put the new body on.
        public static void Fit(Transform root, Aircraft ac)
        {
            Load(); MakeSkin(root); empty = new Mesh { name = "none" };
            var used = new HashSet<string>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh == null)) mf.sharedMesh = empty;
            Rebuild(root);
            var closed = new List<(Transform at, Quaternion was)>(); try { closed = Hinges(root); } catch (Exception e) { Plugin.Log.LogError("Gear door hinges left as they were: " + e); }
            foreach (var kv in meshes)
            {
                if (kv.Key.StartsWith("cap_")) continue;
                var t = kv.Key == "ROOT" ? root : Find(root, kv.Key); var m = Local(kv.Value, root, t);
                Put(t, m); used.Add(kv.Key); torn.TryGetValue(kv.Key, out var hurt); if (hurt != null) Tear(t, m, hurt = Local(hurt, root, t));
                foreach (Transform c in t) if (c.name.EndsWith("_LOD1") && c.GetComponent<MeshFilter>() != null) { bool same = Same(c, t); var d = far.TryGetValue(kv.Key, out var o) ? Local(o, root, c) : same ? m : Local(kv.Value, root, c); Put(c, d); if (hurt != null) Tear(c, d, same ? hurt : Local(torn[kv.Key], root, c)); break; }
            }
            foreach (var c in closed) c.at.localRotation = c.was;
            Cockpit(root);
            // Crew hatches in the old nose section are not part of this body.
            foreach (var n in new[] { "doorMount_FL", "doorMount_FR" }) foreach (var c in Find(root, n).GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            Trim(root); EjectShapes(root);
            Plugin.Log.LogInfo($"New hull fitted: {used.Count} panels.");
        }
        // The cockpit's outside gets the body's paint, carried on line for line, and loses the edge that now lies under the body's skin.
        static void Cockpit(Transform root)
        {
            const float ZA = -16.7f, ZB = 18.3f, CY = -2.6f; int done = 0, cut = 0;
            Vector3 At(Vector3 p)
            {
                float a = Mathf.Atan2(Mathf.Abs(p.x), -(p.y - CY)); int i = 1; while (i < around.Length - 1 && around[i].x < a) i++;
                return Vector3.Lerp(around[i - 1], around[i], Mathf.InverseLerp(around[i - 1].x, around[i].x, a));
            }
            foreach (var r in Find(root, "cockpit").GetComponentsInChildren<MeshRenderer>(true))
            {
                var f = r.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null || r.sharedMaterials.Length != 1 || r.sharedMaterial == null || !r.sharedMaterial.name.StartsWith("QuadVTOL1_skin")) continue;
                var m = Stretch.Readable(f.sharedMesh); m.name = "goliath_" + r.name; var x = root.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var p = m.vertices.Select(q => x.MultiplyPoint3x4(q)).ToArray(); var at = p.Select(At).ToArray();
                m.uv = p.Select((q, i) => new Vector2((q.z - ZA) / (ZB - ZA), 1f - at[i].y)).ToArray();
                var t = m.triangles; var keep = new List<int>();
                for (int i = 0; i < t.Length; i += 3)
                    if (Enumerable.Range(i, 3).All(k => p[t[k]].z < at[t[k]].z + 0.01f)) cut++; else { keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]); }
                m.triangles = keep.ToArray(); m.RecalculateTangents(); f.sharedMesh = m; r.sharedMaterials = new[] { Skin }; done++;
            }
            if (done < 4) throw new Exception($"only {done} cockpit shapes found");
            Plugin.Log.LogInfo($"Cockpit blended in: {done} shapes repainted, {cut} hidden triangles removed.");
        }
        // After the rotors are on: a cap turns with each hub, and the leftover mast above the rear hub is flattened under it.
        public static void Caps(Transform root)
        {
            foreach (var s in new[] { "F", "R" })
            {
                var rotor = Find(root, "rotor_" + s); var hub = rotor.GetComponentsInChildren<MeshFilter>(true).First(f => f.name.StartsWith("hub_") && f.name.EndsWith("_visible"));
                var x = root.worldToLocalMatrix * hub.transform.localToWorldMatrix; var back = x.inverse; float top = root.InverseTransformPoint(rotor.position).y + 0.30f;
                var m = Stretch.Readable(hub.sharedMesh); m.name = "goliath_hub_" + s; var v = m.vertices;
                for (int i = 0; i < v.Length; i++) { var p = x.MultiplyPoint3x4(v[i]); var o = root.InverseTransformPoint(rotor.position); float r = new Vector2(p.x - o.x, p.z - o.z).magnitude, lid = Mathf.Lerp(top, o.y + 0.05f, Mathf.InverseLerp(0.80f, 1.05f, r)); if (p.y > lid) { p.y = lid; v[i] = back.MultiplyPoint3x4(p); } }
                // The hub narrows towards the blade hinges, so the blades have open space to bend up into. Its solid shape ends short of them too.
                foreach (var old in rotor.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(old);
                var solid = rotor.gameObject.AddComponent<BoxCollider>(); solid.center = new Vector3(0, 0.05f, 0); solid.size = new Vector3(1.3f, 0.4f, 1.3f);
                m.vertices = v; m.RecalculateBounds(); hub.sharedMesh = m;
                var go = new GameObject("goliath_cap_" + s); go.layer = hub.gameObject.layer; go.transform.SetParent(hub.transform, false);
                Put(go.transform, Local(meshes["cap_" + s], root, go.transform));
            }
        }
        // Bright sliding tube between the leg and the wheels.
        public static void Piston(Transform root, Transform axle, Transform bump, float r, float length)
        {
            const int N = 16; var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= N; i++) { float a = i * Mathf.PI * 2 / N; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); foreach (var y in new[] { 0f, length }) { v.Add(d * r + Vector3.up * y); n.Add(d); u.Add(new Vector2(0.038f, 1f - 0.7595f)); } }
            for (int i = 0; i < N; i++) { int a = i * 2; t.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
            var go = new GameObject("goliath_piston"); go.layer = axle.gameObject.layer; go.transform.SetParent(axle, false); go.transform.rotation = root.rotation;
            var m = new Mesh { name = "goliath_piston", vertices = v.ToArray(), normals = n.ToArray(), uv = u.ToArray(), triangles = t.ToArray() }; m.RecalculateTangents(); Put(go.transform, m);
        }
        static void Tear(Transform t, Mesh whole, Mesh hurt) { var x = t.gameObject.AddComponent<TornSkin>(); x.whole = whole; x.torn = hurt; }
        static bool Same(Transform a, Transform b) => (a.position - b.position).sqrMagnitude < 1e-8f && Quaternion.Angle(a.rotation, b.rotation) < 0.01f && (a.lossyScale - b.lossyScale).sqrMagnitude < 1e-8f;
        static Mesh Local(Mesh m, Transform root, Transform t)
        {
            var x = t.worldToLocalMatrix * root.localToWorldMatrix; var o = UnityEngine.Object.Instantiate(m); o.name = m.name;
            o.vertices = m.vertices.Select(p => x.MultiplyPoint3x4(p)).ToArray(); o.normals = m.normals.Select(p => x.MultiplyVector(p).normalized).ToArray(); o.RecalculateTangents(); o.RecalculateBounds(); return o;
        }
        static void Put(Transform t, Mesh m)
        {
            var f = t.GetComponent<MeshFilter>(); if (f == null) f = t.gameObject.AddComponent<MeshFilter>(); f.sharedMesh = m;
            var r = t.GetComponent<MeshRenderer>(); if (r == null) r = t.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterials = new[] { Skin }; r.enabled = true;
        }

        // Wings, fins and engines: the parts and their systems are kept, but moved to where this aircraft has them.
        static void Rebuild(Transform root)
        {
            AeroPart A(string n) => Find(root, n).GetComponent<AeroPart>();
            void Move(Transform t, Transform parent, Vector3 p) { t.SetParent(parent, true); t.position = root.TransformPoint(p); t.rotation = root.rotation; }
            PartJoint J(UnitPart to, float s) => new PartJoint { connectedPart = to, breakForce = s, breakTorque = s, solverIterations = 6 };
            void NoHits(Transform t) { foreach (var c in t.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) UnityEngine.Object.DestroyImmediate(c); }
            foreach (var s in new[] { "L", "R" })
            {
                float g = s == "L" ? -1 : 1; var wall = A("wall_" + s); var top = A("gearbox_R"); var topF = A("gearbox_F");
                // engines go into the bases of the rotor towers
                foreach (var e in new[] { "F", "R" })
                {
                    var en = A("engine_" + e + s); var box = e == "F" ? topF : top; NoHits(en.transform);
                    Move(en.transform, box.transform, e == "F" ? new Vector3(g * 0.245f, 0.93f, 8.93f) : new Vector3(g * 0.36f, 1.30f, -12.02f)); en.Joints = new[] { J(box, 1500000f) };
                    var bc = en.gameObject.AddComponent<BoxCollider>(); bc.size = new Vector3(0.46f, 0.5f, 1.2f); bc.center = Vector3.zero;
                    foreach (var c in en.GetComponentsInChildren<Transform>(true))
                        if (c.name.EndsWith("_IRSource")) c.position = root.TransformPoint(new Vector3(g * 0.9f, 1.6f, e == "F" ? 8.6f : -13.5f));
                        else if (c.name.StartsWith("flareEjector")) c.position = root.TransformPoint(new Vector3(g * 2.7f, 0f, -9f));
                        else if (c.name.StartsWith("navlight_effects")) c.position = root.TransformPoint(e == "F" ? new Vector3(g * 6.8f, -1.5f, 1.9f) : new Vector3(g * 4.35f, 1.75f, -10.2f));
                        else if (c.name.EndsWith("_light") && c.name.StartsWith("navlight")) c.position = root.TransformPoint(e == "F" ? new Vector3(g * 7.1f, -1.5f, 1.9f) : new Vector3(g * 4.7f, 1.75f, -10.2f));
                }
                // fins and rudders work from inside the rear tower
                var fin = A("vstab_" + s); NoHits(fin.transform); Move(fin.transform, top.transform, new Vector3(g * 0.2f, 2.4f, -12.6f)); fin.Joints = new[] { J(top, 1500000f) };
                // outer wings and flaps are gone
                foreach (var e in new[] { "F", "R" }) UnityEngine.Object.DestroyImmediate(Find(root, "wing2_" + e + s).gameObject);
                foreach (var e in new[] { "F", "R" }) { var st = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "wingStrut_" + e + s); if (st != null) st.gameObject.SetActive(false); }
                // inner front wing -> stub wing with the pylons; inner rear wing -> jet mount
                var stub = A("wing1_F" + s); Move(stub.transform, wall.transform, new Vector3(g * 4.6f, -1.4f, 2.0f)); stub.Joints = new[] { J(wall, 900000f) };
                var arm = A("wing1_R" + s); Move(arm.transform, top.transform, new Vector3(g * 1.8f, 1.65f, -10.4f)); arm.Joints = new[] { J(top, 1500000f) };
                Move(Find(root, "pylonMount_" + s), stub.transform, new Vector3(g * 4.25f, -2.07f, 2.1f));
            }
        }

        // Shapes used for hits: new ones where the body is new, the old ones cut back to the new skin elsewhere.
        static void Trim(Transform root)
        {
            foreach (var kv in shapes)
            {
                var t = Find(root, kv.Key); var x = t.worldToLocalMatrix * root.localToWorldMatrix; PhysicsMaterial pm = null;
                bool tower = kv.Key.StartsWith("gearbox");
                if (!tower) foreach (var c in t.GetComponents<Collider>()) { pm = c.sharedMaterial; UnityEngine.Object.DestroyImmediate(c); } else pm = t.GetComponent<Collider>()?.sharedMaterial;
                var mc = t.gameObject.AddComponent<MeshCollider>(); mc.sharedMaterial = pm; mc.convex = true; mc.sharedMesh = Hullable(kv.Value.Select(p => x.MultiplyPoint3x4(p)).ToArray(), "hit_" + kv.Key);
            }
            foreach (var n in new[] { "ROOT", "wall_L", "wall_R", "gearbox_R", "wall_RL", "wall_RR", "tail", "floor", "gearbox_F", "floor _F", "floor_FF", "roof_F" })
            {
                var t = n == "ROOT" ? root : Find(root, n); var a = root.worldToLocalMatrix * t.localToWorldMatrix; var b = a.inverse;
                foreach (var mc in t.GetComponents<MeshCollider>())
                {
                    if (mc.sharedMesh == null || mc.sharedMesh.name.StartsWith("hit_") || !mc.sharedMesh.isReadable) continue;
                    mc.sharedMesh = Hullable(mc.sharedMesh.vertices.Select(p => b.MultiplyPoint3x4(Inside(a.MultiplyPoint3x4(p)))).ToArray(), "hit_" + n);
                }
            }
        }
        // What flies off when the crew ejects needs a shape of its own, switched off until then. Without one the game stops halfway and leaves it hanging in the air.
        public static void EjectShapes(Transform root)
        {
            foreach (var c in root.GetComponentsInChildren<Canopy>(true))
            {
                var t = c.ejectionTransform; if (t == null || c.ejectionCollider != null || (c.attachedPart != null && c.attachedPart.transform == t)) continue;
                var b = new Bounds(); bool any = false;
                foreach (var f in t.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (f.sharedMesh == null) continue; var m = f.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++) { var q = t.InverseTransformPoint(f.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)))); if (any) b.Encapsulate(q); else { b = new Bounds(q, Vector3.zero); any = true; } }
                }
                var box = t.gameObject.AddComponent<BoxCollider>(); if (any) { box.center = b.center; box.size = Vector3.Max(b.size, Vector3.one * 0.05f); }
                // The crew door sits inside the new hull's solid shape and would jam against it, so it passes through.
                box.isTrigger = c.attachedPart != null && c.attachedPart.name != "cockpit"; box.enabled = false; c.ejectionCollider = box;
            }
        }
        static Vector3 Inside(Vector3 p)
        {
            int i = 1; while (i < profile.Length - 1 && profile[i].x < p.z) i++;
            var q = Vector4.Lerp(profile[i - 1], profile[i], Mathf.InverseLerp(profile[i - 1].x, profile[i].x, p.z));
            return new Vector3(Mathf.Clamp(p.x, -q.y, q.y), Mathf.Clamp(p.y, q.w, q.z), Mathf.Max(p.z, profile[0].x));
        }
        // The physics engine only needs the points; any triangles covering them will do.
        static Mesh Hullable(Vector3[] v, string name)
        {
            var t = new int[(v.Length - 2) * 3]; for (int i = 0; i < v.Length - 2; i++) { t[i * 3] = i; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = i + 2; }
            var m = new Mesh { name = name, vertices = v, triangles = t }; m.RecalculateBounds(); return m;
        }

        static void MakeSkin(Transform root)
        {
            var src = Find(root, "wall_L").GetComponent<MeshRenderer>().sharedMaterials.First(m => m != null && m.shader.name == "Universal Render Pipeline/Lit");
            Texture2D One(Color32 c, bool linear) { var t = new Texture2D(4, 4, TextureFormat.RGBA32, true, linear); t.SetPixels32(Enumerable.Repeat(c, 16).ToArray()); t.Apply(); return t; }
            var paint = new Texture2D(2, 2, TextureFormat.RGB24, true); if (!paint.LoadImage(Edited.File("paint.jpg") ?? Asset("paint.jpg"), true)) throw new Exception("paint did not load"); paint.anisoLevel = 8; paint.name = "goliath_paint"; Paint = paint;
            PaintHit = new Texture2D(2, 2, TextureFormat.RGB24, true); if (!PaintHit.LoadImage(Asset("paint_hit.jpg"), true)) throw new Exception("worn paint did not load"); PaintHit.anisoLevel = 8; PaintHit.name = "goliath_paint_hit";
            // Relief picture: red and green are the slope of the skin, blue is how shiny it is.
            var rel = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); if (!rel.LoadImage(Asset("relief.png"), false)) throw new Exception("relief did not load");
            var px = rel.GetPixels32(); int rw = rel.width, rh = rel.height; var bump = new Color32[px.Length]; var gloss = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++) { bump[i] = new Color32(255, px[i].g, 255, px[i].r); gloss[i] = new Color32(38, 38, 38, px[i].b); }
            Texture2D Map(Color32[] c, string n) { var t = new Texture2D(rw, rh, TextureFormat.RGBA32, true, true) { name = n, anisoLevel = 8 }; t.SetPixels32(c); t.Apply(true); t.Compress(true); t.Apply(false, true); return t; }
            var bumps = Map(bump, "goliath_bumps"); var shine = Map(gloss, "goliath_shine"); UnityEngine.Object.Destroy(rel);
            Skin = new Material(src) { name = "Goliath_skin" };
            Skin.SetTexture("_BaseMap", paint); Skin.SetTexture("_MainTex", paint); Skin.SetTexture("_BumpMap", bumps); Skin.SetFloat("_BumpScale", 1f); Skin.EnableKeyword("_NORMALMAP");
            Skin.SetTexture("_MetallicGlossMap", shine); Skin.SetTexture("_OcclusionMap", One(new Color32(255, 255, 255, 255), true));
            foreach (var n in new[] { "_BaseMap", "_MainTex", "_BumpMap", "_MetallicGlossMap" }) if (Skin.HasProperty(n)) { Skin.SetTextureScale(n, Vector2.one); Skin.SetTextureOffset(n, Vector2.zero); }
            Skin.SetColor("_BaseColor", new Color(0.62f, 0.66f, 0.66f));
        }
        // Follows the main colour of whatever paint scheme the aircraft wears.
        public static void Tint(WeaponManager __instance, LiveryData liveryData)
        {
            if (__instance == null || liveryData == null || liveryData.Colors == null || liveryData.Colors.Length == 0) return;
            var go = __instance.GetComponentInParent<TandemController>(true); if (go == null) return;
            Color c = liveryData.Colors[0].Color; c.a = 1f; var look = go.GetComponent<DamageLook>();
            Plugin.Log.LogInfo($"Hull colour {ColorUtility.ToHtmlStringRGB(c)} on {(look == null ? 0 : look.SetPaint(c))} panels");
        }
    }
}
