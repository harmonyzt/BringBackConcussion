using System.Runtime.CompilerServices;
using EFT;
using EFT.HealthSystem;
using EFTEffectManager;
using UnityEngine;

namespace BringBackConcussion.Emf
{
    // Marker interfaces. EFT matches effects by class name and marker, so the network copies below must agree.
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

        private static EffectRegistration _hearingLoss;
        private static EffectRegistration _panic;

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
            return _hearingLoss.Add(health, EBodyPart.Head);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void RemoveHearingLoss(ActiveHealthController health)
        {
            _hearingLoss.Remove(health, EBodyPart.Head);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool AddPanic(ActiveHealthController health)
        {
            return _panic.Add(health, EBodyPart.Head);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool HasPanic(ActiveHealthController health)
        {
            return _panic.FindExisting(health, EBodyPart.Head) != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void RemovePanic(ActiveHealthController health)
        {
            _panic.Remove(health, EBodyPart.Head);
        }
    }
}

namespace BringBackConcussion.Emf.NetworkEffects
{
    // How other Fika players see the effects on you
    public sealed class BbcHearingLoss : NetworkHealthController.Effect, IBbcHearingLoss, IEffectTriggersUIPanel
    {
    }

    public sealed class BbcPanic : NetworkHealthController.Effect, IBbcPanic, IEffectTriggersUIPanel
    {
    }
}
