using System.Reflection;
using EFT;
using EFT.InventoryLogic;
using HarmonyLib;
using SPTushonka.Reflection.Patching;

namespace BringBackConcussion.Patches
{
    internal class GunshotSoundCutoffPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod()
        {
            return AccessTools.Method(typeof(Player.FirearmController), "Shot", new[] { typeof(Weapon), typeof(Ammo), typeof(int), typeof(bool) });
        }

        [PatchPostfix]
        private static void Postfix(Player.FirearmController __instance, Ammo ammo)
        {
            if (__instance == null)
            {
                return;
            }

            Player shooter = __instance._player;
            if (shooter == null)
            {
                return;
            }

            GunshotSoundCutoff.OnGunshot(shooter, ammo, __instance.IsSilenced);
        }
    }
}
