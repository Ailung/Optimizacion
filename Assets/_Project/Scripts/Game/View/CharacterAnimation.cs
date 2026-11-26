using UnityEngine;

namespace Opti.Game.View
{
    /// <summary>
    /// Nombres de estados y parámetros que comparten los Animator Controllers de los personajes
    /// (los genera el menú "Opti > Personajes"). Se hashean una vez: en el Tick nunca se usan strings.
    /// </summary>
    public static class CharacterAnimation
    {
        public static readonly int Quieto = Animator.StringToHash("Quieto");
        public static readonly int Caminar = Animator.StringToHash("Caminar");
        public static readonly int Atacar = Animator.StringToHash("Atacar");
        public static readonly int Morir = Animator.StringToHash("Morir");

        /// <summary>Parámetro bool: el personaje se está desplazando (Quieto ⇄ Caminar lo resuelve el controller).</summary>
        public static readonly int Moving = Animator.StringToHash("Moving");

        /// <summary>Capa del jugador con máscara de torso: el ataque se mezcla sin cortar el caminar de las piernas.</summary>
        public const int PlayerAttackLayer = 1;

        /// <summary>Duración del clip con ese nombre, o 0 si el controller no lo tiene. Solo para inicializar (aloca).</summary>
        public static float ClipLength(Animator animator, string clipName)
        {
            if (animator == null || animator.runtimeAnimatorController == null)
                return 0f;

            var clips = animator.runtimeAnimatorController.animationClips;
            for (var i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].name == clipName)
                    return clips[i].length;
            }
            return 0f;
        }
    }
}
