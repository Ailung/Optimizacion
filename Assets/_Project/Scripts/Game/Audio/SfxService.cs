using System;
using System.Collections.Generic;
using Opti.Core.Collections;
using Opti.Core.Loop;
using Opti.Game.Config;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Efectos de sonido con pooling de voces: cada canal tiene un número fijo de AudioSources creadas al inicio
    /// y se reciclan, sin Instantiate ni AddComponent durante el juego.
    /// Costo de <see cref="Play(SoundHandle, Vector3)"/>: O(1) para filtrar (tope de copias e intervalo mínimo del cue)
    /// y O(log v) para conseguir voz, con v = voces del canal. <see cref="Tick"/> solo toca las voces que terminaron.
    /// No genera basura por frame.
    /// </summary>
    public sealed class SfxService : ISoundPlayer, IUpdatable
    {
        private const int NoCue = -1;
        private const float MinPitch = 0.05f;

        private sealed class Voice
        {
            public AudioSource Source;
            public Transform Transform;
            public int Cue = NoCue;
        }

        private sealed class Channel
        {
            public VoiceAllocator Allocator;
            public Voice[] Voices;
        }

        private sealed class CueState
        {
            public SoundCue Cue;
            public float LastPlayed = float.NegativeInfinity;
            public int Active;
            public int LastClip = -1;
        }

        private readonly Channel[] _channels;
        private readonly List<CueState> _cues = new List<CueState>(32);
        private readonly Dictionary<SoundCue, int> _handles = new Dictionary<SoundCue, int>(32);
        private readonly IAudioVolumes _volumes;
        private readonly Transform _listener;

        // Reloj propio: avanza solo con el juego corriendo, igual que los AudioSource pausados con AudioListener.pause.
        private float _now;

        public SfxService(AudioConfig config, IAudioVolumes volumes, Transform listener, Transform voicesRoot,
            IUpdateScheduler scheduler)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            _volumes = volumes ?? throw new ArgumentNullException(nameof(volumes));
            _listener = listener ? listener : throw new ArgumentNullException(nameof(listener));

            _channels = new Channel[EnumSize<AudioChannel>.Count];
            for (var i = 0; i < _channels.Length; i++)
                _channels[i] = CreateChannel((AudioChannel)i, config, voicesRoot);

            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Audio));
        }

        public SoundHandle Register(SoundCue cue)
        {
            if (cue == null)
                return SoundHandle.None;
            if (_handles.TryGetValue(cue, out var existing))
                return new SoundHandle(existing);

            var index = _cues.Count;
            _cues.Add(new CueState { Cue = cue });
            _handles.Add(cue, index);
            return new SoundHandle(index);
        }

        public void Play(SoundHandle sound) => Play(sound, _listener.position);

        public void Play(SoundHandle sound, Vector3 position) => Play(sound, position, 1f);

        public void Play(SoundHandle sound, Vector3 position, float pitchScale)
        {
            if (!sound.IsValid)
                return;

            var state = _cues[sound.Index];
            var cue = state.Cue;
            if (cue == null || state.Active >= cue.maxInstances || _now - state.LastPlayed < cue.minInterval)
                return;

            var channelIndex = (int)cue.channel;
            if ((uint)channelIndex >= (uint)_channels.Length)
                return;

            var clip = PickClip(state);
            if (clip == null)
                return;

            var pitch = Mathf.Max(MinPitch, Random.Range(cue.pitchRange.x, cue.pitchRange.y) * pitchScale);
            var endTime = _now + clip.length / pitch;

            var channel = _channels[channelIndex];
            var id = channel.Allocator.Acquire(cue.importance, endTime, out var stolen);
            if (id == VoiceAllocator.NoVoice)
                return;

            var voice = channel.Voices[id];
            if (stolen != VoiceAllocator.NoVoice)
                _cues[voice.Cue].Active--;

            voice.Cue = sound.Index;
            state.Active++;
            state.LastPlayed = _now;

            var source = voice.Source;
            voice.Transform.position = position;
            source.clip = clip;
            source.pitch = pitch;
            source.volume = cue.volume * _volumes.GetVolume(cue.channel);
            source.spatialBlend = cue.spatialBlend;
            source.priority = ToUnityPriority(cue.importance);
            source.ignoreListenerPause = cue.playDuringPause;
            source.Play();
        }

        public void Tick(float deltaTime)
        {
            _now += deltaTime;
            for (var c = 0; c < _channels.Length; c++)
            {
                var channel = _channels[c];
                while (channel.Allocator.TryReleaseFinished(_now, out var id))
                {
                    var voice = channel.Voices[id];
                    _cues[voice.Cue].Active--;
                    voice.Cue = NoCue;
                }
            }
        }

        /// <summary>Clip al azar sin repetir el anterior: O(1).</summary>
        private static AudioClip PickClip(CueState state)
        {
            var clips = state.Cue.clips;
            if (clips == null || clips.Length == 0)
                return null;
            if (clips.Length == 1)
                return clips[0];

            int pick;
            if (state.LastClip < 0)
            {
                pick = Random.Range(0, clips.Length);
            }
            else
            {
                // Se sortea entre los n-1 restantes y se saltea el anterior.
                pick = Random.Range(0, clips.Length - 1);
                if (pick >= state.LastClip)
                    pick++;
            }
            state.LastClip = pick;
            return clips[pick];
        }

        /// <summary>Unity usa 0 = más importante y 256 = menos importante, al revés que <see cref="SoundCue.importance"/>.</summary>
        private static int ToUnityPriority(int importance) => Mathf.RoundToInt(Mathf.Lerp(256f, 0f, importance / 100f));

        private static Channel CreateChannel(AudioChannel kind, AudioConfig config, Transform root)
        {
            // La música va por su propio reproductor (CrossfadeTrackPlayer): ese canal no reserva voces acá.
            var settings = kind == AudioChannel.Music ? null : config.Find(kind);
            var count = settings != null ? Mathf.Max(0, settings.voices) : 0;

            var channel = new Channel { Allocator = new VoiceAllocator(count), Voices = new Voice[count] };
            for (var i = 0; i < count; i++)
            {
                var go = new GameObject($"Sfx_{kind}_{i}");
                go.transform.SetParent(root, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.outputAudioMixerGroup = settings.output;
                ApplySpatial(source, config.spatial);
                channel.Voices[i] = new Voice { Source = source, Transform = go.transform };
            }
            return channel;
        }

        private static void ApplySpatial(AudioSource source, SpatialSettings spatial)
        {
            if (spatial == null)
                return;
            source.rolloffMode = spatial.rolloff;
            source.minDistance = spatial.minDistance;
            source.maxDistance = Mathf.Max(spatial.minDistance, spatial.maxDistance);
            source.dopplerLevel = spatial.dopplerLevel;
        }
    }
}
