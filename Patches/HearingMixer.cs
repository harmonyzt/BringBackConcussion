using System.Collections.Generic;
using Comfort.Common;
using UnityEngine;
using UnityEngine.Audio;

namespace BringBackConcussion.Patches
{
    internal static class HearingMixer
    {
        private const float MuffledLowpass = 250f;
        private const float MuffledDryDrop = -20f;
        private const float MuffledSend = 0f;
        private const float SendFadeSeconds = 0.08f;

        private static readonly Dictionary<string, float> OriginalValues = new();
        private static AudioMixer _mixer;
        private static float _explosion;
        private static float _gunshot;
        private static float _gunshotSend;
        private static float _lastUpdate;

        internal static void SetExplosion(float amount)
        {
            _explosion = Mathf.Clamp01(amount);
            UpdateMixer();
        }

        internal static void SetGunshot(float amount)
        {
            _gunshot = Mathf.Clamp01(amount);
            UpdateMixer();
        }

        internal static void ResetExplosion()
        {
            SetExplosion(0f);
        }

        internal static void ResetGunshot()
        {
            SetGunshot(0f);
        }

        private static void UpdateMixer()
        {
            float level = Plugin.MuffleLevel.Value;
            float amount = Mathf.Clamp01((_explosion + _gunshot) * level);
            if (amount <= 0f)
            {
                Restore();
                _gunshotSend = 0f;
                return;
            }

            if (!Singleton<BetterAudio>.Instantiated)
            {
                return;
            }

            BetterAudio audio = Singleton<BetterAudio>.Instance;
            if (audio == null || audio.Master == null || audio.AudioMixerData == null)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (_mixer != audio.Master)
            {
                Restore();
                _mixer = audio.Master;
                _gunshotSend = 0f;
                _lastUpdate = now;
            }

            float explosionSend = Mathf.Clamp01(_explosion * level);
            float targetSend = GunshotSoundCutoff.IsFullyMuffled() ? amount - explosionSend : 0f;
            _gunshotSend = Mathf.MoveTowards(_gunshotSend, targetSend, (now - _lastUpdate) / SendFadeSeconds);
            _lastUpdate = now;

            float send = Mathf.Sqrt(Mathf.Clamp01(explosionSend + _gunshotSend));
            var names = audio.AudioMixerData;

            Write(names.WorldMixerLowpassFreq, MuffledLowpass, amount, logarithmic: true);
            Write(names.MainMixerVolume, MuffledDryDrop, amount, relative: true);
            Write(names.GunsMixerVolume, MuffledDryDrop, amount, relative: true);
            Write(names.MainMixerTinnitusSendLevel, MuffledSend, send);
            Write(names.GunsMixerTinnitusSendLevel, MuffledSend, send);
        }

        private static void Write(string name, float target, float amount, bool relative = false, bool logarithmic = false)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }

            bool hasOriginal = OriginalValues.TryGetValue(name, out float original);
            if (!hasOriginal && !_mixer.GetFloat(name, out original))
            {
                return;
            }

            float value = Mathf.Lerp(original, relative ? original + target : target, amount);
            if (logarithmic && original > 0f)
            {
                value = Mathf.Exp(Mathf.Lerp(Mathf.Log(original), Mathf.Log(target), amount));
            }

            if (_mixer.SetFloat(name, value) && !hasOriginal)
            {
                OriginalValues.Add(name, original);
            }
        }

        private static void Restore()
        {
            if (_mixer != null)
            {
                foreach (KeyValuePair<string, float> entry in OriginalValues)
                {
                    if (!_mixer.SetFloat(entry.Key, entry.Value))
                    {
                        Plugin.LOGSource.LogWarning($"[Bring Back Concussion] Could not restore mixer parameter {entry.Key}.");
                    }
                }
            }

            OriginalValues.Clear();
            _mixer = null;
        }
    }
}
