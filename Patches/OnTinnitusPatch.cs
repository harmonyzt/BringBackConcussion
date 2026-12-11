using System.Reflection;
using EFT;
using EFT.HealthSystem;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace BringBackConcussion.Patches
{
    /// <summary>
    /// SPT 5.0 it is now ContusionHearingAccumulator, which drives TinnitusHearingEffect
    /// </summary>
    public class OnTinnitusPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(EffectsController.ContusionHearingAccumulator), nameof(EffectsController.ContusionHearingAccumulator.AddEffect),
                new[] { typeof(IHealthEffect) });
        }

        [PatchPrefix]
        private static bool Prefix(EffectsController.ContusionHearingAccumulator __instance, IHealthEffect effect)
        {
            Player player = __instance?._controller?.player;

            // Only the local player should get tinnitus.
            if (player == null || !player.IsYourPlayer)
            {
                if (Plugin.VerboseLogging.Value)
                {
                    Logger.LogInfo("[Bring Back Concussion] Skipping tinnitus for non-local player.");
                }

                return false;
            }

            bool ignoreEquipment = Plugin.IgnoreTinnitusEquipmentChecks.Value;

            // Tinnitus is disabled.
            if (!Plugin.TinnitusEffect.Value)
            {
                return false;
            }

            // Mitigate tinnitus at all costs if you got contused and flashed at the same time.
            if (Plugin.MiscMitigateGrenadeFlashTinnitus.Value && IsFlashed(player))
            {
                if (Plugin.VerboseLogging.Value)
                {
                    Logger.LogInfo("[Bring Back Concussion] Tinnitus suppressed while flashed.");
                }

                return false;
            }

            // Force the ring
            if (ignoreEquipment)
            {
                ForceTinnitus(__instance, effect);

                return false;
            }

            // Let fire normally
            return true;
        }

        private static void ForceTinnitus(EffectsController.ContusionHearingAccumulator accumulator, IHealthEffect effect)
        {
            try
            {
                try
                {
                    var active = accumulator.ActiveEffects;
                    if (active != null && !active.Contains(effect))
                    {
                        active.Add(effect);
                    }

                    accumulator.Enabled = true;
                    accumulator.UpdateAmount();
                }
                catch (System.Exception e)
                {
                    Logger.LogError($"[Bring Back Concussion] Tinnitus accumulator update error: {e}");
                }

                var hearing = accumulator._hearingEffect;
                if (hearing == null)
                    return;

                float duration = effect.WorkStateTime;
                if (duration <= 0f)
                    duration = Plugin.ConcussionDuration.Value;

                hearing.SetDuration(duration);
                hearing.Enable(0f);

                if (Plugin.VerboseLogging.Value)
                {
                    Logger.LogInfo($"[Bring Back Concussion] Starting tinnitus for {duration:F2}s (equipment checks ignored)");
                }
            }
            catch (System.Exception e)
            {
                Logger.LogError($"[Bring Back Concussion] ForceTinnitus error: {e}");
            }
        }

        // Check whether the player is currently flashed
        internal static bool IsFlashed(Player player)
        {
            ActiveHealthController healthController = player.ActiveHealthController;
            if (healthController == null)
            {
                return false;
            }

            ActiveHealthController.Stun stun = healthController.FindActiveEffect<ActiveHealthController.Stun>(EBodyPart.Head);

            return stun != null && stun.Strength > 0f;
        }
    }
}
