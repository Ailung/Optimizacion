using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.View
{
    /// <summary>
    /// Traduce el estado del jugador a su Animator: Quieto ⇄ Caminar según el input, el Tajo en una capa
    /// de torso (las piernas siguen caminando) y "Morir" al perder. El Animator no tiene scripts propios:
    /// este sistema en C# puro le manda parámetros y estados por hash, sin alocar.
    /// </summary>
    public sealed class PlayerAnimationSystem : IUpdatable
    {
        private readonly Animator _animator;
        private readonly PlayerSystem _player;
        private bool _moving;
        private bool _dead;

        public PlayerAnimationSystem(Animator animator, PlayerSystem player, IEventBus events, IUpdateScheduler scheduler)
        {
            _animator = animator;
            _player = player;
            _animator.SetBool(CharacterAnimation.Moving, false);

            events.Subscribe<WeaponFired>(OnWeaponFired);
            events.Subscribe<PlayerDied>(OnPlayerDied);
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Player + 10));
        }

        public void Tick(float deltaTime)
        {
            if (_dead)
                return;

            var moving = _player.IsMoving;
            if (moving == _moving)
                return;
            _moving = moving;
            _animator.SetBool(CharacterAnimation.Moving, moving);
        }

        private void OnWeaponFired(WeaponFired e)
        {
            if (!_dead && e.Kind == WeaponKind.Melee)
                _animator.Play(CharacterAnimation.Atacar, CharacterAnimation.PlayerAttackLayer, 0f);
        }

        private void OnPlayerDied(PlayerDied e)
        {
            _dead = true;
            // La derrota pausa el juego (timeScale = 0): la caída se anima con tiempo real.
            _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            _animator.SetLayerWeight(CharacterAnimation.PlayerAttackLayer, 0f);
            _animator.SetBool(CharacterAnimation.Moving, false);
            _animator.Play(CharacterAnimation.Morir, 0, 0f);
        }
    }
}
