using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using Opti.Game.Vfx;
using UnityEngine;

namespace Opti.Game.Progression
{
    /// <summary>
    /// Almas de XP (al morir un enemigo) y lo que sueltan los barriles: curación o un pergamino, sorteado con
    /// <see cref="LootTable"/> según la suerte del jugador.
    /// <list type="bullet">
    /// <item>Todo sale en un arco corto y queda flotando (el vaivén lo hace el shader, sin tocar el Transform).</item>
    /// <item>Dentro del radio de recolección vuela hacia el jugador acelerando y con una curva lateral.</item>
    /// <item>Las almas tienen tres tamaños según lo que valen. Cada <c>fuseInterval</c> segundos, las almas quietas
    /// del mismo tamaño que se juntan en una celda se funden en una del tamaño siguiente: en las rondas pesadas
    /// quedan muchos menos objetos vivos.</item>
    /// <item>La curación y los pergaminos se aplican al tomarlos (<see cref="IPowerUpEffects"/>).
    /// Ambos desaparecen si quedan demasiado tiempo en el piso.</item>
    /// </list>
    /// Todo sale de pools; si se llega al tope, el efecto se aplica directo para no perderlo ni crear más objetos.
    /// Sin alocaciones en el Tick: las listas y diccionarios se reservan en el constructor.
    /// </summary>
    public sealed class PickupSystem : IUpdatable
    {
        private const float CollectDistance = 0.8f;
        private const float RestHeight = 0.5f;
        private const float DropHeight = 0.9f;
        private const float GemSpread = 0.7f;
        private const float LootSpread = 0.4f;
        private const float FuseCellSize = 2f;
        private const float CurveStrength = 0.6f;
        private const float CurveFadeDistance = 4f;
        private const float ExpireShrinkSeconds = 1f;
        private const int MaxChain = 8;
        private const int HealPoolSize = 16;
        private const int PowerUpPoolSize = 8;
        private const int PowerUpKinds = 4;

        private sealed class Pickup
        {
            public GameObject View;
            public Transform Transform;
            public Vector3 BaseScale;
            public ObjectPool<Pickup> Pool;
            public Vector3 Position;
            public Vector3 DropFrom;
            public Vector3 DropTo;
            public float DropTimer;
            public PickupKind Kind;
            public int Tier;
            public int Experience;
            public bool Magnetized;
            public float Speed;
            /// <summary>Hacia qué lado curva el vuelo: -1 o 1.</summary>
            public float Side;
            /// <summary>Segundos hasta desaparecer del piso; 0 = no desaparece (almas).</summary>
            public float Life;
            /// <summary>Se fundió en otra alma: sale de la lista al terminar la pasada de fusión.</summary>
            public bool Removed;
        }

        private readonly List<Pickup> _active;
        private readonly ObjectPool<Pickup>[] _gems = new ObjectPool<Pickup>[GemTiers.Count];
        private readonly ObjectPool<Pickup> _heals;
        private readonly ObjectPool<Pickup> _magnets;
        private readonly ObjectPool<Pickup> _shields;
        private readonly ObjectPool<Pickup> _holyWaters;
        private readonly ObjectPool<Pickup> _hourglasses;
        private readonly IPlayerTarget _player;
        private readonly PlayerStats _stats;
        private readonly IExperienceSink _experience;
        private readonly IPowerUpEffects _powerUps;
        private readonly IVfxService _vfx;
        private readonly ProgressionConfig _config;
        private readonly GemSettings _gemSettings;
        private readonly LootConfig _loot;
        private readonly float _floorLifetime;
        private readonly IEventBus _events;

        // Fusión: lista enlazada por celda dentro de arrays reservados (cabeza por celda + "siguiente" por índice).
        private readonly Dictionary<int, int> _cellHeads;
        private readonly Dictionary<int, int> _cellCounts;
        private readonly int[] _next;

        private float _fuseTimer;
        private float _now;
        private float _lastSoulTime = float.NegativeInfinity;
        private int _chain;

        public PickupSystem(ProgressionConfig config, LootConfig loot, IPlayerTarget player, PlayerStats stats,
            IExperienceSink experience, IPowerUpEffects powerUps, IVfxService vfx, IEventBus events, IUpdateScheduler scheduler,
            Transform poolRoot)
        {
            _config = config;
            _gemSettings = config.gems ?? new GemSettings();
            _loot = loot;
            _player = player;
            _stats = stats;
            _experience = experience;
            _powerUps = powerUps;
            _vfx = vfx;
            _events = events;
            _floorLifetime = loot != null && loot.powerUps != null ? loot.powerUps.floorLifetime : 0f;

            var smallCount = Mathf.Max(1, config.maxPickups);
            var mediumCount = Mathf.Max(8, smallCount / 5);
            var largeCount = Mathf.Max(8, smallCount / 25);
            _gems[GemTiers.Small] = CreatePool(config.experienceGemPrefab, poolRoot, smallCount);
            _gems[GemTiers.Medium] = CreatePool(_gemSettings.mediumPrefab, poolRoot, mediumCount);
            _gems[GemTiers.Large] = CreatePool(_gemSettings.largePrefab, poolRoot, largeCount);
            _heals = CreatePool(config.healPickupPrefab, poolRoot, HealPoolSize);
            var scrolls = loot != null ? loot.powerUps : null;
            _magnets = CreatePool(loot != null ? loot.magnetPickupPrefab : null, poolRoot, PowerUpPoolSize);
            _shields = CreatePool(loot != null ? loot.shieldPickupPrefab : null, poolRoot, PowerUpPoolSize);
            _holyWaters = CreatePool(scrolls != null ? scrolls.holyWaterPrefab : null, poolRoot, PowerUpPoolSize);
            _hourglasses = CreatePool(scrolls != null ? scrolls.hourglassPrefab : null, poolRoot, PowerUpPoolSize);

            // Capacidad para todos los pools juntos: así Add nunca realoca la lista en gameplay.
            var capacity = smallCount + mediumCount + largeCount + HealPoolSize + PowerUpPoolSize * PowerUpKinds;
            _active = new List<Pickup>(capacity);
            _next = new int[capacity];
            _cellHeads = new Dictionary<int, int>(smallCount);
            _cellCounts = new Dictionary<int, int>(smallCount);
            _fuseTimer = _gemSettings.fuseInterval;

            events.Subscribe<EnemyKilled>(OnEnemyKilled);
            events.Subscribe<DestructibleBroken>(OnDestructibleBroken);
            events.Subscribe<PowerUpUsed>(OnPowerUpUsed);
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Pickups));
        }

        public void Tick(float deltaTime)
        {
            _now += deltaTime;
            var target = _player.Position + Vector3.up * 0.5f;
            var magnetSqr = _stats.PickupRadius * _stats.PickupRadius;

            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var pickup = _active[i];

                if (pickup.Life > 0f && !pickup.Magnetized)
                {
                    pickup.Life -= deltaTime;
                    if (pickup.Life <= 0f)
                    {
                        RemoveAt(i);
                        pickup.Pool.Release(pickup);
                        continue;
                    }
                    // El último segundo se achica: avisa que se va sin un parpadeo que distraiga.
                    if (pickup.Life < ExpireShrinkSeconds)
                        pickup.Transform.localScale = pickup.BaseScale * (pickup.Life / ExpireShrinkSeconds);
                }

                var offset = target - pickup.Position;
                var distanceSqr = offset.sqrMagnitude;
                if (!pickup.Magnetized && distanceSqr <= magnetSqr)
                    Magnetize(pickup);

                if (!pickup.Magnetized)
                {
                    if (pickup.DropTimer > 0f)
                        UpdateDrop(pickup, deltaTime);
                    continue;
                }

                if (distanceSqr <= CollectDistance * CollectDistance)
                {
                    // Swap-remove antes de aplicar el efecto: el imán recorre _active y no debe ver este pickup.
                    RemoveAt(i);
                    Collect(pickup);
                    continue;
                }

                Fly(pickup, offset, distanceSqr, deltaTime);
            }

            _fuseTimer -= deltaTime;
            if (_fuseTimer <= 0f)
            {
                _fuseTimer = Mathf.Max(0.05f, _gemSettings.fuseInterval);
                Fuse();
            }
        }

        /// <summary>Vuelo hacia el jugador: acelera hasta magnetSpeed y curva hacia un costado; la curva se apaga al acercarse.</summary>
        private void Fly(Pickup pickup, Vector3 offset, float distanceSqr, float deltaTime)
        {
            var distance = Mathf.Sqrt(distanceSqr);
            var direction = offset / distance;
            pickup.Speed = Mathf.Min(pickup.Speed + _gemSettings.acceleration * deltaTime, Mathf.Max(0.1f, _config.magnetSpeed));

            var curve = CurveStrength * Mathf.Clamp01(distance / CurveFadeDistance) * pickup.Side;
            var step = new Vector3(direction.x - direction.z * curve, direction.y, direction.z + direction.x * curve);
            pickup.Position += step.normalized * Mathf.Min(pickup.Speed * deltaTime, distance);
            pickup.Transform.position = pickup.Position;
        }

        /// <summary>Arco de salida: interpola en el piso y suma una parábola en altura.</summary>
        private void UpdateDrop(Pickup pickup, float deltaTime)
        {
            pickup.DropTimer -= deltaTime;
            var duration = Mathf.Max(0.01f, _gemSettings.dropDuration);
            var t = 1f - Mathf.Clamp01(pickup.DropTimer / duration);
            var position = Vector3.Lerp(pickup.DropFrom, pickup.DropTo, t);
            position.y += 4f * DropHeight * t * (1f - t);
            pickup.Position = position;
            pickup.Transform.position = position;
        }

        private void Magnetize(Pickup pickup)
        {
            pickup.Magnetized = true;
            pickup.DropTimer = 0f;
            pickup.Speed = _gemSettings.startSpeed;
            pickup.Transform.localScale = pickup.BaseScale; // Por si se estaba achicando al caducar.
        }

        private void Collect(Pickup pickup)
        {
            var chain = 0;
            if (pickup.Kind == PickupKind.Experience)
            {
                chain = NextChain();
                if (pickup.Tier > GemTiers.Small)
                    _vfx.Play(VfxKind.Collect, pickup.Position);
            }
            else
            {
                _vfx.Play(VfxKind.Collect, pickup.Position);
            }

            Apply(pickup.Kind, pickup.Experience);
            _events.Publish(new PickupCollected
            {
                Position = pickup.Position,
                Kind = pickup.Kind,
                Heal = pickup.Kind == PickupKind.Heal,
                Tier = pickup.Tier,
                Chain = chain
            });
            pickup.Pool.Release(pickup);
        }

        /// <summary>Cada alma que llega dentro de chainWindow de la anterior suma uno a la cadena (hasta 8).</summary>
        private int NextChain()
        {
            _chain = _now - _lastSoulTime <= _gemSettings.chainWindow ? Mathf.Min(_chain + 1, MaxChain) : 0;
            _lastSoulTime = _now;
            return _chain;
        }

        private void Apply(PickupKind kind, int experience)
        {
            switch (kind)
            {
                case PickupKind.Experience: _experience.AddExperience(experience); break;
                case PickupKind.Heal: _player.Heal(_config.healAmount); break;
                case PickupKind.None: break;
                default: _powerUps.Apply(kind); break;
            }
        }

        private void OnPowerUpUsed(PowerUpUsed used)
        {
            if (used.Kind == PickupKind.Magnet)
                MagnetizeAllSouls();
        }

        /// <summary>Imán: todas las almas de XP del mapa empiezan a volar hacia el jugador.</summary>
        private void MagnetizeAllSouls()
        {
            for (var i = 0; i < _active.Count; i++)
            {
                var pickup = _active[i];
                if (pickup.Kind == PickupKind.Experience && !pickup.Magnetized)
                    Magnetize(pickup);
            }
        }

        /// <summary>
        /// Para cada tamaño que se puede agrandar, agrupa las almas quietas por celda de 2 m. Cuando una celda junta
        /// <c>fuseCount</c>, se reemplazan por un alma del tamaño siguiente que vale la suma, en el centro del grupo.
        /// O(n) por tamaño, con diccionarios reservados en el constructor.
        /// </summary>
        private void Fuse()
        {
            var fuseCount = _gemSettings.fuseCount;
            if (fuseCount < 2)
                return;

            var fused = false;
            for (var tier = GemTiers.Small; tier < GemTiers.Count - 1; tier++)
            {
                var nextPool = _gems[tier + 1];
                if (nextPool == null)
                    continue;

                _cellHeads.Clear();
                _cellCounts.Clear();
                var count = _active.Count; // Las almas nuevas de esta pasada quedan afuera.
                for (var i = 0; i < count; i++)
                {
                    var pickup = _active[i];
                    if (pickup.Removed || pickup.Kind != PickupKind.Experience || pickup.Tier != tier
                        || pickup.Magnetized || pickup.DropTimer > 0f)
                        continue;

                    var key = CellKey(pickup.Position);
                    _next[i] = _cellHeads.TryGetValue(key, out var head) ? head : -1;
                    _cellHeads[key] = i;
                    var members = (_cellCounts.TryGetValue(key, out var n) ? n : 0) + 1;
                    if (members < fuseCount)
                    {
                        _cellCounts[key] = members;
                        continue;
                    }

                    if (!FuseCell(i, fuseCount, nextPool, tier + 1))
                        break; // El pool del tamaño siguiente está lleno: no se funde más hasta la próxima pasada.
                    fused = true;
                    _cellHeads.Remove(key);
                    _cellCounts.Remove(key);
                }
            }

            if (fused)
                RemoveFused();
        }

        private bool FuseCell(int lastIndex, int fuseCount, ObjectPool<Pickup> pool, int tier)
        {
            var result = pool.Get();
            if (result == null)
                return false;

            var experience = 0;
            var center = Vector3.zero;
            var index = lastIndex;
            for (var n = 0; n < fuseCount && index >= 0; n++)
            {
                var soul = _active[index];
                experience += soul.Experience;
                center += soul.Position;
                soul.Removed = true;
                index = _next[index];
            }
            center /= fuseCount;

            Setup(result, pool, center - Vector3.up * RestHeight, PickupKind.Experience, tier, experience, 0f);
            return true;
        }

        private void RemoveFused()
        {
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var pickup = _active[i];
                if (!pickup.Removed)
                    continue;
                RemoveAt(i);
                pickup.Removed = false;
                pickup.Pool.Release(pickup);
            }
        }

        private static int CellKey(Vector3 position)
        {
            var x = Mathf.FloorToInt(position.x / FuseCellSize) + 32768;
            var z = Mathf.FloorToInt(position.z / FuseCellSize) + 32768;
            return (x << 16) | (z & 0xFFFF);
        }

        private void OnEnemyKilled(EnemyKilled killed)
        {
            var tier = GemTiers.For(killed.Experience, _gemSettings);
            // Sin prefab para ese tamaño, se usa el más grande que exista.
            while (tier > GemTiers.Small && _gems[tier] == null)
                tier--;
            if (!Drop(_gems[tier], killed.Position, PickupKind.Experience, tier, killed.Experience, GemSpread))
                _experience.AddExperience(killed.Experience);
        }

        private void OnDestructibleBroken(DestructibleBroken broken)
        {
            if (_loot == null)
                return;

            var kind = LootTable.Roll(_loot, _stats.Luck, Random.value);
            if (kind == PickupKind.None)
                return;

            if (!Drop(PoolFor(kind), broken.Position, kind, 0, 0, LootSpread))
                Apply(kind, 0);
        }

        private ObjectPool<Pickup> PoolFor(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Heal: return _heals;
                case PickupKind.Magnet: return _magnets;
                case PickupKind.Shield: return _shields;
                case PickupKind.HolyWater: return _holyWaters;
                case PickupKind.Hourglass: return _hourglasses;
                default: return _gems[GemTiers.Small];
            }
        }

        private bool Drop(ObjectPool<Pickup> pool, Vector3 ground, PickupKind kind, int tier, int experience, float spread)
        {
            var pickup = pool?.Get();
            if (pickup == null)
                return false;
            Setup(pickup, pool, ground, kind, tier, experience, spread);
            return true;
        }

        /// <param name="ground">Punto del piso de donde sale; el pickup flota a <see cref="RestHeight"/> sobre él.</param>
        private void Setup(Pickup pickup, ObjectPool<Pickup> pool, Vector3 ground, PickupKind kind, int tier, int experience,
            float spread)
        {
            var from = ground + Vector3.up * RestHeight;
            var to = from;
            if (spread > 0f)
            {
                var angle = Random.value * Mathf.PI * 2f;
                var radius = spread * (0.4f + 0.6f * Random.value);
                to.x += Mathf.Cos(angle) * radius;
                to.z += Mathf.Sin(angle) * radius;
            }

            pickup.Pool = pool;
            pickup.Kind = kind;
            pickup.Tier = tier;
            pickup.Experience = experience;
            pickup.Magnetized = false;
            pickup.Removed = false;
            pickup.Speed = 0f;
            pickup.Side = Random.value < 0.5f ? -1f : 1f;
            pickup.Life = kind == PickupKind.Experience ? 0f : _floorLifetime;
            pickup.DropFrom = from;
            pickup.DropTo = to;
            pickup.DropTimer = _gemSettings.dropDuration;
            pickup.Position = from;
            pickup.Transform.localScale = pickup.BaseScale;
            pickup.Transform.position = from;
            _active.Add(pickup);
        }

        private void RemoveAt(int index)
        {
            var last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
        }

        private static ObjectPool<Pickup> CreatePool(GameObject prefab, Transform root, int size)
        {
            if (prefab == null)
                return null;

            var pool = new ObjectPool<Pickup>(
                () =>
                {
                    var view = Object.Instantiate(prefab, root);
                    return new Pickup { View = view, Transform = view.transform, BaseScale = view.transform.localScale };
                },
                p => p.View.SetActive(true),
                p => p.View.SetActive(false),
                size,
                size);
            pool.Prewarm(Mathf.Max(1, size / 2));
            return pool;
        }
    }
}
