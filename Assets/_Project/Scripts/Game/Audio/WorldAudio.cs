using System;
using Opti.Core.Events;
using Opti.Game.Config;
using Opti.Game.Events;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Sonidos del mundo: el loop de ambiente durante la partida, los objetos destructibles y el aviso de ronda nueva.
    /// </summary>
    public sealed class WorldAudio : IDisposable
    {
        private readonly WorldSoundSet _set;
        private readonly ISoundPlayer _sounds;
        private readonly ITrackPlayer _ambience;
        private readonly IEventBus _events;

        private readonly SoundHandle _destructibleBreak;
        private readonly SoundHandle _roundStart;

        public WorldAudio(WorldSoundSet set, ISoundPlayer sounds, ITrackPlayer ambience, IEventBus events)
        {
            _set = set ?? throw new ArgumentNullException(nameof(set));
            _sounds = sounds ?? throw new ArgumentNullException(nameof(sounds));
            _ambience = ambience ?? throw new ArgumentNullException(nameof(ambience));
            _events = events ?? throw new ArgumentNullException(nameof(events));

            _destructibleBreak = sounds.Register(set.destructibleBreak);
            _roundStart = sounds.Register(set.roundStart);

            events.Subscribe<GameStarted>(OnGameStarted);
            events.Subscribe<GameEnded>(OnGameEnded);
            events.Subscribe<RoundStarted>(OnRoundStarted);
            events.Subscribe<DestructibleBroken>(OnDestructibleBroken);
        }

        public void Dispose()
        {
            _events.Unsubscribe<GameStarted>(OnGameStarted);
            _events.Unsubscribe<GameEnded>(OnGameEnded);
            _events.Unsubscribe<RoundStarted>(OnRoundStarted);
            _events.Unsubscribe<DestructibleBroken>(OnDestructibleBroken);
        }

        private void OnGameStarted(GameStarted _) => _ambience.Play(_set.ambience, true);
        private void OnGameEnded(GameEnded _) => _ambience.Stop();
        private void OnRoundStarted(RoundStarted _) => _sounds.Play(_roundStart);
        private void OnDestructibleBroken(DestructibleBroken e) => _sounds.Play(_destructibleBreak, e.Position);
    }
}
