using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Opti.Core.Pooling
{
    /// <summary>
    /// Crea pools de GameObjects a partir de un prefab. Los objetos se activan/desactivan
    /// en lugar de instanciarse/destruirse, y cuelgan de un contenedor para mantener ordenada la jerarquía.
    /// </summary>
    public static class GameObjectPoolFactory
    {
        public static ObjectPool<GameObject> Create(GameObject prefab, Transform container, int prewarm, int maxSize)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));

            var pool = new ObjectPool<GameObject>(
                () => Object.Instantiate(prefab, container),
                go => go.SetActive(true),
                go => go.SetActive(false),
                prewarm,
                maxSize);

            pool.Prewarm(prewarm);
            return pool;
        }
    }
}
