using System;
using UnityEngine;

namespace StreetLegends.Core
{
    public enum GameState
    {
        MainMenu,
        Driving,
        Paused,
        Garage,
        MissionBriefing,
        Results
    }

    /// <summary>
    /// Authoritative, engine independent game state machine.
    /// Every system reacts to <see cref="StateChanged"/> instead of polling the UI,
    /// which keeps menu / driving / pause transitions single sourced.
    /// </summary>
    public sealed class GameManager
    {
        public GameState State { get; private set; } = GameState.MainMenu;
        public event Action<GameState> StateChanged;

        public bool IsDriving => State == GameState.Driving;
        public bool IsPaused => State == GameState.Paused;

        public void SetState(GameState next)
        {
            if (State == next) return;

            bool leavingDriving = State == GameState.Driving;
            State = next;

            Time.timeScale = next == GameState.Paused ? 0f : 1f;
            AudioListener.pause = next == GameState.Paused;

            if (leavingDriving || next == GameState.Driving)
            {
                SaveSystem.Save();
            }

            StateChanged?.Invoke(next);
        }

        public void Pause()
        {
            if (State == GameState.Driving) SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State == GameState.Paused) SetState(GameState.Driving);
        }

        public void TogglePause()
        {
            if (State == GameState.Driving) Pause();
            else if (State == GameState.Paused) Resume();
        }

        public void ToMenu() => SetState(GameState.MainMenu);
        public void OpenGarage() => SetState(GameState.Garage);
    }
}
