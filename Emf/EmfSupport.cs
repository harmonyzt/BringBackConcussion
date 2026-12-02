using System;
using BepInEx.Bootstrap;
using EFT;
using EFT.HealthSystem;

namespace BringBackConcussion.Emf
{
    internal static class EmfSupport
    {
        internal const string FrameworkGuid = "com.eft.effectmanager";

        internal static bool HearingLossRegistered { get; private set; }
        internal static bool PanicRegistered { get; private set; }

        internal static void Init()
        {
            if (!Chainloader.PluginInfos.ContainsKey(FrameworkGuid))
            {
                //Plugin.LOGSource.LogInfo("Effects Manager Framework not found.");

                return;
            }

            try
            {
                HearingLossRegistered = EmfEffects.RegisterHearingLoss();
            }
            catch (Exception e)
            {
                // yes
            }

            try
            {
                PanicRegistered = EmfEffects.RegisterPanic();
            }
            catch (Exception e)
            {
                // yes
            }
        }

        internal static void StartHearingLoss(Player player)
        {
            if (!HearingLossRegistered || player == null)
            {
                return;
            }

            try
            {
                if (!EmfEffects.AddHearingLoss(player.ActiveHealthController) && Plugin.VerboseLogging.Value)
                {
                    Plugin.LOGSource.LogInfo("Hearing loss was not added (not in a raid, or already dead).");
                }
            }
            catch (Exception e)
            {
                // yup
            }
        }

        internal static void StopHearingLoss(Player player)
        {
            if (!HearingLossRegistered || player == null)
            {
                return;
            }

            try
            {
                EmfEffects.RemoveHearingLoss(player.ActiveHealthController);
            }
            catch (Exception e)
            {
                // aha
            }
        }

        // False means do it the EFT way
        internal static bool TryAddPanic(ActiveHealthController health)
        {
            if (!PanicRegistered)
            {
                return false;
            }

            try
            {
                return EmfEffects.AddPanic(health);
            }
            catch (Exception e)
            {
                return false;
            }
        }

        internal static bool HasPanic(ActiveHealthController health)
        {
            if (!PanicRegistered)
            {
                return false;
            }

            try
            {
                return EmfEffects.HasPanic(health);
            }
            catch
            {
                return false;
            }
        }

        internal static void RemovePanic(ActiveHealthController health)
        {
            if (!PanicRegistered)
            {
                return;
            }

            try
            {
                EmfEffects.RemovePanic(health);
            }
            catch (Exception e)
            {
                // wow hi
            }
        }
    }
}
