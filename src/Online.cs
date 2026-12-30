using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NuclearOption.Networking;

namespace HeavyLift
{
    // Lets the mod stay installed on servers that don't have it.
    static class Online
    {
        // Sent to everyone who joins, inside the game's own list of banned aircraft names. The game ignores names it doesn't know.
        const string Mark = "#heavylift-1";

        public static void Install(Harmony h)
        {
            h.Patch(AccessTools.Method(typeof(Encyclopedia), "AfterLoad", System.Type.EmptyTypes), postfix: new HarmonyMethod(typeof(Online), nameof(NumberLast)));
            h.Patch(AccessTools.Method(typeof(FactionHQ), "OnMissionLoad"), postfix: new HarmonyMethod(typeof(Online), nameof(Announce)));
            foreach (var m in new[] { AccessTools.Method(typeof(AircraftInventoryMenu), "Initialize"), AccessTools.Method(typeof(ContributeToFaction), "RefreshAircraftList") })
                h.Patch(m, prefix: new HarmonyMethod(typeof(Online), nameof(Hide)), finalizer: new HarmonyMethod(typeof(Online), nameof(Unhide)));
        }

        // Players and servers name every unit, weapon and faction by its place in one long list. The Goliath goes last, so nothing of the game's own moves.
        public static void NumberLast(Encyclopedia __instance)
        {
            var all = __instance.IndexLookup; if (Builder.Def == null || !all.Remove(Builder.Def)) return;
            all.Add(Builder.Def); for (int i = 0; i < all.Count; i++) all[i].LookupIndex = i;
        }

        public static void Announce(FactionHQ __instance)
        {
            if (Builder.Def != null && __instance.IsServer && !__instance.restrictedAircraft.Contains(Mark)) { __instance.restrictedAircraft.Add(Mark); __instance.restrictedAircraft.Add(Greet.Mark); }
        }

        // False only while playing on someone else's server that doesn't have the Goliath.
        public static bool Offered
        {
            get
            {
                var n = NetworkManagerNuclearOption.i; if (n == null || n.Server.Active || !n.Client.Active) return true;
                return FactionRegistry.GetAllHQs().Any(q => q != null && q.restrictedAircraft != null && q.restrictedAircraft.Contains(Mark));
            }
        }

        public static void Hide(ref bool __state) { __state = Builder.Def != null && !Offered && Encyclopedia.i.aircraft.Remove(Builder.Def); }
        public static void Unhide(bool __state) { if (__state) Encyclopedia.i.aircraft.Add(Builder.Def); }
    }
}
