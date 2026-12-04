using System.Collections;
using BringBackConcussion.Emf;
using Comfort.Common;
using EFT;
using UnityEngine;

namespace BringBackConcussion.Patches
{
    /// <summary>
    /// Muffles world sound based on explosion proximity and fades it back in afterwards.
    /// We use a tinnitus here to reroute to Master groupe (coroutine), because if we don't do that, our sound will get fucked after tinnitus
    /// </summary>
    internal static class ExplosionSoundCutoff
    {
        private const float MuffledLowpass = 250f;
        private const float MuffledDryDrop = -20f;
        private const float MuffledSend = 0f;
        private const float UnmuffledSend = -80f;

        // How long the sound takes to go from the shock 
        private const float SettleTime = 2.5f;

        private static Coroutine _routine;
        private static Player _player;

        // 0 = clear, 1 = fully muffled
        private static float _amount;
        private static float _lingerAmount;
        private static bool _written;

        // 0 = edge of the radius
        // 1 = epicenter
        internal static void Trigger(float closeness, Player player)
        {
            if (closeness <= 0.05f || Plugin.Instance == null)
            {
                return;
            }

            if (!Singleton<BetterAudio>.Instantiated)
            {
                return;
            }

            BetterAudio betterAudio = Singleton<BetterAudio>.Instance;
            if (betterAudio == null || betterAudio.Master == null || betterAudio.AudioMixerData == null)
            {
                return;
            }

            // A new blast never makes things clearer, duh.
            float peak = Mathf.Max(Mathf.Lerp(0.75f, 1f, closeness), _amount);
            float linger = Mathf.Max(Mathf.Lerp(0.5f, 0.8f, closeness), _lingerAmount);

            if (_routine != null)
            {
                Plugin.Instance.StopCoroutine(_routine);
            }

            _player = player;
            _routine = Plugin.Instance.StartCoroutine(MuffleRoutine(betterAudio, closeness, peak, linger));
        }

        private static IEnumerator MuffleRoutine(BetterAudio betterAudio, float closeness, float peak, float linger)
        {
            float cutTime = Mathf.Lerp(0.3f, 0.05f, closeness);
            float holdTime = Mathf.Lerp(0.2f, 1.5f, closeness);
            float lingerTime = Plugin.HearingLossDuration.Value * Mathf.Lerp(0.5f, 1f, closeness);
            float fadeTime = Plugin.ExplosionSoundFadeTime.Value;

            _lingerAmount = linger;
            EmfSupport.StartHearingLoss(_player);

            // Sound drops hard
            yield return Blend(betterAudio, peak, cutTime);
            yield return Hold(betterAudio, holdTime);

            // Adding it again is harmless here so we do that anyways
            EmfSupport.StartHearingLoss(_player);

            // Then no (t)highs for a good while
            yield return Blend(betterAudio, linger, SettleTime);
            yield return Hold(betterAudio, lingerTime);

            // And a slow way back
            yield return Blend(betterAudio, 0f, fadeTime);

            Finish(betterAudio);
        }

        private static IEnumerator Blend(BetterAudio betterAudio, float target, float duration)
        {
            float start = _amount;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (betterAudio == null)
                {
                    Abort();
                    yield break;
                }

                _amount = Mathf.Lerp(start, target, elapsed / duration);
                Write(betterAudio, _amount);
                elapsed += Time.deltaTime;

                // End of frame, so we land after EFT's own tinnitus writes and win
                yield return new WaitForEndOfFrame();
            }

            _amount = target;
        }

        private static IEnumerator Hold(BetterAudio betterAudio, float duration)
        {
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (betterAudio == null)
                {
                    Abort();
                    yield break;
                }

                Write(betterAudio, _amount);
                elapsed += Time.deltaTime;

                yield return new WaitForEndOfFrame();
            }
        }

        private static void Write(BetterAudio betterAudio, float amount)
        {
            amount = Mathf.Clamp01(amount * Plugin.MuffleLevel.Value);

            var names = betterAudio.AudioMixerData;
            if (betterAudio.Master == null || names == null)
            {
                return;
            }

            _written = true;

            float open = AudioSettings.outputSampleRate / 2f;
            float lowpass = Mathf.Exp(Mathf.Lerp(Mathf.Log(open), Mathf.Log(MuffledLowpass), amount));
            float dry = Mathf.Lerp(0f, MuffledDryDrop, amount);
            float send = Mathf.Lerp(UnmuffledSend, MuffledSend, Mathf.Sqrt(amount));

            betterAudio.Master.SetFloat(names.WorldMixerLowpassFreq, lowpass);
            betterAudio.Master.SetFloat(names.MainMixerVolume, dry);
            betterAudio.Master.SetFloat(names.GunsMixerVolume, GunsDry(betterAudio) + dry);
            betterAudio.Master.SetFloat(names.MainMixerTinnitusSendLevel, send);
            betterAudio.Master.SetFloat(names.GunsMixerTinnitusSendLevel, send);
        }

        private static void Finish(BetterAudio betterAudio)
        {
            if (_written && betterAudio != null && betterAudio.Master != null && betterAudio.AudioMixerData != null)
            {
                var names = betterAudio.AudioMixerData;

                betterAudio.Master.SetFloat(names.WorldMixerLowpassFreq, AudioSettings.outputSampleRate / 2f);
                betterAudio.Master.SetFloat(names.MainMixerVolume, 0f);
                betterAudio.Master.SetFloat(names.GunsMixerVolume, GunsDry(betterAudio));
                betterAudio.Master.SetFloat(names.MainMixerTinnitusSendLevel, UnmuffledSend);
                betterAudio.Master.SetFloat(names.GunsMixerTinnitusSendLevel, UnmuffledSend);
            }

            EmfSupport.StopHearingLoss(_player);
            Abort();
        }

        // Raid ended
        private static void Abort()
        {
            _amount = 0f;
            _lingerAmount = 0f;
            _written = false;
            _player = null;
            _routine = null;
        }

        private static float GunsDry(BetterAudio betterAudio)
        {
            return betterAudio.CurrentHeadphonesTemplate != null ? betterAudio.CurrentHeadphonesTemplate.DryVolume : 0f;
        }
    }
}
