using System;
using BepInEx.Bootstrap;
using EFT;
using EFT.HealthSystem;

namespace BringBackConcussion.Emf
{
    [Flags]
    internal enum HearingLossSource
    {
        None = 0,
        Explosion = 1,
        Gunshot = 2,
    }

    internal static class EmfSupport
    {
        internal const string FrameworkGuid = "com.eft.effectmanager";

        internal static bool HearingLossRegistered { get; private set; }
        internal static bool EarDamageRegistered { get; private set; }
        internal static bool PanicRegistered { get; private set; }
        internal static bool FastVignetteAvailable { get; private set; }
        internal static bool BlurAvailable { get; private set; }

        private static HearingLossSource _hearingLossSources;
        private static Player _hearingLossPlayer;

        private static bool _earDamageActive;
        private static Player _earDamagePlayer;
        private static bool _earDamageAddWarned;

        internal static void Init()
        {
            if (!Chainloader.PluginInfos.ContainsKey(FrameworkGuid))
            {
                //Plugin.LOGSource.LogInfo("Effects Manager Framework not found.");

                return;
            }

            try
            {
                FastVignetteAvailable = Chainloader.PluginInfos[FrameworkGuid].Instance.GetType().Assembly
                    .GetType("EFTEffectManager.FastVignette") != null;
            }
            catch (Exception)
            {
                FastVignetteAvailable = false;
            }

            try
            {
                BlurAvailable = Chainloader.PluginInfos[FrameworkGuid].Instance.GetType().Assembly
                    .GetType("EFTEffectManager.BlurEdges") != null;
            }
            catch (Exception)
            {
                BlurAvailable = false;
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
                EarDamageRegistered = EmfEffects.RegisterEarDamage();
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
            SetHearingLoss(player, HearingLossSource.Explosion, true);
        }

        internal static void StopHearingLoss(Player player)
        {
            SetHearingLoss(player, HearingLossSource.Explosion, false);
        }

        // Add/remove the hearing loss
        internal static bool SetHearingLoss(Player player, HearingLossSource source, bool active)
        {
            if (!HearingLossRegistered || player == null || source == HearingLossSource.None)
            {
                return false;
            }

            // new raid = new player object
            if (!ReferenceEquals(_hearingLossPlayer, player))
            {
                _hearingLossPlayer = player;
                _hearingLossSources = HearingLossSource.None;
            }

            HearingLossSource before = _hearingLossSources;
            _hearingLossSources = active ? before | source : before & ~source;

            if (before == _hearingLossSources)
            {
                return _hearingLossSources != HearingLossSource.None;
            }

            try
            {
                if (before == HearingLossSource.None)
                {
                    if (!EmfEffects.AddHearingLoss(player.ActiveHealthController) && Plugin.VerboseLogging.Value)
                    {
                        Plugin.LOGSource.LogInfo("Hearing loss was not added.");
                    }
                }
                else if (_hearingLossSources == HearingLossSource.None)
                {
                    EmfEffects.RemoveHearingLoss(player.ActiveHealthController);
                }
            }
            catch (Exception e)
            {
                // yup
            }

            return _hearingLossSources != HearingLossSource.None;
        }
        
        // Add/remove Ear Damage effect
        internal static bool SetEarDamage(Player player, bool active)
        {
            if (!EarDamageRegistered || player == null)
            {
                return false;
            }

            if (!ReferenceEquals(_earDamagePlayer, player))
            {
                _earDamagePlayer = player;
                _earDamageActive = false;
                _earDamageAddWarned = false;
            }

            if (!active)
            {
                if (_earDamageActive)
                {
                    _earDamageActive = false;

                    try
                    {
                        EmfEffects.RemoveEarDamage(player.ActiveHealthController);
                    }
                    catch (Exception e)
                    {
                        // yup
                    }
                }

                return false;
            }

            if (_earDamageActive)
            {
                return true;
            }

            try
            {
                _earDamageActive = EmfEffects.AddEarDamage(player.ActiveHealthController);

                if (_earDamageActive)
                {
                    _earDamageAddWarned = false;
                }
                else if (!_earDamageAddWarned)
                {
                    _earDamageAddWarned = true;

                    if (Plugin.VerboseLogging.Value)
                    {
                        Plugin.LOGSource.LogInfo("Ear damage was not added.");
                    }
                }
            }
            catch (Exception e)
            {
                _earDamageActive = false;
            }

            return _earDamageActive;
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
                // This should never fail. And by never I mean never. There is possibly no way I have no safe guards down at EMF.
                // And if it does somehow fail, let the Zeus strike me down from within.
            }
        }

        /// <summary>
        /// Drives the EMF gunshot vignette. Strength is the current muffle level, 0..1.
        /// Does nothing when EMF or FastVignette is unavailable.
        /// </summary>
        internal static void UpdateGunshotVignette(float strength)
        {
            if (!FastVignetteAvailable)
            {
                return;
            }

            try
            {
                EmfEffects.UpdateGunshotVignette(strength);
            }
            catch (Exception)
            {
                // The framework is optional - never let a visual helper break the mod.
            }
        }

        internal static void StopGunshotVignette()
        {
            if (!FastVignetteAvailable)
            {
                return;
            }

            try
            {
                EmfEffects.StopGunshotVignette();
            }
            catch (Exception)
            {
                // The framework is optional - never let a visual helper break the mod.
            }
        }

        /// <summary>
        /// Drives the EMF gunshot edge blur. Strength is the current muffle level, 0..1.
        /// Does nothing when EMF or BlurEdges is unavailable.
        /// </summary>
        internal static void UpdateGunshotBlur(float strength, float blurSize)
        {
            if (!BlurAvailable)
            {
                return;
            }

            try
            {
                EmfEffects.UpdateGunshotBlur(strength, blurSize);
            }
            catch (Exception)
            {
                // The framework is optional - never let a visual helper break the mod.
            }
        }

        internal static void StopGunshotBlur()
        {
            if (!BlurAvailable)
            {
                return;
            }

            try
            {
                EmfEffects.StopGunshotBlur();
            }
            catch (Exception)
            {
                // The framework is optional - never let a visual helper break the mod.
            }
        }
    }
}
