//
//  Brought by WO (Winter Outbreak)
//

using System;
using System.Collections;
using BringBackConcussion.Audio;
using BringBackConcussion.Emf;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using UnityEngine;

namespace BringBackConcussion.Patches
{
    internal static class GunshotSoundCutoff
    {
        // Time before
        private const float DeathFadeTime = 1.5f;

        private static float _amount;

        // Shots add to this, time slowly removes
        // TODO: Not really a tinnitus anymore, but muffle. But oh well, now it's tinnitus.
        private static float _tinnitusSeconds;

        private static bool _earDamageActive;
        private static bool _hearingLossActive;
        private static Coroutine _routine;
        private static Player _player;

        internal static void OnGunshot(Player shooter, Ammo ammo, bool silenced)
        {
            if (!Plugin.GunshotSoundMuffle.Value || shooter == null || Plugin.Instance == null)
            {
                return;
            }

            Player local = Singleton<GameWorld>.Instance?.MainPlayer;

            // Dead ears don't take more damage
            if (local == null || !local.IsYourPlayer || local.IsAI || local.ActiveHealthController == null || !local.ActiveHealthController.IsAlive)
            {
                return;
            }

            bool self = ReferenceEquals(shooter, local);
            float radius = Plugin.GunshotHearingRadius.Value;
            float distance = self ? 0f : Vector3.Distance(local.Position, shooter.Position);

            if (!self && distance > radius)
            {
                return;
            }

            // Our shots are always point blank
            float falloff = self ? 1f : Mathf.Clamp01(1f - distance / radius);
            falloff *= falloff;

            float environment = local.Environment == EnvironmentType.Indoor ? Plugin.GunshotIndoorMultiplier.Value : Plugin.GunshotOutdoorMultiplier.Value;
            float protection = HasHeadphones(local) ? Plugin.GunshotProtectionMultiplier.Value : 1f;
            float gain = Plugin.GunshotMufflePerShot.Value * (self ? Plugin.GunshotOwnShotMultiplier.Value : 1f) * falloff * environment * protection;

            float caliberFactor = CaliberFactor(ammo, out string caliberName);
            gain *= caliberFactor;

            if (silenced)
            {
                gain *= Plugin.GunshotSilencedMultiplier.Value;
            }

            if (gain <= 0f)
            {
                return;
            }

            if (Plugin.VerboseLogging.Value)
            {
                Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Gunshot muffle +{gain:F4} (caliber {caliberName} x{caliberFactor:F2})");
            }

            _player = local;
            _amount = Mathf.Clamp01(_amount + gain);

            UpdateHearingLoss(local);

            if (IsFullyMuffled())
            {
                AddTinnitus(local, falloff);
                UpdateEarDamage(local);
            }

            HearingMixer.SetGunshot(_amount);
            UpdateVisuals();

            if (_routine == null)
            {
                _routine = Plugin.Instance.StartCoroutine(DecayRoutine());
            }
        }

        // Compare after Muffle Level, since that is what the mixer actually plays
        internal static bool IsFullyMuffled()
        {
            return _amount * Plugin.MuffleLevel.Value >= Plugin.RingStartMuffle.Value;
        }

        /// Muffle mult for the ammo that was fired + muzzle speed and ammo weight
        private static float CaliberFactor(Ammo ammo, out string caliberName)
        {
            caliberName = "?";

            if (!Plugin.GunshotCaliberScaling.Value || ammo == null)
            {
                return 1f;
            }

            try
            {
                AmmoTemplate template = ammo.AmmoTemplate;
                if (template == null)
                {
                    return 1f;
                }

                string caliber = string.IsNullOrEmpty(template.Caliber) ? string.Empty : template.Caliber.Replace("Caliber", string.Empty);

                if (!string.IsNullOrEmpty(caliber))
                {
                    caliberName = caliber;
                }

                float mass = ammo.BulletMassGram;
                float speed = ammo.GetBulletSpeed;
                if (mass <= 0f || speed <= 0f || float.IsNaN(mass) || float.IsNaN(speed))
                {
                    return 1f;
                }

                float reference = Mathf.Max(1f, Plugin.CaliberEnergyReference.Value);
                float energy = 0.5f * (mass / 1000f) * speed * speed;
                float factor = Mathf.Pow(energy / reference, Plugin.CaliberEnergyPower.Value);

                float min = Plugin.CaliberMinMultiplier.Value;
                float max = Plugin.CaliberMaxMultiplier.Value;
                if (max < min)
                {
                    (min, max) = (max, min);
                }

                return Mathf.Clamp(factor, min, max);
            }
            catch (Exception)
            {
                return 1f;
            }
        }

        /// <summary>
        /// Vignette and Blur using EMF helpers (1.2.0)
        /// </summary>
        private static void UpdateVisuals()
        {
            float muffle = Mathf.Clamp01(_amount * Plugin.MuffleLevel.Value);

            if (Plugin.GunshotVignette.Value && EmfSupport.FastVignetteAvailable)
            {
                EmfSupport.UpdateGunshotVignette(muffle * Mathf.Clamp01(Plugin.GunshotVignetteStrength.Value));
            }
            else
            {
                EmfSupport.StopGunshotVignette();
            }

            if (Plugin.GunshotBlur.Value && EmfSupport.BlurAvailable)
            {
                EmfSupport.UpdateGunshotBlur(muffle * Mathf.Clamp01(Plugin.GunshotBlurStrength.Value), Mathf.Clamp01(Plugin.GunshotBlurSize.Value));
            }
            else
            {
                EmfSupport.StopGunshotBlur();
            }
        }

        private static void AddTinnitus(Player player, float strength)
        {
            if (!Plugin.TinnitusEffect.Value)
            {
                LogTinnitusSkipped("Tinnitus Effect is disabled");
                return;
            }

            // Respect the same mitigations as explosion tinnitus.
            if (Plugin.MiscMitigateGrenadeFlashTinnitus.Value && OnTinnitusPatch.IsFlashed(player))
            {
                LogTinnitusSkipped("player is flashed");
                return;
            }

            if (!Plugin.IgnoreTinnitusEquipmentChecks.Value && HasHeadphones(player))
            {
                LogTinnitusSkipped("player is wearing headset");
                return;
            }

            float added = Plugin.GunshotTinnitusDurationPerShot.Value * Mathf.Clamp01(strength);
            _tinnitusSeconds = Mathf.Min(_tinnitusSeconds + added, Plugin.GunshotTinnitusMaxDuration.Value);

            if (_tinnitusSeconds <= 0f)
            {
                return;
            }

            BrownianNoise.Preload();
            BrownianNoise.SetTarget(NoiseVolume());
            BrownianNoise.Tick();

            if (Plugin.VerboseLogging.Value)
            {
                Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Gunshot ring {_tinnitusSeconds:F1}s (muffle {_amount:F2})");
            }
        }

        private static float NoiseVolume()
        {
            // Grows a little with every shot and tapers off the same way as the ring drains.
            float level = Mathf.Clamp01(_tinnitusSeconds / Plugin.RingRampSeconds.Value);

            return Plugin.GunshotTinnitusVolume.Value * Mathf.SmoothStep(0f, 1f, level);
        }

        private static void UpdateHearingLoss(Player player)
        {
            float threshold = Plugin.GunshotTinnitusThreshold.Value;

            if (!_hearingLossActive && _amount >= threshold)
            {
                _hearingLossActive = EmfSupport.SetHearingLoss(player, HearingLossSource.Gunshot, true);

                if (_hearingLossActive && Plugin.VerboseLogging.Value)
                {
                    Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Hearing loss effect on (muffle {_amount:F2}).");
                }
            }
            else if (_hearingLossActive && _amount < threshold * 0.75f)
            {
                _hearingLossActive = false;
                EmfSupport.SetHearingLoss(player, HearingLossSource.Gunshot, false);

                if (Plugin.VerboseLogging.Value)
                {
                    Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Hearing loss effect off (muffle {_amount:F2}).");
                }
            }
        }

        /// <summary>
        /// Ear damage is shown only while the brownian ring is actually audible
        /// </summary>
        private static void UpdateEarDamage(Player player)
        {
            bool audible = BrownianNoise.IsAudible;

            if (!_earDamageActive && audible)
            {
                _earDamageActive = EmfSupport.SetEarDamage(player, true);

                if (_earDamageActive && Plugin.VerboseLogging.Value)
                {
                    Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Ear damage effect on (ring {_tinnitusSeconds:F1}s).");
                }
            }
            else if (_earDamageActive && !audible)
            {
                _earDamageActive = false;
                EmfSupport.SetEarDamage(player, false);

                if (Plugin.VerboseLogging.Value)
                {
                    Plugin.LOGSource.LogInfo("[Bring Back Concussion] Ear damage effect off.");
                }
            }
        }

        private static void LogTinnitusSkipped(string reason)
        {
            if (Plugin.VerboseLogging.Value)
            {
                Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Gunshot suppressed: {reason} (muffle {_amount:F2})");
            }
        }

        private static IEnumerator DecayRoutine()
        {
            while (true)
            {
                if (!Plugin.GunshotSoundMuffle.Value || _player == null || _player.ActiveHealthController == null)
                {
                    Reset();
                    yield break;
                }

                if (!_player.ActiveHealthController.IsAlive)
                {
                    yield return DeathFade();
                    yield break;
                }

                float deltaTime = Time.deltaTime;
                _amount = Mathf.Max(0f, _amount - Plugin.GunshotMuffleRecovery.Value * deltaTime);

                if (_amount > 0f)
                {
                    HearingMixer.SetGunshot(_amount);
                }
                else
                {
                    HearingMixer.ResetGunshot();
                }

                UpdateVisuals();
                UpdateHearingLoss(_player);

                if (_tinnitusSeconds > 0f)
                {
                    _tinnitusSeconds = Plugin.TinnitusEffect.Value ? Mathf.Max(0f, _tinnitusSeconds - deltaTime) : 0f;
                }

                BrownianNoise.SetTarget(_tinnitusSeconds > 0f ? NoiseVolume() : 0f);
                BrownianNoise.Tick();
                UpdateEarDamage(_player);

                // Let the noise fade all the way out before tearing everything down
                if (_amount <= 0f && _tinnitusSeconds <= 0f && !BrownianNoise.IsPlaying)
                {
                    Reset();
                    yield break;
                }

                yield return new WaitForEndOfFrame();
            }
        }

        private static IEnumerator DeathFade()
        {
            float start = _amount;
            float elapsed = 0f;

            _tinnitusSeconds = 0f;
            BrownianNoise.SetTarget(0f);

            // muffle over DeathFadeTime. Stop if the raid stops (duh)
            while ((elapsed < DeathFadeTime || BrownianNoise.IsPlaying) && _player != null)
            {
                elapsed += Time.deltaTime;
                _amount = Mathf.Lerp(start, 0f, elapsed / DeathFadeTime);

                if (_amount > 0f)
                {
                    HearingMixer.SetGunshot(_amount);
                }
                else
                {
                    HearingMixer.ResetGunshot();
                }

                UpdateVisuals();
                BrownianNoise.Tick();

                yield return new WaitForEndOfFrame();
            }

            Reset();
        }

        private static void Reset()
        {
            if (_earDamageActive)
            {
                _earDamageActive = false;
                EmfSupport.SetEarDamage(_player, false);
            }

            if (_hearingLossActive)
            {
                _hearingLossActive = false;
                EmfSupport.SetHearingLoss(_player, HearingLossSource.Gunshot, false);
            }

            BrownianNoise.StopImmediate();
            EmfSupport.StopGunshotVignette();
            EmfSupport.StopGunshotBlur();

            _amount = 0f;
            _tinnitusSeconds = 0f;
            _player = null;
            _routine = null;

            HearingMixer.ResetGunshot();
        }

        private static bool HasHeadphones(Player player)
        {
            return player.Equipment != null && player.Equipment.GetSlot(EquipmentSlot.Earpiece).ContainedItem is Headphones;
        }
    }
}
