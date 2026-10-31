using System;
using Opti.Core.Events;
using Opti.Core.Pause;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Flow;
using UnityEngine;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Elige la música según el estado de la partida: tema del menú, temas de ronda que se intensifican
    /// a medida que avanzan las waves, y temas de victoria o derrota. Con el menú de pausa o la elección de
    /// mejora abiertos, baja el volumen de la música en lugar de cortarla.
    /// </summary>
    public sealed class MusicDirector : IDisposable
    {
        private const PauseReason DuckReasons = PauseReason.Menu | PauseReason.LevelUp;

        private readonly MusicSettings _settings;
        private readonly ITrackPlayer _music;
        private readonly IGameFlow _flow;
        private readonly IPauseService _pause;
        private readonly IEventBus _events;

        private int _round = 1;
        private int _totalRounds = 1;

        public MusicDirector(MusicSettings settings, ITrackPlayer music, IGameFlow flow, IPauseService pause, IEventBus events)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _music = music ?? throw new ArgumentNullException(nameof(music));
            _flow = flow ?? throw new ArgumentNullException(nameof(flow));
            _pause = pause ?? throw new ArgumentNullException(nameof(pause));
            _events = events ?? throw new ArgumentNullException(nameof(events));

            _flow.StateChanged += OnStateChanged;
            _pause.PausedChanged += OnPausedChanged;
            _events.Subscribe<RoundStarted>(OnRoundStarted);

            OnStateChanged(_flow.State);
            OnPausedChanged(_pause.IsPaused);
        }

        public void Dispose()
        {
            _flow.StateChanged -= OnStateChanged;
            _pause.PausedChanged -= OnPausedChanged;
            _events.Unsubscribe<RoundStarted>(OnRoundStarted);
        }

        private void OnStateChanged(GameState state)
        {
            switch (state)
            {
                case GameState.MainMenu: _music.Play(_settings.menu, true); break;
                case GameState.Playing: PlayRoundTrack(); break;
                case GameState.Victory: _music.Play(_settings.victory, false); break;
                case GameState.Defeat: _music.Play(_settings.defeat, false); break;
                // Paused: sigue el mismo tema; lo baja OnPausedChanged.
            }
        }

        private void OnRoundStarted(RoundStarted e)
        {
            _round = e.Round;
            _totalRounds = e.Total;
            if (_flow.State == GameState.Playing)
                PlayRoundTrack();
        }

        private void OnPausedChanged(bool paused)
        {
            var duck = paused && (_pause.ActiveReasons & DuckReasons) != 0;
            _music.SetDuck(duck ? _settings.pauseVolume : 1f);
        }

        /// <summary>Reparte los temas en partes iguales entre las rondas. Si el tema no cambia, el reproductor no hace nada.</summary>
        private void PlayRoundTrack()
        {
            var tracks = _settings.rounds;
            if (tracks == null || tracks.Length == 0)
                return;

            var index = (_round - 1) * tracks.Length / Mathf.Max(1, _totalRounds);
            _music.Play(tracks[Mathf.Clamp(index, 0, tracks.Length - 1)], true);
        }
    }
}
