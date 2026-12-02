using System.Collections;
using BringBackConcussion.Emf;
using EFT;
using EFT.HealthSystem;
using UnityEngine;

namespace BringBackConcussion.Patches
{
    /// <summary>
    /// Panic plus the gun jamming that comes with it. Uses the Effects Manager Framework effect when it is
    /// installed, otherwise the vanilla one. Jamming is always the vanilla misfire effect.
    /// </summary>
    internal static class PanicHandler
    {
        private static readonly SkillManager.SkillAction PanicSkillAction = new SkillManager.SkillAction();

        internal static bool IsActive(ActiveHealthController health)
        {
            if (EmfSupport.HasPanic(health))
            {
                return true;
            }

            return health.FindExistingEffect<ActiveHealthController.PanicEffect>(EBodyPart.Head) != null;
        }

        internal static void Apply(Player player, ActiveHealthController health)
        {
            bool wasPanicking = IsActive(health);

            if (!EmfSupport.TryAddPanic(health))
            {
                health.AddEffect<ActiveHealthController.PanicEffect>(EBodyPart.Head, delayTime: 0f, workTime: null);
            }

            health.AddEffect<ActiveHealthController.MisfireEffect>(EBodyPart.Head, delayTime: 0f, workTime: null);

            player.StartCoroutine(RemoveAfterDelay(health));

            // Every way of panicking pays out, not just head hits
            float xp = Plugin.PanicStressResistanceXp.Value;
            if (xp > 0f && !wasPanicking && IsActive(health) && player.Skills?.StressResistance != null)
            {
                player.Skills.StressResistance.OnTrigger(PanicSkillAction, xp);
            }
        }

        internal static IEnumerator RemoveAfterDelay(ActiveHealthController health)
        {
            yield return new WaitForSeconds(Random.Range(5f, 8f));

            EmfSupport.RemovePanic(health);
            health.RemoveEffect<ActiveHealthController.PanicEffect>(EBodyPart.Head);
            health.RemoveEffect<ActiveHealthController.MisfireEffect>(EBodyPart.Head);
        }
    }
}
