using Opti.Game.Config;
using Opti.Game.View;
using UnityEngine;

namespace Opti.Game.Enemies
{
    /// <summary>
    /// Estado de un enemigo (modelo). El GameObject es solo la vista: no tiene scripts propios
    /// y lo mueve EnemySystem. Las instancias se reciclan con un pool.
    /// </summary>
    public sealed class EnemyEntity
    {
        public EnemyEntity(EnemyConfig config, GameObject view)
        {
            Config = config;
            View = view;
            Transform = view.transform;
            // GetComponent solo acá, al crear la instancia del pool; nunca en el Tick.
            Animator = view.GetComponentInChildren<Animator>(true);
            Renderers = view.GetComponentsInChildren<Renderer>(true);
            DeathDuration = CharacterAnimation.ClipLength(Animator, "Morir");
        }

        public readonly EnemyConfig Config;
        public readonly GameObject View;
        public readonly Transform Transform;
        /// <summary>Animator del modelo, o null si la vista es estática (las primitivas de prueba).</summary>
        public readonly Animator Animator;
        /// <summary>Renderers de la vista, para teñirla con un MaterialPropertyBlock (congelado por el reloj de arena).</summary>
        public readonly Renderer[] Renderers;
        /// <summary>Largo del clip "Morir"; 0 si no hay animación de muerte y la vista se oculta en el acto.</summary>
        public readonly float DeathDuration;

        public Vector3 Position;
        public Vector3 Forward = Vector3.forward;
        public float Health;
        public float MaxHealth;
        public float Speed;
        public float Radius;
        public float AttackTimer;
        public float GroundHeight;
        public bool Alive;
        /// <summary>Quedó lejos del jugador: está oculto y fuera de la grilla esperando su turno de respawn.</summary>
        public bool Parked;
        public bool Elite;
        /// <summary>La recta hasta el jugador está libre (se recalcula cada pocos frames): no hace falta el flow field.</summary>
        public bool DirectPath;
        public int Experience;
        /// <summary>Último valor enviado al parámetro "Moving" del Animator (se manda solo cuando cambia).</summary>
        public bool Moving;
        /// <summary>Murió por el jugador y está reproduciendo "Morir": ya no juega, pero la vista sigue visible.</summary>
        public bool Dying;
        public float DeathTimer;
    }
}
