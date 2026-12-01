using System.Collections;
using BringBackConcussion.Emf;
using EFT;
using EFT.HealthSystem;
using UnityEngine;

namespace BringBackConcussion.Patches
{
    internal static class PanicHandler
    {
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
            if (!EmfSupport.TryAddPanic(health))
            {
                health.AddEffect<ActiveHealthController.PanicEffect>(EBodyPart.Head, delayTime: 0f, workTime: null);
            }

            health.AddEffect<ActiveHealthController.MisfireEffect>(EBodyPart.Head, delayTime: 0f, workTime: null);

            player.StartCoroutine(RemoveAfterDelay(health));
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
