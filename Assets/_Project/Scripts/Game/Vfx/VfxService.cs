using System.Collections.Generic;
using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Vfx
{
    /// <summary>
    /// Efectos de partículas reutilizables. Cada efecto sale de un pool, se reproduce
    /// y vuelve al pool cuando termina su lifetime: no hay Instantiate/Destroy en gameplay.
    /// Si el pool de un efecto se agota, se descarta el efecto (es solo visual).
    /// </summary>
    public sealed class VfxService : IVfxService, IUpdatable
    {
        private sealed class Instance
        {
            public GameObject View;
            public ParticleSystem Particles;
        }

        private struct Playing
        {
            public Instance Instance;
            public ObjectPool<Instance> Pool;
            public float TimeLeft;
        }

        private readonly Dictionary<VfxKind, ObjectPool<Instance>> _pools = new Dictionary<VfxKind, ObjectPool<Instance>>();
        private readonly Dictionary<VfxKind, float> _lifetimes = new Dictionary<VfxKind, float>();
        private readonly List<Playing> _playing = new List<Playing>(256);

        public VfxService(VfxConfig config, Transform poolRoot, IUpdateScheduler scheduler)
        {
            foreach (var entry in config.entries)
            {
                if (entry.prefab == null)
                    continue;

                var prefab = entry.prefab;
                var pool = new ObjectPool<Instance>(
                    () =>
                    {
                        var view = Object.Instantiate(prefab, poolRoot);
                        return new Instance { View = view, Particles = view.GetComponent<ParticleSystem>() };
                    },
                    i => i.View.SetActive(true),
                    i => i.View.SetActive(false),
                    entry.poolSize,
                    entry.poolSize);
                pool.Prewarm(entry.poolSize);
                _pools[entry.kind] = pool;
                _lifetimes[entry.kind] = entry.lifetime;
            }

            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Vfx));
        }

        public void Play(VfxKind kind, Vector3 position) => Play(kind, position, Quaternion.identity);

        public void Play(VfxKind kind, Vector3 position, Quaternion rotation)
        {
            if (!_pools.TryGetValue(kind, out var pool))
                return;

            var instance = pool.Get();
            if (instance == null)
                return;

            instance.View.transform.SetPositionAndRotation(position, rotation);
            if (instance.Particles != null)
                instance.Particles.Play(true);

            _playing.Add(new Playing { Instance = instance, Pool = pool, TimeLeft = _lifetimes[kind] });
        }

        public void Tick(float deltaTime)
        {
            for (var i = _playing.Count - 1; i >= 0; i--)
            {
                var playing = _playing[i];
                playing.TimeLeft -= deltaTime;
                if (playing.TimeLeft > 0f)
                {
                    _playing[i] = playing;
                    continue;
                }

                if (playing.Instance.Particles != null)
                    playing.Instance.Particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                playing.Pool.Release(playing.Instance);

                var last = _playing.Count - 1;
                _playing[i] = _playing[last];
                _playing.RemoveAt(last);
            }
        }
    }
}
