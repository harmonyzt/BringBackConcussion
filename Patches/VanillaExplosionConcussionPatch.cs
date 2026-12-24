using System.Reflection;
using EFT;
using EFT.HealthSystem;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace BringBackConcussion.Patches
{
    /// <summary>
    /// Marks the time spent inside BSG's explosion code.
    /// Game frames are native under IL2CPP, so the stack can't tell us who called DoContusion
    /// </summary>
    internal class ExplosionScopePatch : ModulePatch
    {
        // A counter because one explosion can set off another
        internal static int Depth;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ExplosionSharedMethods), nameof(ExplosionSharedMethods.Explosion));
        }

        [PatchPrefix]
        public static void PatchPrefix()
        {
            Depth++;
        }

        [PatchFinalizer]
        public static void PatchFinalizer()
        {
            Depth--;
        }
    }

    /// <summary>
    /// Blocks BSG's own explosion contusion due our custom proximity shit
    /// </summary>
    internal class VanillaExplosionConcussionPatch : ModulePatch
    {
        private static bool _ours;

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ActiveHealthController), nameof(ActiveHealthController.DoContusion));
        }

        // Every contusion from this mod goes through here, so it never blocks itself
        internal static void Contuse(ActiveHealthController healthController)
        {
            _ours = true;

            try
            {
                healthController.DoContusion(Plugin.ConcussionDuration.Value, Plugin.ConcussionStrength.Value);
            }
            finally
            {
                _ours = false;
            }
        }

        [PatchPrefix]
        public static bool PatchPrefix(ActiveHealthController __instance)
        {
            if (_ours || ExplosionScopePatch.Depth == 0 || !Plugin.ExplosionConcussion.Value)
                return true;

            // Only apply to local player
            Player player = __instance.Player;
            if (player == null || !player.IsYourPlayer)
                return true;

            if (Plugin.VerboseLogging.Value)
            {
                Logger.LogInfo("[Bring Back Concussion] Suppressed vanilla explosion contusion");
            }

            return false;
        }
    }
}
