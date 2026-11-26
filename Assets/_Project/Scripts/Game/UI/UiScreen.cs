using Opti.Core.Loop;
using UnityEngine;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>
    /// Pantalla de UI con su propio Canvas (y opcionalmente Canvas anidados).
    /// <para>
    /// Mostrar y ocultar <b>nunca</b> activa ni desactiva el GameObject: apaga el componente
    /// <see cref="Canvas"/> (deja de dibujarse sin destruir su malla ya generada, así volver a mostrarla
    /// no reconstruye nada) y el <see cref="GraphicRaycaster"/> (deja de recibir clics). SetActive en cambio
    /// dispara OnDisable/OnEnable en cada gráfico hijo y obliga a reconstruir todo el Canvas al volver.
    /// </para>
    /// <para>
    /// Además, una pantalla oculta pausa su lógica: si tiene Tick se desregistra del UpdateManager
    /// al ocultarse y se vuelve a registrar al mostrarse, así no gasta CPU mientras no se ve.
    /// </para>
    /// </summary>
    public abstract class UiScreen : IUpdatable
    {
        private readonly Canvas[] _canvases;
        private int _canvasCount;
        private readonly GraphicRaycaster _raycaster;
        private readonly IUpdateScheduler _scheduler;
        private UpdateRegistration _registration;
        private bool _hasLogic;
        private bool _logicRunning;

        protected UiScreen(Canvas root, IUpdateScheduler scheduler, int maxNestedCanvases = 0)
        {
            Root = root;
            _scheduler = scheduler;
            _canvases = new Canvas[1 + maxNestedCanvases];
            _canvases[0] = root;
            _canvasCount = 1;
            _raycaster = root.GetComponent<GraphicRaycaster>();
            if (_raycaster != null)
                _raycaster.enabled = false;
        }

        public Canvas Root { get; }
        public Transform Content => Root.transform;
        public bool IsVisible { get; private set; }

        /// <summary>Registra un Canvas anidado para que se prenda y apague junto con la pantalla.</summary>
        protected Canvas AddNested(Canvas nested)
        {
            _canvases[_canvasCount++] = nested;
            nested.enabled = IsVisible;
            return nested;
        }

        /// <summary>La pantalla tiene lógica por frame: corre solo mientras está visible.</summary>
        protected void EnableLogic(in UpdateRegistration registration)
        {
            _registration = registration;
            _hasLogic = true;
        }

        public void Show()
        {
            if (IsVisible)
                return;
            IsVisible = true;
            SetCanvases(true);
            OnShow();
            if (_hasLogic && !_logicRunning)
            {
                _scheduler.Register(this, _registration);
                _logicRunning = true;
            }
        }

        public void Hide()
        {
            if (!IsVisible)
                return;
            IsVisible = false;
            SetCanvases(false);
            if (_logicRunning)
            {
                _scheduler.Unregister(this);
                _logicRunning = false;
            }
            OnHide();
        }

        public void SetVisible(bool visible)
        {
            if (visible)
                Show();
            else
                Hide();
        }

        public virtual void Tick(float deltaTime)
        {
        }

        protected virtual void OnShow()
        {
        }

        protected virtual void OnHide()
        {
        }

        private void SetCanvases(bool enabled)
        {
            for (var i = 0; i < _canvasCount; i++)
                _canvases[i].enabled = enabled;
            if (_raycaster != null)
                _raycaster.enabled = enabled;
        }
    }
}
