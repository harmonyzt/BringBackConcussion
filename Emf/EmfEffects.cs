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

    public interface IBbcEarDamage : IHealthEffect
    {
    }

    public interface IBbcPanic : IHealthEffect
    {
    }

    public sealed class BbcHearingLoss : ActiveHealthController.Effect, IBbcHearingLoss, IEffectTriggersUIPanel
    {
    }

    public sealed class BbcEarDamage : ActiveHealthController.Effect, IBbcEarDamage, IEffectTriggersUIPanel
    {
    }

    public sealed class BbcPanic : ActiveHealthController.Effect, IBbcPanic, IEffectTriggersUIPanel
    {
    }

    internal static class EmfEffects
    {
        private static readonly Color TipGray = new Color(0.65f, 0.65f, 0.65f);

        // Keep these as object
        // If you ever want to reference a soft dependency and use it, never use its interface. I am just stupid like that.
        private static object _hearingLoss;
        private static object _earDamage;
        private static object _panic;
        private static object _gunshotVignette;
        private static object _gunshotBlur;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool RegisterHearingLoss()
        {
            var options = new EffectOptions
            {
                DisplayName = "Hearing loss",
                Description = "The world sounds very muffled and echo-y. You feel irritated. This may take a bit.",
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
        internal static bool RegisterEarDamage()
        {
            var options = new EffectOptions
            {
                DisplayName = "Ear damage",
                Description = "Everything sounds unpleasantly noisy. Should've brought headphones..?",
                DescriptionColor = TipGray,
                IconFilePath = "Resources/EarDamage.png",
                DelayTime = 0f,
                WorkTime = float.PositiveInfinity,
                ResidueTime = 0f,
                RemoveOnBodyPartDestroyed = false,
                PersistAcrossRaids = false,
                NetworkEffectType = typeof(NetworkEffects.BbcEarDamage)
            };

            options.SkillBuffs[ESkillId.Perception] = -5;

            _earDamage = EffectsManager.RegisterEffect<BbcEarDamage>(typeof(Plugin).Assembly, options);

            return _earDamage != null;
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
        internal static bool AddEarDamage(ActiveHealthController health)
        {
            return _earDamage is EffectRegistration earDamage && earDamage.Add(health, EBodyPart.Head);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void RemoveEarDamage(ActiveHealthController health)
        {
            if (_earDamage is EffectRegistration earDamage)
            {
                earDamage.Remove(health, EBodyPart.Head);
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

        // Vignette (EMF)
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void UpdateGunshotVignette(float strength)
        {
            if (strength <= 0.0001f)
            {
                StopGunshotVignette();
                return;
            }

            FastVignetteHandle vignette = _gunshotVignette as FastVignetteHandle;
            if (vignette == null || !vignette.IsAlive)
            {
                vignette = FastVignette.Create(new FastVignetteOptions
                {
                    Color = Color.black,
                    Range = 0.9f,
                    Strength = 0f,
                    FadeIn = 0.2f,
                    FadeOut = 0.8f,
                    SortingOrder = -100,
                    UnscaledTime = false
                });
                _gunshotVignette = vignette;
            }

            vignette.SetStrength(strength);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void StopGunshotVignette()
        {
            (_gunshotVignette as FastVignetteHandle)?.Stop();
            _gunshotVignette = null;
        }

        // Edge blur (EMF)
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void UpdateGunshotBlur(float strength, float blurSize)
        {
            if (strength <= 0.0001f)
            {
                StopGunshotBlur();
                return;
            }

            BlurHandle blur = _gunshotBlur as BlurHandle;

            if (blur == null || !blur.IsAlive)
            {
                blur = BlurEdges.Create(new BlurOptions
                {
                    Range = 0.9f,
                    Strength = 0f,
                    BlurSize = blurSize,
                    FadeIn = 0.2f,
                    FadeOut = 0.8f,

                    UnscaledTime = false
                });

                _gunshotBlur = blur;
            }

            blur.BlurSize = blurSize;
            blur.SetStrength(strength);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void StopGunshotBlur()
        {
            (_gunshotBlur as BlurHandle)?.Stop();
            _gunshotBlur = null;
        }
    }
}

namespace BringBackConcussion.Emf.NetworkEffects
{
    public sealed class BbcHearingLoss : NetworkHealthController.Effect, IBbcHearingLoss, IEffectTriggersUIPanel
    {
    }

    public sealed class BbcEarDamage : NetworkHealthController.Effect, IBbcEarDamage, IEffectTriggersUIPanel
    {
    }

    public sealed class BbcPanic : NetworkHealthController.Effect, IBbcPanic, IEffectTriggersUIPanel
    {
    }
}
