using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.View
{
    /// <summary>
    /// Cámara cenital que sigue al jugador. Corre en LateUpdate, después de mover todo.
    /// Cuando el jugador recibe daño suma un temblor corto que decae; el seguimiento se calcula
    /// sobre la posición sin temblor para que el sacudón no se acumule en el Lerp.
    /// </summary>
    public sealed class CameraFollowSystem : IUpdatable
    {
        private readonly Transform _camera;
        private readonly IPlayerTarget _player;
        private readonly DamageFeedbackSettings _feedback;
        private readonly Vector3 _offset;
        private const float Sharpness = 8f;

        private Vector3 _followPosition;
        private float _shakeTimer;

        public CameraFollowSystem(Transform camera, IPlayerTarget player, DamageFeedbackSettings feedback,
            IEventBus events, IUpdateScheduler scheduler)
        {
            _camera = camera;
            _player = player;
            _feedback = feedback;
            _offset = camera.position - player.Position;
            _followPosition = camera.position;
            events.Subscribe<PlayerDamaged>(_ => _shakeTimer = _feedback.shakeDuration);
            scheduler.Register(this, UpdateRegistration.Late(UpdateOrder.Camera));
        }

        public void Tick(float deltaTime)
        {
            var target = _player.Position + _offset;
            _followPosition = Vector3.Lerp(_followPosition, target, 1f - Mathf.Exp(-Sharpness * deltaTime));

            var position = _followPosition;
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= deltaTime;
                var strength = _feedback.cameraShake * Mathf.Clamp01(_shakeTimer / _feedback.shakeDuration);
                position += new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * strength;
            }
            _camera.position = position;
        }
    }
}
