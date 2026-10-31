namespace Opti.Game.Audio
{
    /// <summary>
    /// Referencia a un sonido ya registrado en el <see cref="ISoundPlayer"/>. Es un índice a un array,
    /// así reproducir no busca en ningún diccionario. <see cref="None"/> representa un sonido sin asignar:
    /// reproducirlo no hace nada, y por eso un hueco vacío en el Inspector nunca tira errores.
    /// </summary>
    public readonly struct SoundHandle
    {
        public static readonly SoundHandle None = new SoundHandle(-1);

        internal readonly int Index;

        internal SoundHandle(int index)
        {
            Index = index;
        }

        public bool IsValid => Index >= 0;
    }
}
