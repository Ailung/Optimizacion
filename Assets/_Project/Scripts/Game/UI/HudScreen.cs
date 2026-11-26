using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Config;
using Opti.Game.Waves;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>
    /// HUD de la partida, repartido en tres Canvas según cuánto cambia cada cosa:
    /// <list type="bullet">
    /// <item><b>Estático</b> (raíz): pergaminos, marcos, íconos y el arsenal (cambia solo al subir de nivel).</item>
    /// <item><b>Dinámico</b> (anidado): reloj, ronda, bajas, barras y escudo. Se refresca 4 veces por segundo
    /// y solo si algo cambió; reconstruirlo no toca los pergaminos del Canvas estático.</item>
    /// <item><b>Avisos</b> (anidado): los avisos flotantes, que se animan cada frame mientras existen.</item>
    /// </list>
    /// No tiene GraphicRaycaster: nada del HUD se puede clickear.
    /// </summary>
    public sealed class HudScreen : UiScreen
    {
        private const float RefreshInterval = 0.25f;
        private const float SlotSize = 58f;
        private const float SlotStep = 68f;

        private readonly UiRunStats _stats;
        private readonly IRoundClock _clock;
        private readonly LoadoutModel _loadout;
        private readonly int _eliteEvery;

        private readonly TextMeshProUGUI _round, _timer, _elite, _kills, _hp, _level, _xpPercent, _shieldTime;
        private readonly Image _hpFill, _xpFill, _shieldSeal, _shieldIcon;
        private readonly ObjectPool<SealView> _seals;
        private readonly SealView[] _shownSeals;
        private readonly RectTransform _loadoutColumn;
        private int _shownSealCount;

        private int _shownSeconds = -1;
        private int _shownRound = -1;
        private float _shieldLeft;
        private int _shownShieldSeconds = -1;

        public HudScreen(UiFactory f, Transform parent, UiRunStats stats, IRoundClock clock, LoadoutModel loadout,
            WaveConfig waves, IUpdateScheduler scheduler)
            : base(f.RootCanvas("Hud", parent, 0, interactive: false), scheduler, maxNestedCanvases: 2)
        {
            _stats = stats;
            _clock = clock;
            _loadout = loadout;
            _eliteEvery = waves != null ? Mathf.Max(1, waves.elite.everyRounds) : 5;
            var p = f.Palette;

            var top = new Vector2(0.5f, 1f);
            var topRight = new Vector2(1f, 1f);
            var left = new Vector2(0f, 0.5f);
            var bottom = new Vector2(0.5f, 0f);
            var bottomRight = new Vector2(1f, 0f);
            var center = new Vector2(0.5f, 0.5f);

            // ---------------------------------------------------------------- Canvas estático
            f.Image("RoundBanner", Content, UiSpriteId.Banner, Color.white, top, new Vector2(0f, -58f), new Vector2(320f, 96f));
            f.Image("EliteStrip", Content, UiSpriteId.Parchment, Color.white, top, new Vector2(0f, -122f), new Vector2(330f, 40f));
            f.Image("EliteDot", Content, UiSpriteId.Seal, p.waxRed, top, new Vector2(-138f, -122f), new Vector2(20f, 20f));

            var killsTag = f.Image("KillsTag", Content, UiSpriteId.Parchment, Color.white, topRight, new Vector2(-88f, -40f), new Vector2(150f, 56f));
            killsTag.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.5f);
            f.Image("KillsIcon", killsTag.rectTransform, UiSpriteId.IconSkull, p.ink, center, new Vector2(-34f, 0f), new Vector2(26f, 26f));

            _loadoutColumn = f.Rect("Loadout", Content, left, new Vector2(18f + SlotSize * 0.5f, 0f), new Vector2(SlotSize, SlotStep * 6f));
            var capacity = loadout.Capacity;
            for (var i = 0; i < capacity; i++)
                f.Image("Slot", _loadoutColumn, UiSpriteId.SlotEmpty, new Color(p.parchment.r, p.parchment.g, p.parchment.b, 0.55f),
                    center, SlotPosition(i, capacity), new Vector2(SlotSize, SlotSize));
            _seals = new ObjectPool<SealView>(() => new SealView(f, _loadoutColumn, SlotSize, 0f),
                onGet: s => s.SetVisible(true), onRelease: s => s.SetVisible(false), initialCapacity: capacity, maxSize: capacity);
            _seals.Prewarm(capacity);
            _shownSeals = new SealView[capacity];

            var bars = f.Image("BarsPanel", Content, UiSpriteId.Parchment, Color.white, bottom, new Vector2(0f, 64f), new Vector2(600f, 104f)).rectTransform;
            f.Image("HeartIcon", bars, UiSpriteId.IconHeart, p.waxRed, center, new Vector2(-262f, 13f), new Vector2(24f, 24f));
            f.Image("HpFrame", bars, UiSpriteId.InkFrame, p.inkMuted, center, new Vector2(-20f, 13f), new Vector2(420f, 20f));
            f.Image("XpFrame", bars, UiSpriteId.InkFrame, p.inkMuted, center, new Vector2(-20f, -15f), new Vector2(420f, 12f));

            // ---------------------------------------------------------------- Canvas dinámico
            var dynamicCanvas = AddNested(f.NestedCanvas("HudDynamic", Content));
            var dyn = dynamicCanvas.transform;
            _round = f.Text("Round", dyn, "Ronda 1 de 20", true, 18f, p.inkMuted, TextAlignmentOptions.Center, top, new Vector2(0f, -32f), new Vector2(260f, 24f));
            _timer = f.Text("Timer", dyn, "1:00", true, 42f, p.ink, TextAlignmentOptions.Center, top, new Vector2(0f, -68f), new Vector2(260f, 46f));
            _elite = f.Text("Elite", dyn, string.Empty, false, 17f, p.waxRed, TextAlignmentOptions.Center, top, new Vector2(10f, -122f), new Vector2(270f, 26f));
            _elite.fontStyle = FontStyles.Italic | FontStyles.Bold;
            _kills = f.Text("Kills", dyn, "0", true, 26f, p.ink, TextAlignmentOptions.Left, topRight, new Vector2(-62f, -40f), new Vector2(80f, 32f));

            var barsDyn = f.Rect("Bars", dyn, bottom, new Vector2(0f, 64f), new Vector2(600f, 104f));
            _hpFill = f.Fill("HpFill", barsDyn, p.waxRed, center, new Vector2(-20f, 13f), new Vector2(414f, 14f));
            _hp = f.Text("Hp", barsDyn, string.Empty, true, 20f, p.ink, TextAlignmentOptions.Right, center, new Vector2(240f, 13f), new Vector2(84f, 26f));
            _xpFill = f.Fill("XpFill", barsDyn, p.waxBlue, center, new Vector2(-20f, -15f), new Vector2(414f, 6f));
            _level = f.Text("Level", barsDyn, string.Empty, true, 17f, p.waxBlue, TextAlignmentOptions.Center, center, new Vector2(-262f, -15f), new Vector2(60f, 22f));
            _xpPercent = f.Text("XpPercent", barsDyn, string.Empty, false, 15f, p.inkMuted, TextAlignmentOptions.Right, center, new Vector2(240f, -15f), new Vector2(84f, 22f));
            _xpPercent.fontStyle = FontStyles.Italic;

            _shieldSeal = f.Image("ShieldSeal", dyn, UiSpriteId.Seal, p.waxBlue, bottomRight, new Vector2(-54f, 54f), new Vector2(72f, 72f));
            _shieldIcon = f.Image("ShieldIcon", dyn, UiSpriteId.IconShield, p.sealText, bottomRight, new Vector2(-54f, 60f), new Vector2(26f, 26f));
            _shieldTime = f.Text("ShieldTime", dyn, string.Empty, false, 15f, p.sealText, TextAlignmentOptions.Center, bottomRight, new Vector2(-54f, 38f), new Vector2(60f, 20f));
            _shieldTime.fontStyle = FontStyles.Bold;
            SetShieldVisible(false);

            // ---------------------------------------------------------------- Canvas de avisos
            var toastCanvas = AddNested(f.NestedCanvas("HudToasts", Content));
            Toasts = new ToastFeed(f, toastCanvas.transform, scheduler);

            loadout.Changed += RebuildLoadout;
            RebuildLoadout();
            // Pausable: con el juego en pausa nada del HUD cambia y el reloj del escudo se congela.
            EnableLogic(UpdateRegistration.Every(RefreshInterval, UpdateOrder.Ui));
        }

        public ToastFeed Toasts { get; }

        public void ShieldStarted(float duration)
        {
            _shieldLeft = duration;
            _shownShieldSeconds = -1;
            SetShieldVisible(duration > 0f);
        }

        public void ShieldEnded()
        {
            _shieldLeft = 0f;
            SetShieldVisible(false);
        }

        public override void Tick(float deltaTime)
        {
            var seconds = Mathf.CeilToInt(Mathf.Max(0f, _clock.TimeLeft));
            if (seconds != _shownSeconds)
            {
                _shownSeconds = seconds;
                _timer.SetText("{0}:{1:00}", seconds / 60, seconds % 60);
            }

            var round = Mathf.Max(1, _clock.Round);
            if (round != _shownRound)
            {
                _shownRound = round;
                _round.SetText("Ronda {0} de {1}", round, _clock.TotalRounds);
                RefreshElite(round);
            }

            if (_shieldLeft > 0f)
            {
                _shieldLeft -= deltaTime;
                var shieldSeconds = Mathf.CeilToInt(Mathf.Max(0f, _shieldLeft));
                if (shieldSeconds != _shownShieldSeconds)
                {
                    _shownShieldSeconds = shieldSeconds;
                    _shieldTime.SetText("{0}s", shieldSeconds);
                }
            }

            if (!_stats.Dirty)
                return;
            _stats.Dirty = false;

            _kills.SetText("{0}", _stats.Kills);
            _hp.SetText("{0}/{1}", Mathf.CeilToInt(_stats.Health), Mathf.CeilToInt(_stats.MaxHealth));
            _hpFill.fillAmount = Mathf.Clamp01(_stats.Health / Mathf.Max(1f, _stats.MaxHealth));
            var xp = Mathf.Clamp01((float)_stats.Experience / Mathf.Max(1, _stats.ExperienceRequired));
            _xpFill.fillAmount = xp;
            _level.SetText("Nv {0}", _stats.Level);
            _xpPercent.SetText("{0}%", Mathf.FloorToInt(xp * 100f));
        }

        protected override void OnShow()
        {
            // Fuerza un refresco completo: mientras estuvo oculto pudieron cambiar cosas.
            _shownSeconds = -1;
            _shownRound = -1;
            _stats.Dirty = true;
            Tick(0f);
            Toasts.Resume();
        }

        protected override void OnHide() => Toasts.Suspend();

        private void RefreshElite(int round)
        {
            var left = _eliteEvery - round % _eliteEvery;
            if (round % _eliteEvery == 0)
                _elite.text = "¡Ronda de élite!";
            else if (left == 1)
                _elite.text = "La élite llega la próxima ronda";
            else
                _elite.SetText("La élite llega en {0} rondas", left);
        }

        /// <summary>Devuelve todos los sellos al pool y vuelve a pedir uno por mejora. Pasa solo al subir de nivel.</summary>
        private void RebuildLoadout()
        {
            for (var i = 0; i < _shownSealCount; i++)
                _seals.Release(_shownSeals[i]);
            _shownSealCount = 0;

            var capacity = _shownSeals.Length;
            for (var i = 0; i < _loadout.Count && i < capacity; i++)
            {
                var seal = _seals.Get();
                if (seal == null)
                    break;
                seal.Bind(_loadout[i]);
                seal.Rect.anchoredPosition = SlotPosition(i, capacity);
                _shownSeals[_shownSealCount++] = seal;
            }
        }

        private void SetShieldVisible(bool visible)
        {
            _shieldSeal.enabled = visible;
            _shieldIcon.enabled = visible;
            _shieldTime.enabled = visible;
        }

        private static Vector2 SlotPosition(int index, int count) =>
            new Vector2(0f, (count - 1) * SlotStep * 0.5f - index * SlotStep);
    }
}
