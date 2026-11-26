using System;
using Opti.Core.Events;
using Opti.Game.Events;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Opti.Game.Input
{
    /// <summary>
    /// Lee el teclado con el Input System. Las acciones se crean por código para no depender
    /// de referencias desde el Inspector. La tecla Escape publica un pedido de pausa
    /// y Q usa el pergamino guardado.
    /// </summary>
    public sealed class InputSystemPlayerInput : IPlayerInput, IDisposable
    {
        private readonly InputAction _move;
        private readonly InputAction _jump;
        private readonly InputAction _pause;
        private readonly InputAction _usePowerUp;
        private readonly IEventBus _events;

        public InputSystemPlayerInput(IEventBus events)
        {
            _events = events;

            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            _jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _pause = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            _pause.performed += OnPause;
            _usePowerUp = new InputAction("UsePowerUp", InputActionType.Button, "<Keyboard>/q");

            _move.Enable();
            _jump.Enable();
            _pause.Enable();
            _usePowerUp.Enable();
        }

        public Vector2 Move => Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f);
        public bool JumpPressed => _jump.WasPressedThisFrame();
        public bool UsePowerUpPressed => _usePowerUp.WasPressedThisFrame();

        private void OnPause(InputAction.CallbackContext _) => _events.Publish(new PauseToggleRequested());

        public void Dispose()
        {
            _pause.performed -= OnPause;
            _move.Dispose();
            _jump.Dispose();
            _pause.Dispose();
            _usePowerUp.Dispose();
        }
    }
}
