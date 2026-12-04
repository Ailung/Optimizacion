using Opti.Core.Events;
using Opti.Core.Pause;
using Opti.Game.Events;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Opti.Game.Flow
{
    public enum GameState
    {
        MainMenu,
        Playing,
        Paused,
        Victory,
        Defeat
    }

    public interface IGameFlow
    {
        GameState State { get; }
        event System.Action<GameState> StateChanged;
        void StartGame();
        void TogglePause();
        void Restart();
        /// <summary>Carga otro mapa desde el menú principal. Si ya es la escena actual, no hace nada.</summary>
        void LoadMap(string sceneName);
        void Quit();
    }

    /// <summary>
    /// Máquina de estados de la partida: menú inicial → jugando ⇄ pausa → victoria / derrota.
    /// El menú inicial vive en la misma escena: el juego arranca pausado hasta tocar "Jugar".
    /// Reiniciar recarga la escena, lo que garantiza un estado limpio sin restos de la partida anterior.
    /// </summary>
    public sealed class GameFlow : IGameFlow
    {
        private readonly IPauseService _pause;
        private readonly IEventBus _events;

        public GameFlow(IPauseService pause, IEventBus events)
        {
            _pause = pause;
            _events = events;

            _pause.Pause(PauseReason.MainMenu);
            events.Subscribe<PauseToggleRequested>(_ => TogglePause());
            events.Subscribe<PlayerDied>(_ => End(false));
            events.Subscribe<GameEnded>(e => SetEnd(e.Victory));
        }

        public GameState State { get; private set; } = GameState.MainMenu;
        public event System.Action<GameState> StateChanged;

        public void StartGame()
        {
            if (State != GameState.MainMenu)
                return;
            SetState(GameState.Playing);
            _pause.Resume(PauseReason.MainMenu);
            _events.Publish(new GameStarted());
        }

        public void TogglePause()
        {
            if (State == GameState.Playing)
            {
                _pause.Pause(PauseReason.Menu);
                SetState(GameState.Paused);
            }
            else if (State == GameState.Paused)
            {
                _pause.Resume(PauseReason.Menu);
                SetState(GameState.Playing);
            }
        }

        public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        public void LoadMap(string sceneName)
        {
            if (State != GameState.MainMenu || string.IsNullOrEmpty(sceneName) || sceneName == SceneManager.GetActiveScene().name)
                return;
            SceneManager.LoadScene(sceneName);
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void End(bool victory) => _events.Publish(new GameEnded { Victory = victory });

        private void SetEnd(bool victory)
        {
            if (State == GameState.Victory || State == GameState.Defeat)
                return;
            _pause.Pause(PauseReason.GameOver);
            SetState(victory ? GameState.Victory : GameState.Defeat);
        }

        private void SetState(GameState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
