using Comfort.Common;
using UnityEngine;

namespace BringBackConcussion.Patches
{
    internal static class HearingMixer
    {
        private const float MuffledLowpass = 250f;
        private const float MuffledDryDrop = -20f;
        private const float MuffledSend = 0f;
        private const float UnmuffledSend = -80f;

        // All are from 0 to 1, 1 is fully muffled
        private static float _explosion;
        private static float _gunshot;
        private static bool _written;

        internal static void SetExplosion(float amount)
        {
            _explosion = Mathf.Clamp01(amount);
            Apply();
        }

        internal static void SetGunshot(float amount)
        {
            _gunshot = Mathf.Clamp01(amount);
            Apply();
        }

        internal static void ResetExplosion()
        {
            _explosion = 0f;
            ApplyOrRestore();
        }

        internal static void ResetGunshot()
        {
            _gunshot = 0f;
            ApplyOrRestore();
        }

        private static void ApplyOrRestore()
        {
            if (_explosion <= 0f && _gunshot <= 0f)
            {
                Restore();
            }
            else
            {
                Apply();
            }
        }

        private static void Apply()
        {
            if (!Singleton<BetterAudio>.Instantiated)
            {
                return;
            }

            BetterAudio betterAudio = Singleton<BetterAudio>.Instance;
            if (betterAudio == null || betterAudio.Master == null || betterAudio.AudioMixerData == null)
            {
                return;
            }

            var names = betterAudio.AudioMixerData;
            float amount = Mathf.Clamp01((_explosion + _gunshot) * Plugin.MuffleLevel.Value);

            _written = true;

            float open = AudioSettings.outputSampleRate / 2f;
            float lowpass = Mathf.Exp(Mathf.Lerp(Mathf.Log(open), Mathf.Log(MuffledLowpass), amount));
            float dry = Mathf.Lerp(0f, MuffledDryDrop, amount);

            // Feed from gunshots only if fully muffled
            float sendAmount = Mathf.Clamp01(_explosion * Plugin.MuffleLevel.Value);
            if (GunshotSoundCutoff.IsFullyMuffled())
            {
                sendAmount = amount;
            }

            float send = Mathf.Lerp(UnmuffledSend, MuffledSend, Mathf.Sqrt(sendAmount));

            betterAudio.Master.SetFloat(names.WorldMixerLowpassFreq, lowpass);
            betterAudio.Master.SetFloat(names.MainMixerVolume, dry);
            betterAudio.Master.SetFloat(names.GunsMixerVolume, GunsDry(betterAudio) + dry);
            betterAudio.Master.SetFloat(names.MainMixerTinnitusSendLevel, send);
            betterAudio.Master.SetFloat(names.GunsMixerTinnitusSendLevel, send);
        }

        private static void Restore()
        {
            if (!_written)
            {
                return;
            }

            if (!Singleton<BetterAudio>.Instantiated)
            {
                _written = false;
                return;
            }

            BetterAudio betterAudio = Singleton<BetterAudio>.Instance;
            if (betterAudio == null || betterAudio.Master == null || betterAudio.AudioMixerData == null)
            {
                return;
            }

            var names = betterAudio.AudioMixerData;

            betterAudio.Master.SetFloat(names.WorldMixerLowpassFreq, AudioSettings.outputSampleRate / 2f);
            betterAudio.Master.SetFloat(names.MainMixerVolume, 0f);
            betterAudio.Master.SetFloat(names.GunsMixerVolume, GunsDry(betterAudio));
            betterAudio.Master.SetFloat(names.MainMixerTinnitusSendLevel, UnmuffledSend);
            betterAudio.Master.SetFloat(names.GunsMixerTinnitusSendLevel, UnmuffledSend);

            _written = false;
        }

        private static float GunsDry(BetterAudio betterAudio)
        {
            return betterAudio.CurrentHeadphonesTemplate != null ? betterAudio.CurrentHeadphonesTemplate.DryVolume : 0f;
        }
    }
}
