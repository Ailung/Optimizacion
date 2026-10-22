using System;

namespace Opti.Core.Pause
{
    /// <summary>Motivos por los que el juego puede estar pausado. Varios pueden estar activos a la vez.</summary>
    [Flags]
    public enum PauseReason
    {
        None = 0,
        Menu = 1 << 0,
        LevelUp = 1 << 1,
        GameOver = 1 << 2,
        MainMenu = 1 << 3
    }

    public interface IPauseService
    {
        bool IsPaused { get; }
        PauseReason ActiveReasons { get; }
        void Pause(PauseReason reason);
        void Resume(PauseReason reason);
        event Action<bool> PausedChanged;
    }
}
