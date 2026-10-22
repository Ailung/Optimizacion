using Opti.Core.Loop;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.View
{
    /// <summary>Cámara cenital que sigue al jugador. Corre en LateUpdate, después de mover todo.</summary>
    public sealed class CameraFollowSystem : IUpdatable
    {
        private readonly Transform _camera;
        private readonly IPlayerTarget _player;
        private readonly Vector3 _offset;
        private const float Sharpness = 8f;

        public CameraFollowSystem(Transform camera, IPlayerTarget player, IUpdateScheduler scheduler)
        {
            _camera = camera;
            _player = player;
            _offset = camera.position - player.Position;
            scheduler.Register(this, UpdateRegistration.Late(UpdateOrder.Camera));
        }

        public void Tick(float deltaTime)
        {
            var target = _player.Position + _offset;
            _camera.position = Vector3.Lerp(_camera.position, target, 1f - Mathf.Exp(-Sharpness * deltaTime));
        }
    }
}
