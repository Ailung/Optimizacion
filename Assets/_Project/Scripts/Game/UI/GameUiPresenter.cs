using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Events;
using Opti.Game.Flow;
using Opti.Game.Progression;
using Opti.Game.Waves;
using UnityEngine;
using UnityEngine.UIElements;

namespace Opti.Game.UI
{
    /// <summary>
    /// Presenter de toda la UI (UI Toolkit): menú inicial, HUD, pausa, level-up y resultado.
    /// Clase C# pura: lee el UIDocument por nombre de elemento y no necesita campos del Inspector.
    /// Los textos del HUD se marcan "sucios" con cada evento y se redibujan 4 veces por segundo,
    /// así 100 bajas por segundo no generan 100 strings por segundo.
    /// </summary>
    public sealed class GameUiPresenter : IUpdatable
    {
        private const float RefreshInterval = 0.25f;
        private const string DamageFlashOn = "damage-flash--on";
        private const long DamageFlashHoldMs = 60;

        private readonly UIDocument _document;
        private readonly IGameFlow _flow;
        private readonly IUpgradeSelection _upgrades;
        private readonly IRoundClock _clock;

        private VisualElement _hud, _mainMenu, _pauseMenu, _levelUp, _result;
        private Label _round, _timer, _kills, _level, _hp, _resultTitle, _resultDetail;
        private VisualElement _hpFill, _xpFill, _damageFlash;
        private IVisualElementScheduledItem _damageFlashOff;
        private readonly Button[] _options = new Button[3];
        private bool _bound;

        private int _killCount;
        private int _shownSeconds = -1;
        private bool _hudDirty = true;
        private float _hpCurrent = 1f, _hpMax = 1f;
        private int _xpCurrent, _xpRequired = 1, _playerLevel = 1;

        public GameUiPresenter(UIDocument document, IGameFlow flow, IUpgradeSelection upgrades, IRoundClock clock,
            IEventBus events, IUpdateScheduler scheduler)
        {
            _document = document;
            _flow = flow;
            _upgrades = upgrades;
            _clock = clock;

            flow.StateChanged += OnStateChanged;
            upgrades.OptionsOffered += ShowOptions;
            upgrades.SelectionClosed += HideOptions;
            events.Subscribe<EnemyKilled>(_ => { _killCount++; _hudDirty = true; });
            events.Subscribe<RoundStarted>(_ => _hudDirty = true);
            events.Subscribe<PlayerHealthChanged>(e => { _hpCurrent = e.Current; _hpMax = e.Max; _hudDirty = true; });
            events.Subscribe<PlayerDamaged>(_ => FlashDamage());
            events.Subscribe<ExperienceChanged>(e => { _xpCurrent = e.Current; _xpRequired = e.Required; _playerLevel = e.Level; _hudDirty = true; });

            // No pausable: la UI tiene que seguir respondiendo con el juego en pausa.
            scheduler.Register(this, UpdateRegistration.Every(RefreshInterval, UpdateOrder.Ui, pausable: false));
        }

        public void Tick(float deltaTime)
        {
            // El rootVisualElement recién existe después del OnEnable del UIDocument,
            // que puede correr después del Awake del Bootstrap: se enlaza en el primer tick.
            if (!_bound && !TryBind())
                return;

            var seconds = Mathf.CeilToInt(Mathf.Max(0f, _clock.TimeLeft));
            if (seconds != _shownSeconds)
            {
                _shownSeconds = seconds;
                _timer.text = $"{seconds / 60:00}:{seconds % 60:00}";
            }

            if (!_hudDirty)
                return;
            _hudDirty = false;

            _round.text = $"Ronda {Mathf.Max(1, _clock.Round)}/{_clock.TotalRounds}";
            _kills.text = $"Bajas: {_killCount}";
            _level.text = $"Nivel {_playerLevel}";
            _hp.text = $"{Mathf.CeilToInt(_hpCurrent)} / {Mathf.CeilToInt(_hpMax)}";
            _hpFill.style.width = Length.Percent(100f * Mathf.Clamp01(_hpCurrent / _hpMax));
            _xpFill.style.width = Length.Percent(100f * Mathf.Clamp01((float)_xpCurrent / _xpRequired));
        }

        private bool TryBind()
        {
            var root = _document != null ? _document.rootVisualElement : null;
            if (root == null)
                return false;

            _hud = root.Q("hud");
            _mainMenu = root.Q("main-menu");
            _pauseMenu = root.Q("pause-menu");
            _levelUp = root.Q("levelup-panel");
            _result = root.Q("result-panel");

            _round = root.Q<Label>("round-label");
            _timer = root.Q<Label>("timer-label");
            _kills = root.Q<Label>("kills-label");
            _level = root.Q<Label>("level-label");
            _hp = root.Q<Label>("hp-label");
            _hpFill = root.Q("hp-fill");
            _xpFill = root.Q("xp-fill");
            _damageFlash = root.Q("damage-flash");
            // Se crea una sola vez y se reprograma en cada golpe: no aloca un callback por golpe.
            _damageFlashOff = _damageFlash.schedule.Execute(() => _damageFlash.RemoveFromClassList(DamageFlashOn));
            _damageFlashOff.Pause();
            _resultTitle = root.Q<Label>("result-title");
            _resultDetail = root.Q<Label>("result-detail");

            root.Q<Button>("play-button").clicked += _flow.StartGame;
            root.Q<Button>("quit-button").clicked += _flow.Quit;
            root.Q<Button>("resume-button").clicked += _flow.TogglePause;
            root.Q<Button>("restart-button").clicked += _flow.Restart;
            root.Q<Button>("pause-quit-button").clicked += _flow.Quit;
            root.Q<Button>("result-restart-button").clicked += _flow.Restart;
            root.Q<Button>("result-quit-button").clicked += _flow.Quit;

            for (var i = 0; i < _options.Length; i++)
            {
                var index = i;
                _options[i] = root.Q<Button>($"option-{i}");
                _options[i].clicked += () => _upgrades.Choose(index);
            }

            _bound = true;
            OnStateChanged(_flow.State);
            SetVisible(_levelUp, false);
            return true;
        }

        private void OnStateChanged(GameState state)
        {
            if (!_bound)
                return;

            SetVisible(_mainMenu, state == GameState.MainMenu);
            SetVisible(_hud, state != GameState.MainMenu);
            SetVisible(_pauseMenu, state == GameState.Paused);
            SetVisible(_result, state == GameState.Victory || state == GameState.Defeat);
            if (state == GameState.Victory || state == GameState.Defeat)
                SetVisible(_levelUp, false);

            if (state == GameState.Victory)
            {
                _resultTitle.text = "¡VICTORIA!";
                _resultDetail.text = $"Sobreviviste las {_clock.TotalRounds} rondas con {_killCount} bajas.";
            }
            else if (state == GameState.Defeat)
            {
                _resultTitle.text = "GAME OVER";
                _resultDetail.text = $"Caíste en la ronda {_clock.Round} con {_killCount} bajas.";
            }
        }

        private void ShowOptions(IReadOnlyList<UpgradeOption> options)
        {
            if (!_bound)
                return;

            for (var i = 0; i < _options.Length; i++)
            {
                var visible = i < options.Count;
                SetVisible(_options[i], visible);
                if (!visible)
                    continue;

                var option = options[i];
                var level = option.IsValid ? (option.NextLevel == 1 ? "NUEVO" : $"Nivel {option.NextLevel}") : string.Empty;
                _options[i].text = $"<b>{option.Title}</b>  {level}\n{option.Description}";
            }

            SetVisible(_levelUp, true);
        }

        private void FlashDamage()
        {
            if (!_bound)
                return;

            // La clase pone el borde rojo al instante; al quitarla, la transición del USS lo desvanece.
            _damageFlash.AddToClassList(DamageFlashOn);
            _damageFlashOff.ExecuteLater(DamageFlashHoldMs);
        }

        private void HideOptions() => SetVisible(_levelUp, false);

        private static void SetVisible(VisualElement element, bool visible)
        {
            if (element != null)
                element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
