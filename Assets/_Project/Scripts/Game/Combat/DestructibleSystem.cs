using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Game.Events;
using UnityEngine;

namespace Opti.Game.Combat
{
    /// <summary>
    /// Objetos destructibles del mapa (barriles, cajas). Son los hijos de un contenedor en la escena,
    /// recibido desde el Bootstrap: no se buscan por nombre ni con FindObjectOfType.
    /// Al romperse publican DestructibleBroken y el sistema de pickups suelta una curación.
    /// </summary>
    public sealed class DestructibleSystem
    {
        private sealed class Destructible
        {
            public GameObject View;
            public Vector3 Position;
            public float Health;
        }

        private readonly List<Destructible> _items = new List<Destructible>();
        private readonly IEventBus _events;

        public DestructibleSystem(Transform root, float health, IEventBus events)
        {
            _events = events;
            if (root == null)
                return;

            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                _items.Add(new Destructible { View = child.gameObject, Position = child.position, Health = health });
            }
        }

        public int Hit(Vector3 center, float radius, float damage, Vector3 forward, float minDot)
        {
            var hits = 0;
            for (var i = _items.Count - 1; i >= 0; i--)
            {
                var item = _items[i];
                var offset = item.Position - center;
                offset.y = 0f;
                if (offset.sqrMagnitude > radius * radius)
                    continue;
                if (minDot > -1f && offset.sqrMagnitude > 0.0001f && Vector3.Dot(offset.normalized, forward) < minDot)
                    continue;

                hits++;
                item.Health -= damage;
                if (item.Health > 0f)
                    continue;

                item.View.SetActive(false);
                _items.RemoveAt(i);
                _events.Publish(new DestructibleBroken { Position = item.Position });
            }
            return hits;
        }
    }
}
