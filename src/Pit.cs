using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace HeavyLift
{
    // The Goliath's own cockpit. The frame, seats and roof panel of the donor stay; the dashboard, screens, sticks and levers are new,
    // and two windows are cut through the floor, glazed with the very pieces of skin that came out.
    static class Pit
    {
        class Shape { public Vector3 at; public Mesh mesh; }
        static Transform Find(Transform t, string n) => t.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n) ?? throw new Exception("part not found: " + n);

        public static void Fit(Transform root, Aircraft ac)
        {
            var shapes = new Dictionary<string, Shape>(); var windows = new List<Vector2[]>(); var gone = new List<(Vector3 a, Vector3 b)>(); Mesh screen;
            var shift = Stretch.F(new Vector3(0, -3, 14)) - new Vector3(0, -3, 14);      // the cockpit was carried forward in one piece
            var all = new MemoryStream(); using (var z = new GZipStream(new MemoryStream(Hull.Asset("pit.bin")), CompressionMode.Decompress)) z.CopyTo(all); all.Position = 0;
            using (var b = new BinaryReader(all))
            {
                Vector3 V3() => new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
                for (int k = b.ReadInt32(); k > 0; k--)
                {
                    var n = Encoding.ASCII.GetString(b.ReadBytes(b.ReadInt32())); var at = V3(); int nv = b.ReadInt32(), nt = b.ReadInt32(); var v = new Vector3[nv]; var m = new Vector3[nv]; var u = new Vector2[nv]; var t = new int[nt];
                    for (int i = 0; i < nv; i++) { v[i] = V3(); m[i] = V3(); u[i] = new Vector2(b.ReadSingle(), b.ReadSingle()); } for (int i = 0; i < nt; i++) t[i] = b.ReadInt32();
                    var mesh = new Mesh { name = "goliath_pit_" + n, vertices = v, normals = m, uv = u, triangles = t }; mesh.RecalculateTangents(); shapes[n] = new Shape { at = at + shift, mesh = mesh };
                }
                var sv = new List<Vector3>(); var su = new List<Vector2>(); var st = new List<int>();
                for (int k = b.ReadInt32(); k > 0; k--) { int o = sv.Count; for (int i = 0; i < 4; i++) { sv.Add(V3()); su.Add(new Vector2(b.ReadSingle(), b.ReadSingle())); } st.AddRange(new[] { o, o + 2, o + 1, o, o + 3, o + 2 }); }
                screen = new Mesh { name = "goliath_screens", vertices = sv.ToArray(), uv = su.ToArray(), triangles = st.ToArray() };
                for (int k = b.ReadInt32(); k > 0; k--) { var w = new Vector2[b.ReadInt32()]; for (int i = 0; i < w.Length; i++) w[i] = new Vector2(b.ReadSingle(), b.ReadSingle()); windows.Add(w); }
                for (int k = b.ReadInt32(); k > 0; k--) gone.Add((V3(), V3()));
            }

            var inside = Find(root, "cockpit_internal"); var nose = Find(root, "nose"); var ck = root.GetComponentInChildren<Cockpit>(true);
            var seen = R.Get<Renderer[]>(ac, "cockpitRenderers").ToList(); var outer = R.Get<Renderer[]>(ac, "exteriorRenderers").ToList();

            // Paint: one sheet for the new pieces, and the donor's walls darkened to match.
            var wall = inside.GetComponent<MeshRenderer>().sharedMaterials.First(m => m != null && m.name.StartsWith("QuadVTOL1_cockpit"));
            var tex = new Texture2D(2, 2, TextureFormat.RGB24, true) { name = "goliath_pit", anisoLevel = 6 }; tex.LoadImage(Hull.Asset("pit.png"), false);
            // The hull's metal recipe with the cockpit's own paint: relief, shine and bare metal come from one picture.
            var rel = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); if (!rel.LoadImage(Hull.Asset("pit_metal.png"), false)) throw new Exception("cockpit relief did not load");
            var px = rel.GetPixels32(); var bump = new Color32[px.Length]; var gloss = new Color32[px.Length]; for (int i = 0; i < px.Length; i++) { bump[i] = new Color32(255, px[i].g, 255, px[i].r); gloss[i] = new Color32(px[i].a, px[i].a, px[i].a, px[i].b); }
            Texture2D Map(Color32[] c, string n) { var t = new Texture2D(rel.width, rel.height, TextureFormat.RGBA32, true, true) { name = n, anisoLevel = 6 }; t.SetPixels32(c); t.Apply(true); t.Compress(true); t.Apply(false, true); return t; }
            var bumps = Map(bump, "goliath_pit_bumps"); var shine = Map(gloss, "goliath_pit_shine"); UnityEngine.Object.Destroy(rel); tex.Compress(true); tex.Apply(false, true);
            var paint = new Material(Hull.Skin) { name = "goliath_pit" }; paint.SetTexture("_BaseMap", tex); paint.SetTexture("_MainTex", tex); paint.SetTexture("_BumpMap", bumps); paint.SetTexture("_MetallicGlossMap", shine); paint.SetColor("_BaseColor", Color.white);
            // The donor's walls lose their plaster-like grain and take a sheen.
            var dark = new Material(wall) { name = "goliath_walls", color = new Color(0.62f, 0.63f, 0.645f) * wall.color }; if (dark.HasProperty("_BumpScale")) dark.SetFloat("_BumpScale", 0.18f * wall.GetFloat("_BumpScale"));
            var flat = new Texture2D(4, 4, TextureFormat.RGBA32, true, true) { name = "goliath_wall_shine" }; flat.SetPixels32(Enumerable.Repeat(new Color32(8, 8, 8, 76), 16).ToArray()); flat.Apply(); if (dark.HasProperty("_MetallicGlossMap") && dark.GetTexture("_MetallicGlossMap") != null) dark.SetTexture("_MetallicGlossMap", flat); else { dark.SetFloat("_Metallic", 0.03f); dark.SetFloat("_Smoothness", 0.30f); }
            Plugin.Log.LogInfo($"Cockpit metal: walls {wall.shader.name} [{string.Join(" ", wall.shaderKeywords)}] bump {wall.GetFloat("_BumpScale"):0.0}, new parts [{string.Join(" ", paint.shaderKeywords)}]");
            foreach (var r in Find(root, "cockpit").GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterials.Contains(wall)) r.sharedMaterials = r.sharedMaterials.Select(m => m == wall ? dark : m).ToArray();

            MeshRenderer Add(string n, Transform parent, Mesh m, Material mat, Vector3 at)
            {
                var g = new GameObject("goliath_pit_" + n); g.layer = inside.gameObject.layer; g.transform.SetParent(parent, false); g.transform.position = root.TransformPoint(at); g.transform.rotation = root.rotation;
                g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.enabled = false; seen.Add(r); return r;
            }
            // Out with the old dashboard, then the windows.
            int took = 0; foreach (var n in new[] { "cockpit_internal", "cockpit_internal_simple" }) took += Remove(root, Find(root, n).GetComponent<MeshFilter>(), gone, shift);
            var glassFrom = nose.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "nose_glass"); int panes = 0;
            foreach (var n in new[] { "nose", "nose_int", "cockpit_internal_simple" })
            {
                var f = Find(root, n).GetComponent<MeshFilter>(); var left = Cut(root, f, windows, shift); if (left == null || n != "nose") continue;
                var g = new GameObject("goliath_floor_glass"); g.layer = f.gameObject.layer; g.transform.SetParent(f.transform, false); g.AddComponent<MeshFilter>().sharedMesh = left; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = glassFrom.sharedMaterials; panes = left.triangles.Length / 3;
                if (outer.Contains(glassFrom)) outer.Add(r);
            }
            if (panes == 0) throw new Exception("no floor windows were cut");

            foreach (var n in new[] { "dash", "stack", "keys", "arms", "switches", "frames" }) Add(n, inside, shapes[n].mesh, paint, shapes[n].at);
            var lampFrom = root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "warningLights").sharedMaterial; var glow = new Material(lampFrom) { name = "goliath_lamps" }; glow.mainTexture = null; glow.color = new Color(1f, 0.42f, 0.06f); if (glow.HasProperty("_EmissionColor")) { glow.EnableKeyword("_EMISSION"); glow.SetColor("_EmissionColor", new Color(1f, 0.36f, 0.04f) * 0.7f); }
            // Dials and labels are lit softly from behind, by their own picture.
            var lit = new Material(lampFrom) { name = "goliath_backlit" }; lit.mainTexture = tex; lit.color = Color.white; if (lit.HasProperty("_EmissionColor")) { lit.EnableKeyword("_EMISSION"); lit.SetTexture("_EmissionMap", tex); lit.SetColor("_EmissionColor", Color.white * 0.45f); }
            Add("backlit", inside, shapes["backlit"].mesh, lit, shapes["backlit"].at);
            Add("glow", inside, shapes["glow"].mesh, glow, shapes["glow"].at);
            var live = inside.gameObject.AddComponent<LiveDials>(); live.aircraft = ac; Transform Moving(string n) => Add(n, inside, shapes[n].mesh, n == "ramp" ? paint : lit, shapes[n].at).transform;
            live.ball = Moving("ball"); live.speed = Moving("needle_spd"); live.rotor = Moving("needle_rpm"); live.ramp = Moving("ramp");
            Add("floor", nose, shapes["floor"].mesh, paint, shapes["floor"].at);
            Add("hudglass", inside, shapes["hudglass"].mesh, glassFrom.sharedMaterial, shapes["hudglass"].at);
            var lever = Add("levers", inside, shapes["levers"].mesh, paint, shapes["levers"].at).gameObject.AddComponent<JetLevers>(); lever.aircraft = ac;

            // Screens: same picture as before, new places for each piece of it.
            var glass = R.Get<Renderer>(ck, "tacScreenRender"); var gx = glass.transform.worldToLocalMatrix * root.localToWorldMatrix; screen.vertices = screen.vertices.Select(p => gx.MultiplyPoint3x4(p + shift)).ToArray(); screen.RecalculateNormals(); screen.RecalculateBounds(); glass.GetComponent<MeshFilter>().sharedMesh = screen;

            // Sticks by the outer armrests; the pilot's throttle moves to the console so the left hand has the stick to itself.
            foreach (var s in new[] { "L", "R" })
            {
                var j = Find(root, "joystick_" + s); var sh = shapes["stick_" + s]; j.position = root.TransformPoint(sh.at); j.rotation = root.rotation; j.localScale = Vector3.one; j.GetComponent<MeshFilter>().sharedMesh = sh.mesh; j.GetComponent<MeshRenderer>().sharedMaterials = new[] { paint };
            }
            var th = Find(root, "throttle_L"); var tp = root.InverseTransformPoint(th.position); tp.x = -root.InverseTransformPoint(Find(root, "throttle_R").position).x; th.position = root.TransformPoint(tp);

            // The third crew member faces the load: same seat, turned round, with the open doorway for the legs.
            var wso = Find(root, "WSO"); var wp = root.InverseTransformPoint(wso.position); wso.position = root.TransformPoint(wp + new Vector3(0, 0, 0.33f)); wso.rotation = root.rotation * Quaternion.Euler(0, 180, 0);

            R.Set(ac, "cockpitRenderers", seen.ToArray()); R.Set(ac, "exteriorRenderers", outer.ToArray());
            // Eyes for the load and the ground.
            Eye.Mount(root, "hook", Find(root, "floor"), new Vector3(0, -4.75f, 2.6f), new Vector3(0, -12f, -0.6f), 75f);
            Eye.Mount(root, "landing", nose, new Vector3(0, -4.02f, 16.9f), new Vector3(0, -9f, 19.4f), 82f);
            Plugin.Log.LogInfo($"New cockpit fitted: {shapes.Count} shapes, {took} old dashboard triangles removed, {panes} window triangles.");
        }

        static int Remove(Transform root, MeshFilter f, List<(Vector3 a, Vector3 b)> gone, Vector3 shift)
        {
            var m = Stretch.Readable(f.sharedMesh); m.name = "goliath_" + f.name; var x = root.worldToLocalMatrix * f.transform.localToWorldMatrix; var v = m.vertices.Select(p => x.MultiplyPoint3x4(p) - shift).ToArray();
            var id = new int[v.Length]; var at = new Dictionary<Vector3Int, int>(); for (int i = 0; i < v.Length; i++) { var k = Vector3Int.RoundToInt(v[i] * 5000f); if (!at.TryGetValue(k, out var j)) at[k] = j = i; id[i] = j; }
            int Top(int i) { while (id[i] != i) i = id[i] = id[id[i]]; return i; }
            var subs = Enumerable.Range(0, m.subMeshCount).Select(s => m.GetTriangles(s)).ToArray(); foreach (var t in subs) for (int i = 0; i < t.Length; i += 3) { id[Top(t[i])] = Top(t[i + 1]); id[Top(t[i + 1])] = Top(t[i + 2]); }
            var lo = new Dictionary<int, Vector3>(); var hi = new Dictionary<int, Vector3>(); for (int i = 0; i < v.Length; i++) { int k = Top(i); lo[k] = lo.TryGetValue(k, out var a) ? Vector3.Min(a, v[i]) : v[i]; hi[k] = hi.TryGetValue(k, out var b) ? Vector3.Max(b, v[i]) : v[i]; }
            var e = Vector3.one * 0.005f; bool In(int i) { var a = lo[Top(i)]; var b = hi[Top(i)]; return gone.Any(g => Vector3.Min(a, g.a - e) == g.a - e && Vector3.Max(b, g.b + e) == g.b + e); }
            int n = 0; for (int s = 0; s < subs.Length; s++) { var keep = new List<int>(); for (int i = 0; i < subs[s].Length; i += 3) if (In(subs[s][i])) n++; else keep.AddRange(new[] { subs[s][i], subs[s][i + 1], subs[s][i + 2] }); m.SetTriangles(keep, s); }
            f.sharedMesh = m; return n;
        }

        struct P { public Vector3 p, n; public Vector2 u; public Vector3 l; }      // l: where the point sits on the aircraft
        // Splits a shape along each window's outline and takes out what lies inside. Returns that part.
        static Mesh Cut(Transform root, MeshFilter f, List<Vector2[]> windows, Vector3 shift)
        {
            var m = f.sharedMesh.isReadable ? UnityEngine.Object.Instantiate(f.sharedMesh) : Stretch.Readable(f.sharedMesh); var x = root.worldToLocalMatrix * f.transform.localToWorldMatrix; var v = m.vertices; var n = m.normals; var u = m.uv;
            var pts = v.Select((p, i) => new P { p = p, n = n[i], u = u.Length > i ? u[i] : Vector2.zero, l = x.MultiplyPoint3x4(p) - shift }).ToList(); var hole = new List<P>(); int cuts = 0;
            P Mid(P a, P b, float k) => new P { p = Vector3.Lerp(a.p, b.p, k), n = Vector3.Lerp(a.n, b.n, k).normalized, u = Vector2.Lerp(a.u, b.u, k), l = Vector3.Lerp(a.l, b.l, k) };
            var made = new List<List<int>>();
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var tri = m.GetTriangles(s).ToList();
                foreach (var w0 in windows)
                {
                    float area = 0; for (int i = 0; i < w0.Length; i++) { var a = w0[i]; var b = w0[(i + 1) % w0.Length]; area += a.x * b.y - b.x * a.y; } var w = area > 0 ? w0 : w0.Reverse().ToArray();
                    float x0 = w.Min(q => q.x), x1 = w.Max(q => q.x), z0 = w.Min(q => q.y), z1 = w.Max(q => q.y); var o = new List<int>();
                    for (int i = 0; i < tri.Count; i += 3)
                    {
                        var c = new[] { pts[tri[i]], pts[tri[i + 1]], pts[tri[i + 2]] };
                        if (c.Max(q => q.l.x) < x0 || c.Min(q => q.l.x) > x1 || c.Max(q => q.l.z) < z0 || c.Min(q => q.l.z) > z1 || c.Min(q => q.l.y) > -2.95f || c.Max(q => q.l.y) < -4.3f) { o.Add(tri[i]); o.Add(tri[i + 1]); o.Add(tri[i + 2]); continue; }
                        var poly = c.ToList(); cuts++;
                        for (int e = 0; e < w.Length && poly.Count >= 3; e++)
                        {
                            var a = w[e]; var b = w[(e + 1) % w.Length]; float D(P q) => (b.x - a.x) * (q.l.z - a.y) - (b.y - a.y) * (q.l.x - a.x); var inn = new List<P>(); var ot = new List<P>();
                            for (int k = 0; k < poly.Count; k++) { var q = poly[k]; var r = poly[(k + 1) % poly.Count]; float dq = D(q), dr = D(r); (dq >= 0 ? inn : ot).Add(q); if (dq >= 0 != dr >= 0) { var h = Mid(q, r, dq / (dq - dr)); inn.Add(h); ot.Add(h); } }
                            if (ot.Count >= 3) { int k0 = pts.Count; pts.AddRange(ot); for (int k = 1; k < ot.Count - 1; k++) { o.Add(k0); o.Add(k0 + k); o.Add(k0 + k + 1); } } poly = inn;
                        }
                        for (int k = 1; k < poly.Count - 1; k++) { hole.Add(poly[0]); hole.Add(poly[k]); hole.Add(poly[k + 1]); }
                    }
                    tri = o;
                }
                made.Add(tri);
            }
            if (hole.Count == 0) return null;
            var back = new Mesh { name = m.name, indexFormat = pts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; back.SetVertices(pts.Select(q => q.p).ToList()); back.SetNormals(pts.Select(q => q.n).ToList()); back.SetUVs(0, pts.Select(q => q.u).ToList()); back.subMeshCount = made.Count; for (int s = 0; s < made.Count; s++) back.SetTriangles(made[s], s); back.RecalculateTangents(); back.RecalculateBounds(); f.sharedMesh = back;
            var g = new Mesh { name = "goliath_floor_glass", vertices = hole.Select(q => q.p).ToArray(), normals = hole.Select(q => q.n).ToArray(), uv = hole.Select(q => q.u).ToArray(), triangles = Enumerable.Range(0, hole.Count).ToArray() }; g.RecalculateTangents(); return g;
        }
    }

    // The yellow jet levers follow the jets' lever setting.
    public class JetLevers : MonoBehaviour
    {
        public Aircraft aircraft; ControlInputs input;
        void Update() { if (aircraft == null) return; if (input == null) input = aircraft.GetInputs(); transform.localEulerAngles = new Vector3((input.customAxis1 - 0.5f) * 40f, 0, 0); }
    }

    // The backup dials and the ramp lever show what the aircraft is really doing.
    public class LiveDials : MonoBehaviour
    {
        public Aircraft aircraft; public Transform ball, speed, rotor, ramp; Quaternion home; bool begun; float lever = -1f; TandemController rotors; BayDoor door;
        static readonly Quaternion Dash = Quaternion.Euler(9f, 0, 0), Deck = Quaternion.Euler(90f, 0, 0), Eyes = Quaternion.Euler(17f, 0, 0);      // the ball is set for eyes looking down at it from the seats
        void Begin() { begun = true; home = ball.localRotation; rotors = aircraft.GetComponentInChildren<TandemController>(true); door = aircraft.weaponManager.hardpointSets.First(h => h.name == "Cargo Bay").hardpoints[0].GetCargoDoor(); }
        static Quaternion Point(float share) => Quaternion.Euler(0, 0, 130f - 260f * Mathf.Clamp01(share));
        void LateUpdate()
        {
            if (aircraft == null || ball == null) return; if (!begun) Begin(); if (CameraStateManager.cameraMode != CameraMode.cockpit) return;
            var e = aircraft.transform.eulerAngles; ball.localRotation = home * Eyes * Quaternion.Euler(0, 0, -e.z) * Quaternion.Euler(Mathf.DeltaAngle(0, e.x), 0, 0);
            speed.localRotation = home * Dash * Point(aircraft.speed * 3.6f / 500f);
            if (rotors != null) { float f = rotors.front == null ? 0 : rotors.front.GetRPMRatio(), r = rotors.rear == null ? 0 : rotors.rear.GetRPMRatio(); rotor.localRotation = home * Dash * Point(Mathf.Min(f, r) / 1.25f); }      // the slower of the two
            float want = door != null && door.IsOpen() ? 1f : 0f; lever = lever < 0 ? want : Mathf.MoveTowards(lever, want, Time.deltaTime * 3f);
            ramp.localRotation = home * Deck * Quaternion.Euler(Mathf.Lerp(24f, -24f, lever), 0, 0);
        }
    }

    // A small camera under the body. It draws only while a screen is showing it, about 30 times a second, and the two take turns.
    public class Eye : MonoBehaviour
    {
        public string which; public float view; public RenderTexture picture; Camera cam; float wanted, due;
        public static void Mount(Transform root, string which, Transform part, Vector3 at, Vector3 look, float view)
        {
            var g = new GameObject("goliath_eye_" + which); g.transform.SetParent(part, false); g.transform.position = root.TransformPoint(at); g.transform.rotation = Quaternion.LookRotation(root.TransformDirection(look - at), root.forward); var e = g.AddComponent<Eye>(); e.which = which; e.view = view; e.enabled = false;
        }
        public Texture Watch()
        {
            if (cam == null)
            {
                picture = new RenderTexture(500, 420, 24) { name = "goliath_" + which }; cam = gameObject.AddComponent<Camera>(); cam.targetTexture = picture; cam.fieldOfView = view; cam.nearClipPlane = 0.15f; cam.farClipPlane = 4000f; cam.enabled = false;
                var main = Camera.main; if (main != null) cam.cullingMask = main.cullingMask;
            }
            wanted = Time.time + 0.4f; enabled = true; return picture;
        }
        void Update() { bool on = Time.time < wanted; if (cam != null) { const float Gap = 1f / 30f; float now = Time.unscaledTime, turn = which == "hook" ? 0f : Gap / 2f; bool draw = on && now >= due; if (draw) due = (Mathf.Floor((now - turn) / Gap) + 1f) * Gap + turn; cam.enabled = draw; } if (!on) enabled = false; }
        void OnDestroy() { if (cam != null) cam.targetTexture = null; if (picture != null) picture.Release(); }
    }
}
