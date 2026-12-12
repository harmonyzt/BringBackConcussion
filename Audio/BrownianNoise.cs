using System;
using System.IO;
using Comfort.Common;
using NVorbis;
using UnityEngine;
using UnityEngine.Audio;

namespace BringBackConcussion.Audio
{
    internal static class BrownianNoise
    {
        private const string ClipFileName = "brownian.ogg";
        private const float SeamFadeSeconds = 1f;
        private const float AudibleVolume = 0.02f;
        private const float TargetPeak = 0.8f;

        private static BrownianClip _clip;
        private static AudioSource _source;
        private static float _target;
        private static bool _loadStarted;
        private static AudioMixerGroup _mixerGroup;

        internal static bool IsAudible => _source != null && _source.isPlaying && _source.clip != null && _source.volume >= AudibleVolume;

        internal static bool IsPlaying => _source != null && _source.isPlaying;

        internal static void Preload()
        {
            if (_loadStarted || _clip != null || Plugin.Instance == null)
            {
                return;
            }

            _loadStarted = true;
            try
            {
                LoadClip();
            }
            catch (Exception exception)
            {
                Plugin.LOGSource.LogError($"[Bring Back Concussion] Could not load the brownian noise: {exception}");
            }
        }

        internal static void SetTarget(float volume)
        {
            _target = Mathf.Clamp01(volume);
        }

        // Fade the noise to target vol
        internal static void Tick()
        {
            if (_target <= 0f && (_source == null || !_source.isPlaying))
            {
                return;
            }

            AudioSource source = EnsureSource();
            if (source == null)
            {
                return;
            }

            ApplyMixerGroup(source);

            AudioClip clip = _clip != null ? _clip.GetClip() : null;
            if (clip == null)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }

                return;
            }

            if (source.clip != clip)
            {
                source.clip = clip;
            }

            if (!source.isPlaying)
            {
                if (_target <= 0f)
                {
                    return;
                }

                source.volume = 0f;
                source.Play();

                if (Plugin.VerboseLogging.Value)
                {
                    Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Brownian noise playing ({clip.length:F2}s clip, target {_target:F2}).");
                }
            }

            // Ears ring up slowly and let go even slower
            float fadeSeconds = _target > source.volume ? Plugin.RingFadeInSeconds.Value : Plugin.RingFadeOutSeconds.Value;
            float step = Time.unscaledDeltaTime / fadeSeconds;
            source.volume = Mathf.MoveTowards(source.volume, _target, step);

            if (_target <= 0f && source.volume <= 0.0005f)
            {
                source.Stop();
            }
        }

        internal static void StopImmediate()
        {
            _target = 0f;

            if (_source != null)
            {
                _source.volume = 0f;
                _source.Stop();
            }
        }

        private static AudioSource EnsureSource()
        {
            if (_source != null)
            {
                return _source;
            }

            GameObject holder = new GameObject("BringBackConcussion_BrownianNoise");
            UnityEngine.Object.DontDestroyOnLoad(holder);

            AudioSource source = holder.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.spatialize = false;
            source.dopplerLevel = 0f;
            source.reverbZoneMix = 0f;
            source.bypassEffects = true;
            source.bypassListenerEffects = true;
            source.bypassReverbZones = true;
            source.priority = 16;
            source.volume = 0f;
            source.ignoreListenerPause = true;

            _source = source;
            return source;
        }

        private static void ApplyMixerGroup(AudioSource source)
        {
            if (!Singleton<BetterAudio>.Instantiated)
            {
                return;
            }

            BetterAudio betterAudio = Singleton<BetterAudio>.Instance;
            if (betterAudio == null)
            {
                return;
            }

            // This master mixer group keeps audiable even if everything else is muffled
            AudioMixerGroup group = betterAudio.MasterMixerGroup;
            if (group == null)
            {
                group = betterAudio.VeryStandartMixerGroup;
            }

            if (group == null || group == _mixerGroup)
            {
                return;
            }

            source.outputAudioMixerGroup = group;
            _mixerGroup = group;
        }

        private static void LoadClip()
        {
            string pluginFolder = Path.GetDirectoryName(typeof(Plugin).Assembly.Location);
            string path = Path.Combine(pluginFolder, "Resources", ClipFileName);

            using var reader = new VorbisReader(path);

            int channels = reader.Channels;
            int frequency = reader.SampleRate;

            float[] samples = new float[checked((int)(reader.TotalSamples * channels))];
            int samplesRead = 0;

            while (samplesRead < samples.Length)
            {
                int count = reader.ReadSamples(samples, samplesRead, samples.Length - samplesRead);
                if (count == 0)
                {
                    break;
                }

                samplesRead += count;
            }

            int sampleCount = samplesRead / channels;
            if (sampleCount == 0)
            {
                throw new InvalidDataException($"No audio samples in {path}.");
            }

            Array.Resize(ref samples, sampleCount * channels);

            // Normalize noise reliably audible
            float peak = 0f;
            for (int i = 0; i < samples.Length; i++)
            {
                float value = Mathf.Abs(samples[i]);
                if (value > peak)
                {
                    peak = value;
                }
            }

            if (peak > 0.0001f)
            {
                float gain = Mathf.Min(TargetPeak / peak, 8f);
                if (Mathf.Abs(gain - 1f) > 0.01f)
                {
                    for (int i = 0; i < samples.Length; i++)
                    {
                        samples[i] = Mathf.Clamp(samples[i] * gain, -1f, 1f);
                    }
                }
            }

            int fade = Mathf.Clamp((int)(SeamFadeSeconds * frequency), 1, Mathf.Max(1, sampleCount / 3));
            int length = sampleCount - fade;
            float[] output;

            if (length <= fade)
            {
                output = samples;
                length = sampleCount;
            }
            else
            {
                output = new float[length * channels];
                Array.Copy(samples, output, length * channels);

                // continuous looping
                for (int i = 0; i < fade; i++)
                {
                    float t = (float)i / fade;

                    for (int c = 0; c < channels; c++)
                    {
                        float head = samples[i * channels + c];
                        float tail = samples[(length + i) * channels + c];
                        output[i * channels + c] = tail * (1f - t) + head * t;
                    }
                }
            }

            _clip = new BrownianClip
            {
                Name = "bbc_brownian",
                Samples = output,
                SampleCount = length,
                Channels = channels,
                Frequency = frequency
            };

            if (Plugin.VerboseLogging.Value)
            {
                Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Loaded {path} ({length / (float)frequency:F2}s).");
            }
        }
    }

    internal sealed class BrownianClip
    {
        internal string Name;
        internal float[] Samples;
        internal int SampleCount;
        internal int Channels;
        internal int Frequency;
        internal AudioClip Clip;

        internal AudioClip GetClip()
        {
            if (Clip != null && Clip.channels > 0 && Clip.samples == SampleCount && Clip.loadState == AudioDataLoadState.Loaded)
            {
                return Clip;
            }

            if (Samples == null || SampleCount <= 0 || Channels <= 0 || Frequency <= 0)
            {
                return null;
            }

            AudioClip rebuilt = AudioClip.Create(Name, SampleCount, Channels, Frequency, false);
            if (rebuilt == null)
            {
                return null;
            }

            if (!rebuilt.SetData(Samples, 0))
            {
                UnityEngine.Object.Destroy(rebuilt);
                Plugin.LOGSource.LogError("[Bring Back Concussion] Could not upload the brownian samples.");
                Samples = null;
                return null;
            }

            rebuilt.hideFlags = HideFlags.DontUnloadUnusedAsset;
            Clip = rebuilt;

            if (Plugin.VerboseLogging.Value)
            {
                Plugin.LOGSource.LogInfo("[Bring Back Concussion] Built audio from cache");
            }

            return rebuilt;
        }
    }
}
