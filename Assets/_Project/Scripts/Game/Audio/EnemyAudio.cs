using System;
using Opti.Core.Events;
using Opti.Game.Config;
using Opti.Game.Events;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Traduce los eventos de los enemigos a sonidos. Con cientos de enemigos llegan muchos eventos por frame:
    /// el tope de copias y el intervalo mínimo de cada <see cref="SoundCue"/> los filtran en O(1) antes de buscar voz.
    /// </summary>
    public sealed class EnemyAudio : IDisposable
    {
        private readonly ISoundPlayer _sounds;
        private readonly IEventBus _events;

        private readonly SoundHandle _hit;
        private readonly SoundHandle _death;
        private readonly SoundHandle _eliteDeath;
        private readonly SoundHandle _eliteSpawn;
        private readonly SoundHandle _explosion;
        private readonly SoundHandle _shot;

        public EnemyAudio(EnemySoundSet set, ISoundPlayer sounds, IEventBus events)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            _sounds = sounds ?? throw new ArgumentNullException(nameof(sounds));
            _events = events ?? throw new ArgumentNullException(nameof(events));

            _hit = sounds.Register(set.hit);
            _death = sounds.Register(set.death);
            _eliteDeath = sounds.Register(set.eliteDeath);
            _eliteSpawn = sounds.Register(set.eliteSpawn);
            _explosion = sounds.Register(set.explosion);
            _shot = sounds.Register(set.shot);

            events.Subscribe<EnemyDamaged>(OnDamaged);
            events.Subscribe<EnemyKilled>(OnKilled);
            events.Subscribe<EliteSpawned>(OnEliteSpawned);
            events.Subscribe<EnemyExploded>(OnExploded);
            events.Subscribe<EnemyProjectileFired>(OnShot);
        }

        public void Dispose()
        {
            _events.Unsubscribe<EnemyDamaged>(OnDamaged);
            _events.Unsubscribe<EnemyKilled>(OnKilled);
            _events.Unsubscribe<EliteSpawned>(OnEliteSpawned);
            _events.Unsubscribe<EnemyExploded>(OnExploded);
            _events.Unsubscribe<EnemyProjectileFired>(OnShot);
        }

        private void OnDamaged(EnemyDamaged e) => _sounds.Play(_hit, e.Position);
        private void OnEliteSpawned(EliteSpawned _) => _sounds.Play(_eliteSpawn);
        private void OnExploded(EnemyExploded e) => _sounds.Play(_explosion, e.Position);
        private void OnShot(EnemyProjectileFired e) => _sounds.Play(_shot, e.Origin);

        private void OnKilled(EnemyKilled e)
        {
            // Si el élite no tiene sonido propio, usa el de muerte común.
            var sound = e.Elite && _eliteDeath.IsValid ? _eliteDeath : _death;
            _sounds.Play(sound, e.Position);
        }
    }
}
