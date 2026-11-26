using System;
using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Flow;
using Opti.Game.Progression;
using Opti.Game.Waves;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Opti.Game.UI
{
    /// <summary>
    /// Arma toda la UI (Canvas uGUI) a partir del <see cref="UiSkin"/> y decide qué pantalla se ve según
    /// el estado de la partida. Clase C# pura: no hay MonoBehaviours de UI propios.
    /// <para>
    /// Optimizaciones de esta capa:
    /// un Canvas por pantalla (y Canvas anidados en el HUD para lo que cambia seguido);
    /// ocultar = apagar el componente Canvas, nunca el GameObject (<see cref="UiScreen"/>);
    /// las pantallas ocultas no tienen lógica registrada en el UpdateManager;
    /// todos los sprites en un único SpriteAtlas; cartas, sellos y avisos en pools;
    /// textos numéricos con <c>TMP_Text.SetText</c> (sin strings nuevos por frame);
    /// el HUD se redibuja solo con dirty flag, 4 veces por segundo.
    /// </para>
    /// </summary>
    public sealed class GameUiPresenter : IDisposable
    {
        private readonly IGameFlow _flow;
        private readonly IUpgradeSelection _upgrades;
        private readonly IRoundClock _clock;
        private readonly IEventBus _events;
        private readonly GameObject _root;
        private readonly UiRunStats _stats = new UiRunStats();
        private readonly UiPalette _palette;
        private readonly LoadoutModel _loadout;

        private readonly MainMenuScreen _mainMenu;
        private readonly HudScreen _hud;
        private readonly DamageFlashOverlay _damageFlash;
        private readonly LevelUpScreen _levelUp;
        private readonly PauseScreen _pause;
        private readonly ResultScreen _result;

        private readonly Action<EnemyKilled> _onKilled;
        private readonly Action<PlayerHealthChanged> _onHealth;
        private readonly Action<PlayerDamaged> _onDamaged;
        private readonly Action<ExperienceChanged> _onExperience;
        private readonly Action<RoundStarted> _onRoundStarted;
        private readonly Action<EliteSpawned> _onElite;
        private readonly Action<PickupCollected> _onPickup;
        private readonly Action<PlayerShieldChanged> _onShield;
        private readonly Action<PowerUpStored> _onPowerUpStored;
        private readonly Action<PowerUpUsed> _onPowerUpUsed;

        public GameUiPresenter(UiSkin skin, WaveConfig waves, UpgradeCatalog catalog, IGameFlow flow,
            IUpgradeSelection upgrades, IRoundClock clock, IEventBus events, IUpdateScheduler scheduler, Scene scene)
        {
            _flow = flow;
            _upgrades = upgrades;
            _clock = clock;
            _events = events;

            // Toda la UI se crea acá, al iniciar la escena. Durante la partida no se instancia nada.
            // Se mueve a la escena del Bootstrap: si se creara durante una recarga de escena podría caer en la
            // escena vieja y destruirse junto con ella, dejando la UI nueva sin Canvas.
            _root = new GameObject("[UI]");
            SceneManager.MoveGameObjectToScene(_root, scene);
            CreateEventSystem(_root.transform);
            var factory = new UiFactory(skin);
            _palette = factory.Palette;
            var parent = _root.transform;
            _loadout = new LoadoutModel(catalog, events);

            _hud = new HudScreen(factory, parent, _stats, clock, _loadout, waves, scheduler);
            _damageFlash = new DamageFlashOverlay(factory, parent, scheduler);
            _levelUp = new LevelUpScreen(factory, parent, upgrades, _stats, catalog != null ? catalog.optionsPerLevelUp : 3, scheduler);
            _pause = new PauseScreen(factory, parent, flow, _stats, clock, _loadout,
                waves != null ? waves.roundDuration : 60f, scheduler);
            _result = new ResultScreen(factory, parent, flow, scheduler);
            _mainMenu = new MainMenuScreen(factory, parent, flow, scheduler);

            flow.StateChanged += OnStateChanged;
            upgrades.OptionsOffered += OnOptionsOffered;
            upgrades.SelectionClosed += OnSelectionClosed;

            // Los delegados se crean una vez y se guardan para poder desuscribirlos en Dispose.
            _onKilled = _ => { _stats.Kills++; _stats.Dirty = true; };
            _onHealth = e => { _stats.Health = e.Current; _stats.MaxHealth = e.Max; _stats.Dirty = true; };
            _onDamaged = _ => _damageFlash.Flash();
            _onExperience = e =>
            {
                _stats.Experience = e.Current;
                _stats.ExperienceRequired = e.Required;
                _stats.Level = e.Level;
                _stats.Dirty = true;
            };
            _onRoundStarted = e => _hud.Toasts.Push()?.SetNumber("Ronda {0}", e.Round, _palette.ink);
            _onElite = _ => _hud.Toasts.Push()?.SetText("¡Llegó la élite!", _palette.waxRed);
            _onPickup = OnPickup;
            _onShield = e =>
            {
                if (e.Active)
                    _hud.ShieldStarted(e.Duration);
                else
                    _hud.ShieldEnded();
            };

            events.Subscribe(_onKilled);
            events.Subscribe(_onHealth);
            events.Subscribe(_onDamaged);
            events.Subscribe(_onExperience);
            events.Subscribe(_onRoundStarted);
            events.Subscribe(_onElite);
            events.Subscribe(_onPickup);
            events.Subscribe(_onShield);
            _onPowerUpStored = OnPowerUpStored;
            _onPowerUpUsed = OnPowerUpUsed;
            events.Subscribe(_onPowerUpStored);
            events.Subscribe(_onPowerUpUsed);

            OnStateChanged(flow.State);
        }

        private void OnPickup(PickupCollected e)
        {
            if (e.Kind == PickupKind.Heal)
                _hud.Toasts.Push()?.SetText("Curación", _palette.powerUps.heal);
        }

        private void OnPowerUpStored(PowerUpStored e)
        {
            _hud.ShowPowerUp(e.Kind);
            _hud.Toasts.Push()?.SetText(StoredText(e.Kind), _palette.powerUps.Get(e.Kind));
        }

        private void OnPowerUpUsed(PowerUpUsed e)
        {
            _hud.ShowPowerUp(PickupKind.None);
            _hud.Toasts.Push()?.SetText(UsedText(e.Kind), _palette.powerUps.Get(e.Kind));
        }

        // Textos constantes: no se arma ningún string en gameplay.
        private static string StoredText(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Magnet: return "Pergamino de imán (Q)";
                case PickupKind.Shield: return "Pergamino de escudo (Q)";
                case PickupKind.HolyWater: return "Agua bendita (Q)";
                case PickupKind.Hourglass: return "Reloj de arena (Q)";
                default: return "Pergamino (Q)";
            }
        }

        private static string UsedText(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Magnet: return "Imán: las almas vienen a vos";
                case PickupKind.Shield: return "Escudo protector";
                case PickupKind.HolyWater: return "¡Agua bendita!";
                case PickupKind.Hourglass: return "El tiempo se detiene";
                default: return string.Empty;
            }
        }

        private void OnStateChanged(GameState state)
        {
            var finished = state == GameState.Victory || state == GameState.Defeat;
            _mainMenu.SetVisible(state == GameState.MainMenu);
            _hud.SetVisible(state == GameState.Playing || state == GameState.Paused);
            _pause.SetVisible(state == GameState.Paused);
            if (finished)
            {
                _levelUp.Close();
                _damageFlash.Hide();
                _result.ShowResult(state == GameState.Victory, _clock.Round, _clock.TotalRounds, _stats.Kills);
            }
            else
            {
                _result.Hide();
            }
        }

        private void OnOptionsOffered(IReadOnlyList<UpgradeOption> options) => _levelUp.Offer(options);

        private void OnSelectionClosed() => _levelUp.Close();

        private static void CreateEventSystem(Transform parent)
        {
            // uGUI necesita un EventSystem para los clics; el módulo es el del Input System nuevo.
            var go = new GameObject("EventSystem");
            go.transform.SetParent(parent, false);
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        public void Dispose()
        {
            _flow.StateChanged -= OnStateChanged;
            _upgrades.OptionsOffered -= OnOptionsOffered;
            _upgrades.SelectionClosed -= OnSelectionClosed;
            _events.Unsubscribe(_onKilled);
            _events.Unsubscribe(_onHealth);
            _events.Unsubscribe(_onDamaged);
            _events.Unsubscribe(_onExperience);
            _events.Unsubscribe(_onRoundStarted);
            _events.Unsubscribe(_onElite);
            _events.Unsubscribe(_onPickup);
            _events.Unsubscribe(_onShield);
            _events.Unsubscribe(_onPowerUpStored);
            _events.Unsubscribe(_onPowerUpUsed);
            _loadout.Dispose();

            // No se ocultan las pantallas: al cerrar la escena Unity puede haber destruido ya los Canvas
            // (tocarlos tira MissingReferenceException). Tampoco hace falta para la lógica: GameContext saca el
            // UpdateManager del PlayerLoop y lo vacía. Solo se destruye la raíz si todavía existe.
            if (_root != null)
                Object.Destroy(_root);
        }
    }
}
