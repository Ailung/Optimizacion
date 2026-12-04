using System;
using Opti.Core.Loop;
using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Reproductor de temas largos con dos AudioSources: mientras una sube, la otra baja (fundido cruzado).
    /// Se usa dos veces con distinta configuración: para la música y para el ambiente del mundo.
    /// Corre aunque el juego esté en pausa, para que los fundidos no se congelen. Cada tick es O(1).
    /// </summary>
    public sealed class CrossfadeTrackPlayer : ITrackPlayer, IUpdatable
    {
        private const int SourceCount = 2;

        private readonly AudioSource[] _sources = new AudioSource[SourceCount];
        private readonly float[] _levels = new float[SourceCount];
        private readonly AudioChannel _channel;
        private readonly IAudioVolumes _volumes;
        private readonly float _fadeSeconds;

        private int _current;
        private bool _playing;
        private float _duck = 1f;
        private float _duckTarget = 1f;

        /// <param name="ignoreListenerPause">true para la música (sigue sonando en el menú de pausa), false para el ambiente.</param>
        /// <param name="scheduler">Null para registrarlo después con <see cref="Attach"/> (música persistente).</param>
        public CrossfadeTrackPlayer(AudioChannel channel, AudioConfig config, IAudioVolumes volumes, float fadeSeconds,
            bool ignoreListenerPause, Transform root, IUpdateScheduler scheduler)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            _volumes = volumes ?? throw new ArgumentNullException(nameof(volumes));
            _channel = channel;
            _fadeSeconds = Mathf.Max(0f, fadeSeconds);

            var output = config.Find(channel)?.output;
            for (var i = 0; i < SourceCount; i++)
            {
                var go = new GameObject($"Track_{channel}_{i}");
                go.transform.SetParent(root, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.priority = 0; // Máxima prioridad: Unity nunca la corta por falta de voces reales.
                source.ignoreListenerPause = ignoreListenerPause;
                source.outputAudioMixerGroup = output;
                source.volume = 0f;
                _sources[i] = source;
            }

            if (scheduler != null)
                Attach(scheduler);
        }

        /// <summary>
        /// Registra el reproductor en un UpdateManager. La música persistente lo hace una vez por escena, porque el
        /// UpdateManager de la escena anterior se vacía al destruirse.
        /// </summary>
        public void Attach(IUpdateScheduler scheduler)
        {
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Audio, pausable: false));
        }

        public void Play(AudioClip clip, bool loop)
        {
            if (clip == null)
            {
                Stop();
                return;
            }

            var active = _sources[_current];
            if (_playing && active.clip == clip)
            {
                active.loop = loop;
                return;
            }

            // El tema nuevo entra por la otra fuente, que arranca en silencio y sube en el Tick.
            _current = 1 - _current;
            var next = _sources[_current];
            next.clip = clip;
            next.loop = loop;
            _levels[_current] = _fadeSeconds > 0f ? 0f : 1f;
            next.volume = 0f;
            next.Play();
            _playing = true;
        }

        public void Stop() => _playing = false;

        public void SetDuck(float volume) => _duckTarget = Mathf.Clamp01(volume);

        public void Tick(float deltaTime)
        {
            var step = _fadeSeconds > 0f ? deltaTime / _fadeSeconds : 1f;
            _duck = Mathf.MoveTowards(_duck, _duckTarget, step);
            var channelVolume = _volumes.GetVolume(_channel) * _duck;

            for (var i = 0; i < SourceCount; i++)
            {
                var source = _sources[i];
                var target = _playing && i == _current ? 1f : 0f;
                _levels[i] = Mathf.MoveTowards(_levels[i], target, step);

                if (_levels[i] <= 0f && target <= 0f)
                {
                    if (source.isPlaying)
                        source.Stop();
                    continue;
                }

                source.volume = _levels[i] * channelVolume;
            }
        }
    }
}
