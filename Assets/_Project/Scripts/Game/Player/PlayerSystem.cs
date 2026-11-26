using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Input;
using UnityEngine;

namespace Opti.Game.Player
{
    /// <summary>
    /// Movimiento (WASD + salto), vida e invulnerabilidad del jugador.
    /// El GameObject del jugador solo aporta el CharacterController y la vista.
    /// </summary>
    public sealed class PlayerSystem : IUpdatable, IPlayerTarget
    {
        private readonly CharacterController _controller;
        private readonly Transform _transform;
        private readonly IPlayerInput _input;
        private readonly IEventBus _events;
        private readonly PlayerConfig _config;
        private readonly PlayerStats _stats;

        private float _health;
        private float _verticalVelocity;
        private float _invulnerableTimer;
        private float _shieldTimer;
        private Vector3 _facing = Vector3.forward;

        public PlayerSystem(CharacterController controller, IPlayerInput input, IEventBus events,
            PlayerConfig config, PlayerStats stats, IUpdateScheduler scheduler)
        {
            _controller = controller;
            _transform = controller.transform;
            _input = input;
            _events = events;
            _config = config;
            _stats = stats;
            _health = stats.MaxHealth;

            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Player));
        }

        public Vector3 Position => _transform.position;
        public Vector3 Facing => _facing;
        public float Radius => _config.radius;
        public bool IsAlive => _health > 0f;
        public bool IsShielded => _shieldTimer > 0f;
        /// <summary>Hay input de movimiento este frame (lo usa la animación: Quieto ⇄ Caminar).</summary>
        public bool IsMoving { get; private set; }

        public void PublishHealth() => _events.Publish(new PlayerHealthChanged { Current = _health, Max = _stats.MaxHealth });

        public void Tick(float deltaTime)
        {
            if (!IsAlive)
            {
                IsMoving = false;
                return;
            }

            if (_invulnerableTimer > 0f)
                _invulnerableTimer -= deltaTime;

            if (_shieldTimer > 0f)
            {
                _shieldTimer -= deltaTime;
                if (_shieldTimer <= 0f)
                    _events.Publish(new PlayerShieldChanged { Active = false });
            }

            var input = _input.Move;
            var planar = new Vector3(input.x, 0f, input.y);
            IsMoving = planar.sqrMagnitude > 0.0001f;
            if (IsMoving)
            {
                _facing = planar.normalized;
                _transform.rotation = Quaternion.LookRotation(_facing, Vector3.up);
            }

            if (_controller.isGrounded)
            {
                // Pequeña fuerza hacia abajo para que isGrounded no parpadee en rampas.
                _verticalVelocity = -2f;
                if (_input.JumpPressed)
                {
                    _verticalVelocity = Mathf.Sqrt(_config.jumpHeight * -2f * _config.gravity);
                    _events.Publish(new PlayerJumped { Position = Position });
                }
            }

            _verticalVelocity += _config.gravity * deltaTime;

            var motion = planar * _stats.MoveSpeed;
            motion.y = _verticalVelocity;
            _controller.Move(motion * deltaTime);
        }

        public void ApplyDamage(float amount)
        {
            if (!IsAlive || _invulnerableTimer > 0f || _shieldTimer > 0f || amount <= 0f)
                return;

            _invulnerableTimer = _config.invulnerability;
            _health = Mathf.Max(0f, _health - amount);
            PublishHealth();
            _events.Publish(new PlayerDamaged { Amount = amount, Position = Position });

            if (!IsAlive)
                _events.Publish(new PlayerDied());
        }

        public void GrantShield(float duration)
        {
            if (!IsAlive || duration <= 0f)
                return;
            // Agarrar otro escudo con uno activo lo renueva, no lo acumula.
            _shieldTimer = Mathf.Max(_shieldTimer, duration);
            _events.Publish(new PlayerShieldChanged { Active = true, Duration = _shieldTimer });
        }

        public void Heal(float amount)
        {
            if (!IsAlive)
                return;
            _health = Mathf.Min(_stats.MaxHealth, _health + amount);
            PublishHealth();
        }
    }
}
