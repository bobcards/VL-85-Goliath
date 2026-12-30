using System.Collections.Generic;
using UnityEngine;

namespace HeavyLift
{
    // The Goliath's own paint schemes, at the end of the game's livery list. Everyone with the mod sees the one you picked.
    static class Liveries
    {
        public class Scheme
        {
            public readonly string name, file; public readonly Color main; Texture2D pic;
            public Scheme(string name, string file, string main) { this.name = name; this.file = file; ColorUtility.TryParseHtmlString(main, out this.main); }
            // Read the first time someone wears it. Null (plain colour instead) if it can't be read.
            public Texture2D Paint
            {
                get
                {
                    if (pic != null) return pic;
                    try
                    {
                        var t = new Texture2D(2, 2, TextureFormat.RGB24, true); if (!t.LoadImage(Edited.File(file) ?? Hull.Asset(file), false)) return null;
                        t.anisoLevel = 8; t.name = "goliath_" + file; t.hideFlags = HideFlags.DontUnloadUnusedAsset; t.Compress(false); t.Apply(false, true); return pic = t;
                    }
                    catch (System.Exception x) { Plugin.Log.LogWarning("Livery " + name + " could not be read: " + x.Message); return null; }
                }
            }
        }
        public static readonly Scheme[] All =
        {
        };
        public static int First = int.MaxValue;
        public static void Add(AircraftParameters p)
        {
            if (All.Length == 0) return; var had = p.liveries; if (had == null || had.Count == 0) return; First = had.Count; p.liveries = new List<AircraftParameters.Livery>(had);
            foreach (var s in All) p.liveries.Add(new AircraftParameters.Livery { name = s.name, faction = null, assetReference = had[0].assetReference });      // the stock one is still loaded underneath, for the small parts
            Plugin.Log.LogInfo($"Liveries: {had.Count} standard, {All.Length} of its own.");
        }
        // The game's four, by name: navy, black, olive and desert.
        public static Color Standard(int i)
        {
            var all = Builder.Def?.aircraftParameters.liveries; string n = all != null && i >= 0 && i < First && i < all.Count ? all[i].name.ToLower() : "";
            return n.Contains("black") ? new Color(0.27f, 0.28f, 0.29f) : n.Contains("olive") ? new Color(0.47f, 0.50f, 0.38f) : n.Contains("desert") ? new Color(0.80f, 0.70f, 0.54f) : new Color(0.62f, 0.66f, 0.66f);
        }
        // Pylons and other small painted parts follow too.
        public static void Small(Aircraft a, Color c) { if (a.weaponManager == null) return; var l = R.Get<List<Renderer>>(a.weaponManager, "colorables"); if (l != null) foreach (var r in l) if (r != null) r.material.SetColor("_Color", c); }
        public static Scheme For(Aircraft a)
        {
            if (a == null) return null; var k = a.NetworkLiveryKey; int i = k.Type == LiveryKey.KeyType.Builtin ? k.Index - First : -1; return i >= 0 && i < All.Length ? All[i] : null;
        }
    }
}
