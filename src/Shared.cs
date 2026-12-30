using System;
using HarmonyLib;

namespace HeavyLift
{
    // The game counts every kind of unit per side and sends those lists to everyone who joins. A kind the other player doesn't have breaks the whole side for them:
    // no side to pick, nothing to fly. So in the shared lists a Goliath goes down as a Tarantula, with the Goliath's own price and crew.
    static class Shared
    {
        public static void Fit(Harmony h)
        {
            foreach (var n in new[] { "NewUnit", "LostUnit", "TransferOut" })
                h.Patch(AccessTools.Method(typeof(MissionStatsTracker), n), prefix: new HarmonyMethod(typeof(Shared), nameof(As)), finalizer: new HarmonyMethod(typeof(Shared), nameof(Back)));
            foreach (var n in new[] { "ModifyUnitSupply", "AddSupplyUnit" })
                h.Patch(AccessTools.Method(typeof(FactionHQ), n), prefix: new HarmonyMethod(typeof(Shared), nameof(Stock)));
        }
        public struct Kept { public bool on; public float value, crew; }
        public static void As(Unit unit, ref Kept __state)
        {
            __state = default; if (unit == null || Builder.Def == null || unit.definition != Builder.Def) return;
            var d = Builder.HullDef; __state = new Kept { on = true, value = d.value, crew = d.manpower }; d.value = Builder.Def.value; d.manpower = Builder.Def.manpower; unit.definition = d;
        }
        public static void Back(Unit unit, Kept __state)
        {
            if (!__state.on) return; var d = Builder.HullDef; d.value = __state.value; d.manpower = __state.crew; unit.definition = Builder.Def;
        }
        // A Goliath handed back to its side is kept there as a Tarantula.
        public static void Stock(ref UnitDefinition unitDefinition) { if (Builder.Def != null && unitDefinition == Builder.Def) unitDefinition = Builder.HullDef; }
    }
}
