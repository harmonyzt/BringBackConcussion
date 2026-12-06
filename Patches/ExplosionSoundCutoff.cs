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
        // How long the sound takes to go from the shock 
        private const float SettleTime = 2.5f;

        // When you die sound restores
        private const float DeathFadeTime = 1.5f;

        private static Coroutine _routine;
        private static Player _player;

        // 0 = clear, 1 = fully muffled
        private static float _amount;
        private static float _lingerAmount;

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

            if (Interrupted(betterAudio))
            {
                yield return Release(betterAudio);
                yield break;
            }

            // Adding it again is harmless here so we do that anyways
            EmfSupport.StartHearingLoss(_player);

            // Then no (t)highs for a good while
            yield return Blend(betterAudio, linger, SettleTime);
            yield return Hold(betterAudio, lingerTime);

            if (Interrupted(betterAudio))
            {
                yield return Release(betterAudio);
                yield break;
            }

            // And a slow way back
            yield return Blend(betterAudio, 0f, fadeTime);

            yield return Release(betterAudio);
        }

        // Fade out if we died
        private static IEnumerator Release(BetterAudio betterAudio)
        {
            float start = _amount;
            float elapsed = 0f;

            while (_amount > 0f && elapsed < DeathFadeTime && betterAudio != null && _player != null)
            {
                elapsed += Time.deltaTime;
                _amount = Mathf.Lerp(start, 0f, elapsed / DeathFadeTime);
                Write(_amount);

                yield return new WaitForEndOfFrame();
            }

            Abort();
        }

        private static bool Interrupted(BetterAudio betterAudio)
        {
            return betterAudio == null || _player == null || _player.ActiveHealthController == null || !_player.ActiveHealthController.IsAlive;
        }

        private static IEnumerator Blend(BetterAudio betterAudio, float target, float duration)
        {
            float start = _amount;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                if (Interrupted(betterAudio))
                {
                    yield break;
                }

                _amount = Mathf.Lerp(start, target, elapsed / duration);
                Write(_amount);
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
                if (Interrupted(betterAudio))
                {
                    yield break;
                }

                Write(_amount);
                elapsed += Time.deltaTime;

                yield return new WaitForEndOfFrame();
            }
        }

        private static void Write(float amount)
        {
            HearingMixer.SetExplosion(amount);
        }

        // Done, dead, or the raid ended
        private static void Abort()
        {
            EmfSupport.StopHearingLoss(_player);

            _amount = 0f;
            _lingerAmount = 0f;
            _player = null;
            _routine = null;

            HearingMixer.ResetExplosion();
        }
    }
}
