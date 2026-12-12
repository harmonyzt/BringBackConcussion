using System.Collections.Generic;
using Comfort.Common;
using UnityEngine;
using UnityEngine.Audio;

namespace BringBackConcussion.Patches
{
    internal static class HearingMixer
    {
        private const float MuffledLowpass = 1400f;
        private const float MuffledDryDrop = -8f;
        private const float ExplosionSendLimit = -18f;
        private const float AttackSeconds = 0.12f;

        private static readonly Dictionary<string, float> OriginalValues = new();
        private static AudioMixer _mixer;
        private static float _explosion;
        private static float _gunshot;
        private static float _muffle;
        private static float _explosionSend;

        internal static void SetExplosion(float amount)
        {
            _explosion = Mathf.Clamp01(amount);
        }

        internal static void SetGunshot(float amount)
        {
            _gunshot = Mathf.Clamp01(amount);
        }

        internal static void ResetExplosion()
        {
            SetExplosion(0f);
        }

        internal static void ResetGunshot()
        {
            SetGunshot(0f);
        }

        internal static void Tick()
        {
            float level = Plugin.MuffleLevel.Value;
            float target = Mathf.Clamp01((_explosion + _gunshot) * level);
            float step = Time.unscaledDeltaTime / AttackSeconds;
            _muffle = Mathf.MoveTowards(_muffle, target, step);
            _explosionSend = Mathf.MoveTowards(_explosionSend, Mathf.Clamp01(_explosion * level), step);

            if (_muffle <= 0f && _explosionSend <= 0f)
            {
                Restore();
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

            if (_mixer != audio.Master)
            {
                Restore();
                _mixer = audio.Master;
            }

            var names = audio.AudioMixerData;
            Write(names.WorldMixerLowpassFreq, MuffledLowpass, _muffle, logarithmic: true);
            Write(names.MainMixerVolume, MuffledDryDrop, _muffle, relative: true);
            Write(names.GunsMixerVolume, MuffledDryDrop, _muffle, relative: true);

            if (_explosionSend > 0f)
            {
                Write(names.MainMixerTinnitusSendLevel, ExplosionSendLimit, _explosionSend);
                Write(names.GunsMixerTinnitusSendLevel, ExplosionSendLimit, _explosionSend);
            }
            else
            {
                RestoreParameter(names.MainMixerTinnitusSendLevel);
                RestoreParameter(names.GunsMixerTinnitusSendLevel);
            }
        }

        private static void RestoreParameter(string name)
        {
            if (!string.IsNullOrEmpty(name) && OriginalValues.TryGetValue(name, out float original) && _mixer.SetFloat(name, original))
            {
                OriginalValues.Remove(name);
            }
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
            if (logarithmic)
            {
                if (original <= target)
                {
                    return;
                }

                value = Mathf.Exp(Mathf.Lerp(Mathf.Log(original), Mathf.Log(target), amount));
            }
            else if (!relative)
            {
                value = Mathf.Lerp(original, Mathf.Max(original, target), amount);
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
