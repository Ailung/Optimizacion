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

        private GameContext _context;

        private void Awake()
        {
            _context = new GameContext(references, gameObject.scene);
            _context.Start();
        }

        private void OnDestroy()
        {
            _context?.Dispose();
            _context = null;
        }
    }
}
