using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace HeavyLift
{
    // A blade dragging through the ground tells the server its new length on every physics step until the answer comes back. Twelve blades doing that run into
    // the game's message limit, and other damage in the same crash gets lost with them. So a guest's blade only speaks up when it has really become shorter.
    static class BladeTalk
    {
        sealed class Said { public readonly float[] left = new float[256], when = new float[256]; }
        static readonly ConditionalWeakTable<Aircraft, Said> crafts = new ConditionalWeakTable<Aircraft, Said>();

        public static void Fit(Harmony h)
        {
            try { h.Patch(AccessTools.Method(typeof(Unit), "Damage"), prefix: new HarmonyMethod(typeof(BladeTalk), nameof(Worth))); }
            catch (System.Exception x) { Plugin.Log.LogWarning("Blade messages left as they were: " + x.Message); }
        }

        public static bool Worth(Unit __instance, DamageableIndex index, DamageInfo damageInfo)
        {
            if (!(__instance is Aircraft a) || a.IsServer || !TandemController.IsOurs(a) || a.damageables == null || !index.InRange(a.damageables.Count) || !(a.damageables[index.Index].Damageable is SwashRotor)) return true;
            var s = crafts.GetOrCreateValue(a); int i = index.Index; float now = Time.time, left = damageInfo.impactDamage.Decompress(), ago = now - s.when[i];
            // Nothing said lately (or the blade has been mended since): always speak. Otherwise a clear loss at once, a small one every half second.
            if (s.when[i] > 0f && ago < 3f && left > s.left[i] - (ago < 0.5f ? 0.10f : 0.01f)) return false;
            s.left[i] = left; s.when[i] = now; return true;
        }
    }
}
