using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using Opti.Game.Spatial;
using Opti.Game.Vfx;
using Opti.Game.View;
using UnityEngine;

namespace Opti.Game.Enemies
{
    /// <summary>
    /// Toda la lógica de enemigos en un solo sistema: movimiento, separación, altura del terreno,
    /// ataques (delegados a IEnemyBehaviour), daño, muerte y respawn de los que quedan lejos.
    /// Los enemigos no tienen MonoBehaviours ni física: con un <see cref="INavigationField"/> siguen el flow field
    /// (rodean barandas y suben por las escaleras), no suben escalones altos y toman la altura de la grilla;
    /// sin él, vuelven al comportamiento original (línea recta y raycast al piso).
    /// </summary>
    public sealed class EnemySystem : IUpdatable, IEnemySpawner, IEnemyRegistry, IEnemyActions
    {
        private const float SeparationRadius = 1.1f;
        // Con los radios ajustados a los modelos (más chicos que antes), 4 dejaba a la horda apiñada atravesándose.
        private const float SeparationStrength = 7f;
        private const int GroundUpdateStride = 4;
        private const float GroundProbeHeight = 6f;
        /// <summary>Cada cuántos frames revisa cada enemigo si tiene camino recto al jugador (se reparte entre frames).</summary>
        private const int DirectPathStride = 4;
        /// <summary>Margen mínimo entre el borde exterior del anillo de spawn y la distancia de reubicación.</summary>
        private const float RecycleMargin = 2f;
        /// <summary>Segundos que el cuerpo queda en el piso después de terminar "Morir", antes de volver al pool.</summary>
        private const float CorpseHoldSeconds = 0.4f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        /// <summary>Tinte de los enemigos congelados por el reloj de arena.</summary>
        private static readonly Color FrozenTint = new Color(0.55f, 0.75f, 1f, 1f);

        private readonly IPlayerTarget _player;
        private readonly IVfxService _vfx;
        private readonly INavigationField _navigation;
        private readonly IEventBus _events;
        private readonly WaveConfig _waves;
        private readonly Dictionary<EnemyKind, EnemyConfig> _configs = new Dictionary<EnemyKind, EnemyConfig>();
        private readonly Dictionary<EnemyKind, ObjectPool<EnemyEntity>> _pools = new Dictionary<EnemyKind, ObjectPool<EnemyEntity>>();
        private readonly Dictionary<EnemyKind, IEnemyBehaviour> _behaviours = new Dictionary<EnemyKind, IEnemyBehaviour>();
        private readonly List<EnemyEntity> _active;
        private readonly List<EnemyEntity> _cellBuffer = new List<EnemyEntity>(64);
        private readonly List<EnemyEntity> _nearestBuffer = new List<EnemyEntity>(64);
        private readonly Queue<EnemyEntity> _parked;
        /// <summary>Muertos reproduciendo "Morir": fuera de la grilla y del juego, esperando volver al pool.</summary>
        private readonly List<EnemyEntity> _dying;
        private readonly SpatialGrid<EnemyEntity> _grid = new SpatialGrid<EnemyEntity>(2f);
        private readonly MaterialPropertyBlock _frozenBlock = new MaterialPropertyBlock();
        private int _frame;
        private int _alive;
        /// <summary>Segundos que quedan del reloj de arena. Mientras es mayor a 0 ningún enemigo se mueve ni ataca.</summary>
        private float _freezeLeft;

        /// <param name="navigation">Opcional: sin campo de navegación los enemigos van en línea recta.</param>
        public EnemySystem(EnemyConfig[] configs, WaveConfig waves, IPlayerTarget player, IVfxService vfx,
            INavigationField navigation, IEventBus events, IUpdateScheduler scheduler, Transform poolRoot)
        {
            _player = player;
            _vfx = vfx;
            _navigation = navigation;
            _events = events;
            _waves = waves;
            _active = new List<EnemyEntity>(waves.maxAliveEnemies);
            _parked = new Queue<EnemyEntity>(waves.maxAliveEnemies); // Capacidad fija: Enqueue no aloca.
            _dying = new List<EnemyEntity>(waves.maxAliveEnemies);

            _behaviours[EnemyKind.Melee] = new MeleeBehaviour();
            _behaviours[EnemyKind.Ranged] = new RangedBehaviour();
            _behaviours[EnemyKind.Kamikaze] = new KamikazeBehaviour();

            var prewarm = Mathf.Max(8, waves.maxAliveEnemies / Mathf.Max(1, configs.Length));
            foreach (var config in configs)
            {
                // Una config incompleta no tiene que tirar abajo toda la escena: se avisa una vez y ese tipo no aparece.
                if (config == null || config.prefab == null)
                {
                    Debug.LogError(config == null
                        ? "[Opti] GameConfig.enemies tiene un elemento vacío."
                        : $"[Opti] {config.name} no tiene prefab asignado: ese tipo de enemigo no va a aparecer.", config);
                    continue;
                }

                var captured = config;
                _configs[config.kind] = config;
                var pool = new ObjectPool<EnemyEntity>(
                    () => new EnemyEntity(captured, Object.Instantiate(captured.prefab, poolRoot)),
                    e => e.View.SetActive(true),
                    e => e.View.SetActive(false),
                    prewarm,
                    waves.maxAliveEnemies);
                pool.Prewarm(prewarm);
                _pools[config.kind] = pool;
            }

            _frozenBlock.SetColor(BaseColorId, FrozenTint);
            events.Subscribe<EnemiesFrozen>(OnFrozen);
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Enemies));
        }

        public int AliveCount => _alive;

        public bool Spawn(EnemyKind kind, Vector3 position, float healthMultiplier, float speedMultiplier, bool elite)
        {
            if (_alive >= _waves.maxAliveEnemies || !_pools.TryGetValue(kind, out var pool))
                return false;

            var enemy = pool.Get();
            if (enemy == null)
                return false;

            var config = enemy.Config;
            var scale = elite ? _waves.elite.scale : 1f;
            enemy.MaxHealth = config.maxHealth * healthMultiplier * (elite ? _waves.elite.healthMultiplier : 1f);
            enemy.Health = enemy.MaxHealth;
            enemy.Speed = config.moveSpeed * speedMultiplier;
            enemy.Radius = config.radius * scale;
            enemy.Experience = config.experience * (elite ? _waves.elite.experienceMultiplier : 1);
            enemy.Elite = elite;
            enemy.AttackTimer = config.attackCooldown;
            enemy.Alive = true;
            enemy.Parked = false;
            enemy.DirectPath = false;
            enemy.Dying = false;
            position = PlaceOnGround(position);
            enemy.Position = position;
            enemy.GroundHeight = position.y;
            enemy.Transform.localScale = Vector3.one * scale;
            enemy.Transform.position = enemy.Position;
            StartWalking(enemy, Random.value);
            SetFrozenLook(enemy, _freezeLeft > 0f);

            _active.Add(enemy);
            _alive++;
            if (elite)
                _events.Publish(new EliteSpawned { Position = enemy.Position });
            return true;
        }

        public void Tick(float deltaTime)
        {
            _frame++;
            RemoveDead();
            TickDying(deltaTime);

            if (_freezeLeft > 0f)
            {
                _freezeLeft -= deltaTime;
                if (_freezeLeft > 0f)
                {
                    // Congelados: nadie se mueve ni ataca, pero la grilla se rehace para sacar a los muertos.
                    RebuildGrid();
                    return;
                }
                Unfreeze();
            }

            var playerPosition = _player.Position;
            var halfExtents = _waves.arenaHalfExtents;
            var recycle = _waves.recycle;
            var recycleStride = Mathf.Max(1, recycle.checkStride);
            var recycleDistance = Mathf.Max(recycle.distance, _waves.spawnDistance.y + RecycleMargin);
            var recycleDistanceSqr = recycleDistance * recycleDistance;
            var canRecycle = recycle.enabled && _player.IsAlive;

            for (var i = 0; i < _active.Count; i++)
            {
                var enemy = _active[i];
                if (!enemy.Alive || enemy.Parked)
                    continue;

                // El chequeo se reparte entre frames igual que el raycast al piso.
                if (canRecycle && (i + _frame) % recycleStride == 0
                    && PlanarDistanceSqr(enemy.Position, playerPosition) > recycleDistanceSqr)
                {
                    Park(enemy);
                    continue;
                }

                var velocity = _player.IsAlive
                    ? _behaviours[enemy.Config.kind].Tick(enemy, _player, this, deltaTime)
                    : Vector3.zero;

                if (!enemy.Alive) // Un kamikaze puede explotar dentro de su Tick.
                    continue;

                SetMoving(enemy, velocity.x * velocity.x + velocity.z * velocity.z > 0.04f);

                if (_navigation != null)
                    velocity = Steer(enemy, velocity, playerPosition, i);

                velocity += Separation(enemy) * SeparationStrength;

                var position = KeepOutOfPlayer(enemy.Position + velocity * deltaTime, playerPosition, enemy.Radius);
                position.x = Mathf.Clamp(position.x, -halfExtents.x, halfExtents.x);
                position.z = Mathf.Clamp(position.z, -halfExtents.y, halfExtents.y);

                if (_navigation != null)
                {
                    // Sin colliders: el campo frena los pasos inválidos (desliza contra el borde) y da la altura.
                    // Es una lectura de array, así que se hace todos los frames en lugar del raycast repartido.
                    position = _navigation.ConstrainMove(enemy.Position, position);
                    enemy.GroundHeight = _navigation.HeightAt(position, enemy.GroundHeight);
                }
                else if ((i + _frame) % GroundUpdateStride == 0)
                {
                    // El raycast al piso se reparte entre frames: cada enemigo lo hace 1 de cada N frames.
                    enemy.GroundHeight = SampleGround(position, enemy.GroundHeight);
                }
                position.y = Mathf.Lerp(position.y, enemy.GroundHeight, Mathf.Min(1f, 12f * deltaTime));

                var look = playerPosition - position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    enemy.Forward = look.normalized;

                enemy.Position = position;
                enemy.Transform.SetPositionAndRotation(position, Quaternion.LookRotation(enemy.Forward, Vector3.up));
            }

            RebuildGrid();
        }

        public void Query(Vector3 center, float radius, List<EnemyEntity> results)
        {
            results.Clear();
            _cellBuffer.Clear();
            _grid.QueryCells(center, radius + 1f, _cellBuffer);
            for (var i = 0; i < _cellBuffer.Count; i++)
            {
                var enemy = _cellBuffer[i];
                if (enemy.Alive && PlanarDistanceSqr(enemy.Position, center) <= Square(radius + enemy.Radius))
                    results.Add(enemy);
            }
        }

        public EnemyEntity FindNearest(Vector3 center, float maxRange)
        {
            // Usa la grilla: solo se miran las celdas dentro del rango, no todos los enemigos.
            Query(center, maxRange, _nearestBuffer);
            EnemyEntity best = null;
            var bestDistance = float.MaxValue;
            for (var i = 0; i < _nearestBuffer.Count; i++)
            {
                var distance = PlanarDistanceSqr(_nearestBuffer[i].Position, center);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = _nearestBuffer[i];
                }
            }
            return best;
        }

        public void FindNearest(Vector3 center, float maxRange, int count, List<EnemyEntity> results)
        {
            results.Clear();
            Query(center, maxRange, _nearestBuffer);

            // Selección parcial: para pocos objetivos (count chico) es más barato que ordenar toda la lista.
            while (results.Count < count && _nearestBuffer.Count > 0)
            {
                var bestIndex = 0;
                var bestDistance = PlanarDistanceSqr(_nearestBuffer[0].Position, center);
                for (var i = 1; i < _nearestBuffer.Count; i++)
                {
                    var distance = PlanarDistanceSqr(_nearestBuffer[i].Position, center);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        bestIndex = i;
                    }
                }

                results.Add(_nearestBuffer[bestIndex]);
                var last = _nearestBuffer.Count - 1;
                _nearestBuffer[bestIndex] = _nearestBuffer[last];
                _nearestBuffer.RemoveAt(last);
            }
        }

        public void Damage(EnemyEntity enemy, float amount)
        {
            if (!enemy.Alive)
                return;

            enemy.Health -= amount;
            _vfx.Play(VfxKind.Hit, enemy.Position + Vector3.up);
            _events.Publish(new EnemyDamaged { Kind = enemy.Config.kind, Position = enemy.Position });
            if (enemy.Health <= 0f)
                Kill(enemy, true);
        }

        public void MeleeHit(EnemyEntity enemy)
        {
            PlayAttack(enemy);
            _player.ApplyDamage(enemy.Config.damage);
        }

        public void FireProjectile(EnemyEntity enemy, Vector3 direction)
        {
            PlayAttack(enemy);
            _events.Publish(new EnemyProjectileFired
            {
                Origin = enemy.Position + Vector3.up,
                Direction = direction,
                Speed = enemy.Config.special,
                Damage = enemy.Config.damage
            });
        }

        public void Explode(EnemyEntity enemy)
        {
            var radius = enemy.Config.special;
            if (PlanarDistanceSqr(enemy.Position, _player.Position) <= Square(radius + _player.Radius))
                _player.ApplyDamage(enemy.Config.damage);

            _vfx.Play(VfxKind.Explosion, enemy.Position + Vector3.up * 0.5f);
            _events.Publish(new EnemyExploded { Position = enemy.Position });
            Kill(enemy, false);
        }

        public bool TryRespawnParked()
        {
            if (_parked.Count == 0 || !_player.IsAlive)
                return false;

            var enemy = _parked.Dequeue();
            var position = PlaceOnGround(SpawnRing.SampleInArc(_player.Position, _player.Facing,
                _waves.recycle.aheadArcDegrees, _waves.spawnDistance, _waves.arenaHalfExtents));
            enemy.GroundHeight = position.y;
            enemy.Position = position;
            enemy.Parked = false;
            enemy.DirectPath = false;
            enemy.Transform.position = position;
            enemy.View.SetActive(true);
            // Al reactivarse, el Animator vuelve a su estado por defecto (Caminar).
            StartWalking(enemy, Random.value);
            SetFrozenLook(enemy, _freezeLeft > 0f);
            return true;
        }

        /// <summary>
        /// Estaciona un enemigo que quedó demasiado lejos: se oculta y sale de la grilla, pero sigue vivo
        /// y contando para el tope. Reaparece cuando el spawner llama a <see cref="TryRespawnParked"/>.
        /// Es la misma instancia (sin pasar por el pool, sin Instantiate/Destroy) y conserva vida, élite
        /// y experiencia.
        /// </summary>
        private void Park(EnemyEntity enemy)
        {
            enemy.Parked = true;
            enemy.View.SetActive(false);
            _parked.Enqueue(enemy);
        }

        private void Kill(EnemyEntity enemy, bool byPlayer)
        {
            enemy.Alive = false;
            _alive--;
            if (_freezeLeft > 0f)
                SetFrozenLook(enemy, false); // El cuerpo cae con su color y su animación normales.

            // Solo las muertes a manos del jugador se animan: la explosión del kamikaze lo hace desaparecer.
            if (byPlayer && enemy.Animator != null && enemy.DeathDuration > 0f)
            {
                enemy.Dying = true;
                enemy.DeathTimer = enemy.DeathDuration + CorpseHoldSeconds;
                enemy.Animator.Play(CharacterAnimation.Morir, 0, 0f);
            }
            else
            {
                enemy.View.SetActive(false);
            }

            if (!byPlayer)
                return;

            _vfx.Play(VfxKind.Death, enemy.Position + Vector3.up * 0.5f);
            _events.Publish(new EnemyKilled
            {
                Kind = enemy.Config.kind,
                Position = enemy.Position,
                Experience = enemy.Experience,
                Elite = enemy.Elite
            });
        }

        /// <summary>
        /// Los muertos se devuelven al pool recién al frame siguiente, cuando ya no están en la grilla:
        /// así una consulta no puede devolver un enemigo reciclado en otra posición.
        /// </summary>
        private void RemoveDead()
        {
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var enemy = _active[i];
                if (enemy.Alive)
                    continue;

                var last = _active.Count - 1;
                _active[i] = _active[last];
                _active.RemoveAt(last);
                if (enemy.Dying)
                    _dying.Add(enemy); // La vista se devuelve al pool cuando termina "Morir".
                else
                    _pools[enemy.Config.kind].Release(enemy);
            }
        }

        /// <summary>Descuenta el tiempo de los que están muriendo y devuelve al pool los que terminaron.</summary>
        private void TickDying(float deltaTime)
        {
            for (var i = _dying.Count - 1; i >= 0; i--)
            {
                var enemy = _dying[i];
                enemy.DeathTimer -= deltaTime;
                if (enemy.DeathTimer > 0f)
                    continue;

                enemy.Dying = false;
                var last = _dying.Count - 1;
                _dying[i] = _dying[last];
                _dying.RemoveAt(last);
                _pools[enemy.Config.kind].Release(enemy); // onRelease oculta la vista.
            }
        }

        private void OnFrozen(EnemiesFrozen e)
        {
            if (e.Duration <= 0f)
                return;
            var wasFrozen = _freezeLeft > 0f;
            _freezeLeft = Mathf.Max(_freezeLeft, e.Duration);
            if (wasFrozen)
                return;
            for (var i = 0; i < _active.Count; i++)
            {
                var enemy = _active[i];
                if (enemy.Alive && !enemy.Parked)
                    SetFrozenLook(enemy, true);
            }
        }

        private void Unfreeze()
        {
            _freezeLeft = 0f;
            for (var i = 0; i < _active.Count; i++)
            {
                if (_active[i].Alive)
                    SetFrozenLook(_active[i], false);
            }
        }

        /// <summary>
        /// Congelado: Animator detenido y tinte azul pálido con un MaterialPropertyBlock (no instancia materiales).
        /// Al descongelar se saca el bloque, así los enemigos vuelven al SRP Batcher.
        /// </summary>
        private void SetFrozenLook(EnemyEntity enemy, bool frozen)
        {
            if (enemy.Animator != null)
                enemy.Animator.speed = frozen ? 0f : 1f;
            var renderers = enemy.Renderers;
            for (var i = 0; i < renderers.Length; i++)
                renderers[i].SetPropertyBlock(frozen ? _frozenBlock : null);
        }

        /// <summary>Arranca el ciclo de caminar desde un punto al azar, así una oleada no camina sincronizada.</summary>
        private static void StartWalking(EnemyEntity enemy, float normalizedTime)
        {
            enemy.Moving = true;
            if (enemy.Animator == null)
                return;
            enemy.Animator.SetBool(CharacterAnimation.Moving, true);
            enemy.Animator.Play(CharacterAnimation.Caminar, 0, normalizedTime);
        }

        /// <summary>Quieto ⇄ Caminar: el parámetro se manda solo cuando cambia.</summary>
        private static void SetMoving(EnemyEntity enemy, bool moving)
        {
            if (enemy.Moving == moving)
                return;
            enemy.Moving = moving;
            if (enemy.Animator != null)
                enemy.Animator.SetBool(CharacterAnimation.Moving, moving);
        }

        private static void PlayAttack(EnemyEntity enemy)
        {
            if (enemy.Animator != null)
                enemy.Animator.Play(CharacterAnimation.Atacar, 0, 0f);
        }

        /// <summary>
        /// El jugador es un cuerpo sólido para los enemigos: si el paso los deja más cerca que la suma de los radios
        /// (en el plano), se los saca hasta el borde. Sin esto la separación entre enemigos empujaba a los de la
        /// primera fila dentro del modelo del jugador.
        /// </summary>
        private Vector3 KeepOutOfPlayer(Vector3 position, Vector3 playerPosition, float radius)
        {
            var away = position - playerPosition;
            away.y = 0f;
            var minDistance = _player.Radius + radius;
            var distanceSqr = away.sqrMagnitude;
            if (distanceSqr >= minDistance * minDistance || distanceSqr < 0.0001f)
                return position;

            var push = away * (minDistance / Mathf.Sqrt(distanceSqr));
            position.x = playerPosition.x + push.x;
            position.z = playerPosition.z + push.z;
            return position;
        }

        private Vector3 Separation(EnemyEntity enemy)
        {
            _cellBuffer.Clear();
            _grid.QueryCells(enemy.Position, SeparationRadius, _cellBuffer);

            var push = Vector3.zero;
            for (var i = 0; i < _cellBuffer.Count; i++)
            {
                var other = _cellBuffer[i];
                if (other == enemy || !other.Alive)
                    continue;

                var away = enemy.Position - other.Position;
                away.y = 0f;
                var distanceSqr = away.sqrMagnitude;
                var minDistance = enemy.Radius + other.Radius;
                if (distanceSqr >= minDistance * minDistance || distanceSqr < 0.0001f)
                    continue;

                var distance = Mathf.Sqrt(distanceSqr);
                push += away / distance * (1f - distance / minDistance);
            }
            return push;
        }

        private void RebuildGrid()
        {
            _grid.Clear();
            for (var i = 0; i < _active.Count; i++)
            {
                var enemy = _active[i];
                if (enemy.Alive && !enemy.Parked)
                    _grid.Insert(enemy, enemy.Position);
            }
        }

        /// <summary>
        /// Corrige la velocidad de ir hacia el jugador cuando la recta está bloqueada (baranda, columnas, la plataforma
        /// vista desde abajo): conserva la rapidez que pidió el comportamiento y toma la dirección del flow field.
        /// Alejarse (el enemigo a distancia que retrocede) no se toca.
        /// </summary>
        private Vector3 Steer(EnemyEntity enemy, Vector3 velocity, Vector3 playerPosition, int index)
        {
            if ((index + _frame) % DirectPathStride == 0)
                enemy.DirectPath = _navigation.HasLineOfSight(enemy.Position, playerPosition);
            if (enemy.DirectPath)
                return velocity;

            var toPlayerX = playerPosition.x - enemy.Position.x;
            var toPlayerZ = playerPosition.z - enemy.Position.z;
            if (velocity.x * toPlayerX + velocity.z * toPlayerZ <= 0f)
                return velocity;
            if (!_navigation.TryGetDirection(enemy.Position, out var direction))
                return velocity;

            var speed = Mathf.Sqrt(velocity.x * velocity.x + velocity.z * velocity.z);
            return new Vector3(direction.x * speed, velocity.y, direction.z * speed);
        }

        /// <summary>Apoya un punto de spawn en el piso: en una celda caminable y alcanzable si hay campo, o con raycast.</summary>
        private Vector3 PlaceOnGround(Vector3 position)
        {
            if (_navigation != null)
                return _navigation.NearestWalkable(position);
            position.y = SampleGround(position, position.y);
            return position;
        }

        private static float SampleGround(Vector3 position, float fallback)
        {
            var origin = new Vector3(position.x, position.y + GroundProbeHeight, position.z);
            return Physics.Raycast(origin, Vector3.down, out var hit, GroundProbeHeight * 3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point.y
                : fallback;
        }

        private static float PlanarDistanceSqr(Vector3 a, Vector3 b)
        {
            var dx = a.x - b.x;
            var dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static float Square(float value) => value * value;
    }
}
