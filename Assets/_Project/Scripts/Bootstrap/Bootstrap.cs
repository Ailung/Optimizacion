using Opti.Game.Audio;
using UnityEngine;

namespace Opti.Bootstrap
{
    /// <summary>
    /// MonoBehaviour propio #1 de 3 permitidos. Punto de arranque de la escena de gameplay:
    /// en Awake arma el <see cref="GameContext"/> y en OnDestroy lo desarma.
    /// No tiene Update(): el Game Loop corre en el PlayerLoop a través del UpdateManager.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Bootstrap : MonoBehaviour
    {
        [SerializeField] private SceneReferences references;

        /// <summary>
        /// Lo único que pasa de una escena a otra: la música, para que no se corte al reiniciar o cambiar de mapa.
        /// Es estado del Bootstrap, el único Singleton permitido por la consigna; nadie lo consulta desde afuera.
        /// </summary>
        private static readonly MusicHandoff Music = new MusicHandoff();

        private GameContext _context;

        private void Awake()
        {
            _context = new GameContext(references, gameObject.scene, Music);
            _context.Start();
        }

        private void OnDestroy()
        {
            _context?.Dispose();
            _context = null;
        }
    }
}
