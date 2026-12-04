using System.Runtime.CompilerServices;
using EFT;
using EFT.HealthSystem;
using EFTEffectManager;
using UnityEngine;

namespace BringBackConcussion.Emf
{
    public interface IBbcHearingLoss : IHealthEffect
    {
    }

    public interface IBbcPanic : IHealthEffect
    {
    }

    public sealed class BbcHearingLoss : ActiveHealthController.Effect, IBbcHearingLoss, IEffectTriggersUIPanel
    {
    }

    public sealed class BbcPanic : ActiveHealthController.Effect, IBbcPanic, IEffectTriggersUIPanel
    {
    }

    internal static class EmfEffects
    {
        private static readonly Color TipGray = new Color(0.35f, 0.35f, 0.35f);

        // Keep these as object
        private static object _hearingLoss;
        private static object _panic;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool RegisterHearingLoss()
        {
            var options = new EffectOptions
            {
                DisplayName = "Hearing loss",
                Description = "Everything sounds very muffled and echo-y. You feel irritated. This may take a bit.",
                DescriptionColor = TipGray,
                IconFilePath = "Resources/HearingLoss.png",
                DelayTime = 0f,
                WorkTime = float.PositiveInfinity,
                ResidueTime = 0f,
                RemoveOnBodyPartDestroyed = false,
                PersistAcrossRaids = false,
                NetworkEffectType = typeof(NetworkEffects.BbcHearingLoss)
            };

            options.SkillBuffs[ESkillId.Perception] = -10;
            options.SkillBuffs[ESkillId.StressResistance] = -5;

            _hearingLoss = EffectsManager.RegisterEffect<BbcHearingLoss>(typeof(Plugin).Assembly, options);

            return _hearingLoss != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool RegisterPanic()
        {
            _panic = EffectsManager.RegisterEffect<BbcPanic>(typeof(Plugin).Assembly, new EffectOptions
            {
                DisplayName = "Panic",
                Description = "Recent explosion almost killing you left your hands shaking.",
                DescriptionColor = TipGray,
                IconFilePath = "Resources/Panic.png",
                DelayTime = 0f,
                WorkTime = float.PositiveInfinity,
                ResidueTime = 0f,
                RemoveOnBodyPartDestroyed = false,
                PersistAcrossRaids = false,
                NetworkEffectType = typeof(NetworkEffects.BbcPanic)
            });

            return _panic != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool AddHearingLoss(ActiveHealthController health)
        {
            return _hearingLoss is EffectRegistration hearingLoss && hearingLoss.Add(health, EBodyPart.Head);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void RemoveHearingLoss(ActiveHealthController health)
        {
            if (_hearingLoss is EffectRegistration hearingLoss)
            {
                hearingLoss.Remove(health, EBodyPart.Head);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool AddPanic(ActiveHealthController health)
        {
            return _panic is EffectRegistration panic && panic.Add(health, EBodyPart.Head);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool HasPanic(ActiveHealthController health)
        {
            return _panic is EffectRegistration panic && panic.FindExisting(health, EBodyPart.Head) != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void RemovePanic(ActiveHealthController health)
        {
            if (_panic is EffectRegistration panic)
            {
                panic.Remove(health, EBodyPart.Head);
            }
        }
    }
}

namespace BringBackConcussion.Emf.NetworkEffects
{
    public sealed class BbcHearingLoss : NetworkHealthController.Effect, IBbcHearingLoss, IEffectTriggersUIPanel
    {
    }

    public sealed class BbcPanic : NetworkHealthController.Effect, IBbcPanic, IEffectTriggersUIPanel
    {
    }
}
