using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Comfort.Common;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Networking;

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

        internal static bool Loaded => _clip != null && _clip.GetClip() != null;

        internal static bool IsAudible => _source != null && _source.isPlaying && _source.clip != null && _source.volume >= AudibleVolume;

        internal static bool IsPlaying => _source != null && _source.isPlaying;

        internal static void Preload()
        {
            if (_loadStarted || _clip != null || Plugin.Instance == null)
            {
                return;
            }

            _loadStarted = true;
            Plugin.Instance.StartCoroutine(LoadRoutine());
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

        private static IEnumerator LoadRoutine()
        {
            string path = FindClipFile();
            if (path == null)
            {
                Plugin.LOGSource.LogError($"[Bring Back Concussion] Could not find {ClipFileName} in a Resources folder.");
                yield break;
            }

            UnityWebRequest request;
            try
            {
                request = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, AudioType.OGGVORBIS);
            }
            catch (Exception e)
            {
                Plugin.LOGSource.LogError($"[Bring Back Concussion] Failed to open {path}: {e}");
                yield break;
            }

            using (request)
            {
                if (request.downloadHandler is DownloadHandlerAudioClip handler)
                {
                    handler.streamAudio = false;
                    handler.compressed = false;
                }

                yield return request.SendWebRequest();

                if (request.result != UnityWebRequest.Result.Success)
                {
                    Plugin.LOGSource.LogError($"[Bring Back Concussion] Failed to load {path}: {request.error}");
                    yield break;
                }

                AudioClip raw = null;
                try
                {
                    raw = DownloadHandlerAudioClip.GetContent(request);
                }
                catch (Exception e)
                {
                    Plugin.LOGSource.LogError($"[Bring Back Concussion] Failed to decode {path}: {e}");
                }

                if (raw == null)
                {
                    yield break;
                }

                if (raw.loadState != AudioDataLoadState.Loaded)
                {
                    raw.LoadAudioData();

                    while (raw.loadState == AudioDataLoadState.Loading)
                    {
                        yield return null;
                    }
                }

                if (raw.loadState != AudioDataLoadState.Loaded)
                {
                    Plugin.LOGSource.LogError($"[Bring Back Concussion] {ClipFileName} did not finish loading.");
                    UnityEngine.Object.Destroy(raw);
                    yield break;
                }

                int sampleCount = raw.samples;
                int channels = raw.channels;
                int frequency = raw.frequency;

                if (sampleCount <= 0 || channels <= 0 || frequency <= 0)
                {
                    Plugin.LOGSource.LogError($"[Bring Back Concussion] {ClipFileName} decoded to an empty clip.");
                    UnityEngine.Object.Destroy(raw);
                    yield break;
                }

                float[] samples = new float[sampleCount * channels];
                if (!raw.GetData(samples, 0))
                {
                    Plugin.LOGSource.LogWarning("[Bring Back Concussion] Could not read brownian samples; ring disabled.");
                    UnityEngine.Object.Destroy(raw);
                    yield break;
                }

                UnityEngine.Object.Destroy(raw);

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
                    Plugin.LOGSource.LogInfo($"[Bring Back Concussion] Loaded {ClipFileName} ({length / (float)frequency:F2}s, {channels}ch) from {path}");
                }
            }
        }

        private static string FindClipFile()
        {
            try
            {
                string assemblyFolder = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

                return Path.Combine(assemblyFolder, "Resources");
            }
            catch (Exception e)
            {
                Plugin.LOGSource.LogError($"[Bring Back Concussion] Error locating {ClipFileName}: {e}");
            }

            return null;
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

            rebuilt.SetData(Samples, 0);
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
