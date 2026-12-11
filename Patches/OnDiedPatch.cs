using System;
using System.Reflection;
using EFT;
using EFT.HealthSystem;
using EFT.Ballistics;
using Comfort.Common;
using HarmonyLib;
using Il2CppSystems.Effects;
using SPTushonka.Reflection.Patching;

namespace BringBackConcussion.Patches
{
    public class OnDiedPatch : ModulePatch
    {
        // Due to whatever reason this method triggering two times we use timers for deaths
        private static bool _soundPlayed;
        private static DateTime _lastPlayTime = DateTime.MinValue;
        private static readonly TimeSpan CooldownTime = TimeSpan.FromSeconds(10);

        private static Effects _cachedEffectsInstance;

        private static readonly MaterialType[] HeadshotMaterials = { MaterialType.Helmet, MaterialType.GlassVisor, MaterialType.HelmetRicochet };

        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(ActiveHealthController), nameof(ActiveHealthController.Kill));
        }

        [PatchPrefix]
        private static void Prefix(ActiveHealthController __instance, EDamageType damageType)
        {
            try
            {
                // Allow AI to die normally
                Player player = __instance.Player;
                if (player == null || player.IsAI || !player.IsYourPlayer)
                    return;

                // Check cooldown
                if (_soundPlayed && DateTime.Now - _lastPlayTime < CooldownTime)
                {
                    return;
                }

                // Reset the flag
                if (DateTime.Now - _lastPlayTime >= CooldownTime)
                {
                    _soundPlayed = false;
                }

                // Headshotted into death
                // BSGs headshots on death didn't track whether the helmet was equipped, so I am freeing myself from another 5 hour torture :kekw:
                if (damageType is EDamageType.Bullet or EDamageType.Sniper && Plugin.EnableHSSound.Value && __instance.GetBodyPartHealth(EBodyPart.Head, true).Current < 1)
                {
                    // Get effects instance
                    var effectsInstance = GetEffectsInstance();
                    if (!effectsInstance)
                    {
                        Logger.LogError("[Bring Back Concussion] Effects instance not found!");
                    }
                    else
                    {
                        // Get the material field
                        int randomIndex = UnityEngine.Random.Range(0, HeadshotMaterials.Length);
                        MaterialType selectedMaterial = HeadshotMaterials[randomIndex];

                        if (!Plugin.MiscPickRandomSound.Value)
                        {
                            selectedMaterial = MaterialType.GlassVisor;
                        }

                        effectsInstance.EmitPlayerSoundOnly(selectedMaterial, player, 2.0f, null);
                        _lastPlayTime = DateTime.Now;

                        // Logger.LogInfo($"[Bring Back Concussion] Selected sound index: {randomIndex}, Name: {selectedSound.name}");
                    }
                }
            }
            catch (Exception e)
            {
                Logger.LogError($"[Bring Back Concussion] OnDiedPatch error: {e.Message}");
            }
        }

        private static Effects GetEffectsInstance()
        {
            try
            {
                if (_cachedEffectsInstance != null)
                {
                    return _cachedEffectsInstance;
                }

                _cachedEffectsInstance = Singleton<Effects>.Instance;
                return _cachedEffectsInstance;
            }
            catch (Exception e)
            {
                Logger.LogError($"[Bring Back Concussion] GetEffectsInstance error: {e.Message}");
            }

            return null;
        }
    }
}
