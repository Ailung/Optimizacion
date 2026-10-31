using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Un sonido configurable desde el Inspector: qué clips usa, cómo varía y cuántas veces puede sonar.
    /// Se lee en cada reproducción, así que los cambios en Play Mode se escuchan en el momento.
    /// </summary>
    [CreateAssetMenu(menuName = "Opti/Audio/Sound Cue", fileName = "SoundCue")]
    public sealed class SoundCue : ScriptableObject
    {
        [Tooltip("Se elige uno al azar en cada reproducción, sin repetir el anterior.")]
        public AudioClip[] clips;
        public AudioChannel channel = AudioChannel.World;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Pitch mínimo y máximo. Variarlo un poco evita que un sonido repetido canse.")]
        public Vector2 pitchRange = new Vector2(0.95f, 1.05f);
        [Tooltip("0 = 2D (se escucha igual en todos lados), 1 = 3D (se atenúa con la distancia).")]
        [Range(0f, 1f)] public float spatialBlend = 1f;
        [Tooltip("Si no quedan voces libres en el canal, un sonido más importante corta a uno menos importante.")]
        [Range(0, 100)] public int importance = 50;
        [Tooltip("Copias de este sonido que pueden sonar a la vez. Las que sobran se descartan.")]
        [Min(1)] public int maxInstances = 4;
        [Tooltip("Segundos mínimos entre dos reproducciones. Evita 50 impactos idénticos en el mismo frame.")]
        [Min(0f)] public float minInterval = 0.05f;
        [Tooltip("Sigue sonando con el juego en pausa (por ejemplo el sonido de subir de nivel).")]
        public bool playDuringPause;
    }
}
