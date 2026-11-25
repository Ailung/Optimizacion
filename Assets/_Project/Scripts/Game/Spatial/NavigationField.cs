using Opti.Core.Loop;
using Opti.Game.Config;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Spatial
{
    /// <summary>
    /// Navegación de enemigos sin NavMesh ni física: una grilla de alturas (por defecto 1 m) que se mide una sola vez
    /// con raycasts y un flow field (BFS desde la celda del jugador) que se recalcula como mucho 4 veces por segundo
    /// y solo si el jugador cambió de celda. Cada enemigo lee su dirección en O(1): el costo no crece con la cantidad
    /// de enemigos, a diferencia de un NavMeshAgent por enemigo.
    /// Todo vive en arrays reservados en el constructor: el Tick no aloca.
    /// </summary>
    public sealed class NavigationField : INavigationField, IUpdatable
    {
        private const int Unreached = int.MaxValue;
        /// <summary>Muestras por celda: centro y cuatro puntos cerca de las esquinas (a 0,35 del lado).</summary>
        private const float SampleOffset = 0.35f;
        /// <summary>Anillos de celdas que se revisan para encontrar una caminable cerca.</summary>
        private const int SearchRadius = 8;

        private static readonly int[] OffsetX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] OffsetZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        private readonly IPlayerTarget _target;
        private readonly float _cellSize;
        private readonly float _inverseCellSize;
        private readonly float _maxStep;
        private readonly float _probeHeight;
        private readonly float _directRangeSqr;
        private readonly float _originX;
        private readonly float _originZ;
        private readonly int _width;
        private readonly int _depth;
        private readonly float[] _height;
        private readonly bool[] _walkable;
        private readonly int[] _distance;
        private readonly int[] _queue;
        private int _targetCell = -1;
        private bool _baked;
        private bool _hasField;

        public NavigationField(NavigationSettings settings, Vector2 halfExtents, IPlayerTarget target, IUpdateScheduler scheduler)
        {
            _target = target;
            _cellSize = Mathf.Max(0.25f, settings.cellSize);
            _inverseCellSize = 1f / _cellSize;
            _maxStep = settings.maxStep;
            _probeHeight = settings.probeHeight;
            _directRangeSqr = settings.directRange * settings.directRange;
            _width = Mathf.Max(1, Mathf.CeilToInt(halfExtents.x * 2f * _inverseCellSize));
            _depth = Mathf.Max(1, Mathf.CeilToInt(halfExtents.y * 2f * _inverseCellSize));
            _originX = -_width * _cellSize * 0.5f;
            _originZ = -_depth * _cellSize * 0.5f;

            var cells = _width * _depth;
            _height = new float[cells];
            _walkable = new bool[cells];
            _distance = new int[cells];
            _queue = new int[cells];

            scheduler.Register(this, UpdateRegistration.Every(settings.repathInterval, UpdateOrder.Navigation));
        }

        /// <summary>Celdas caminables medidas (útil para depurar desde un test o el Profiler).</summary>
        public int WalkableCount { get; private set; }

        public void Tick(float deltaTime)
        {
            EnsureBaked();
            Repath(false);
        }

        public bool TryGetDirection(Vector3 position, out Vector3 direction)
        {
            direction = Vector3.zero;
            EnsureBaked();
            if (!_hasField)
                return false;

            var cell = CellOf(position);
            if (cell < 0 || _distance[cell] == Unreached || _distance[cell] <= 1)
                return false;

            var targetPosition = _target.Position;
            var dx = targetPosition.x - position.x;
            var dz = targetPosition.z - position.z;
            if (dx * dx + dz * dz <= _directRangeSqr)
                return false;

            var cx = cell % _width;
            var cz = cell / _width;
            var best = -1;
            var bestDistance = _distance[cell];
            for (var i = 0; i < OffsetX.Length; i++)
            {
                var neighbour = CellAt(cx + OffsetX[i], cz + OffsetZ[i]);
                if (neighbour < 0 || _distance[neighbour] >= bestDistance || !Connected(cell, neighbour))
                    continue;
                // En diagonal solo si las dos celdas ortogonales también se pueden pisar: no se cortan esquinas.
                if (i >= 4 && (!Connected(cell, CellAt(cx + OffsetX[i], cz)) || !Connected(cell, CellAt(cx, cz + OffsetZ[i]))))
                    continue;
                best = neighbour;
                bestDistance = _distance[neighbour];
            }

            if (best < 0)
                return false;

            direction = new Vector3(CenterX(best % _width) - position.x, 0f, CenterZ(best / _width) - position.z);
            var lengthSqr = direction.sqrMagnitude;
            if (lengthSqr < 0.0001f)
                return false;
            direction /= Mathf.Sqrt(lengthSqr);
            return true;
        }

        public bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            EnsureBaked();
            var previous = CellOf(from);
            if (previous < 0 || !_walkable[previous])
                return true; // Fuera del mapa medido (o atascado): no hay nada que esquivar.

            var dx = to.x - from.x;
            var dz = to.z - from.z;
            var length = Mathf.Sqrt(dx * dx + dz * dz);
            // Pasos de media celda: no se saltea ninguna celda bloqueada de la recta.
            var steps = Mathf.CeilToInt(length * _inverseCellSize * 2f);
            for (var i = 1; i <= steps; i++)
            {
                var t = (float)i / steps;
                var cell = CellAt(Column(from.x + dx * t), Row(from.z + dz * t));
                if (cell == previous)
                    continue;
                if (cell < 0 || !Connected(previous, cell))
                    return false;
                previous = cell;
            }
            return true;
        }

        public Vector3 ConstrainMove(Vector3 from, Vector3 to)
        {
            EnsureBaked();
            var start = CellOf(from);
            var end = CellOf(to);
            // Misma celda, fuera de la grilla o arrancando en una celda bloqueada (para poder salir): movimiento libre.
            if (start < 0 || end < 0 || start == end || !_walkable[start] || CanStep(start, end))
                return to;

            // Deslizar contra la pared, la baranda o el borde: se prueba cada eje por separado.
            var alongX = CellOf(new Vector3(to.x, 0f, from.z));
            if (alongX == start || (alongX >= 0 && Connected(start, alongX)))
                return new Vector3(to.x, to.y, from.z);

            var alongZ = CellOf(new Vector3(from.x, 0f, to.z));
            if (alongZ == start || (alongZ >= 0 && Connected(start, alongZ)))
                return new Vector3(from.x, to.y, to.z);

            return new Vector3(from.x, to.y, from.z);
        }

        public float HeightAt(Vector3 position, float fallback)
        {
            EnsureBaked();
            var cell = CellOf(position);
            if (cell < 0 || !_walkable[cell])
                return fallback;

            // Interpolación bilineal entre los 4 centros de celda que rodean el punto, usando solo los vecinos
            // caminables y conectados: en la escalera la altura sube suave y en el borde de la plataforma no se mezcla.
            var gx = (position.x - _originX) * _inverseCellSize - 0.5f;
            var gz = (position.z - _originZ) * _inverseCellSize - 0.5f;
            var x0 = Mathf.FloorToInt(gx);
            var z0 = Mathf.FloorToInt(gz);
            var fx = gx - x0;
            var fz = gz - z0;

            var sum = 0f;
            var weights = 0f;
            Accumulate(cell, CellAt(x0, z0), (1f - fx) * (1f - fz), ref sum, ref weights);
            Accumulate(cell, CellAt(x0 + 1, z0), fx * (1f - fz), ref sum, ref weights);
            Accumulate(cell, CellAt(x0, z0 + 1), (1f - fx) * fz, ref sum, ref weights);
            Accumulate(cell, CellAt(x0 + 1, z0 + 1), fx * fz, ref sum, ref weights);
            return weights > 0.0001f ? sum / weights : _height[cell];
        }

        public Vector3 NearestWalkable(Vector3 position)
        {
            EnsureBaked();
            var cx = Column(position.x);
            var cz = Row(position.z);
            for (var radius = 0; radius <= SearchRadius; radius++)
            {
                var best = -1;
                var bestDistanceSqr = float.MaxValue;
                // Se recorre solo el borde del anillo actual.
                for (var x = cx - radius; x <= cx + radius; x++)
                for (var z = cz - radius; z <= cz + radius; z++)
                {
                    if (x != cx - radius && x != cx + radius && z != cz - radius && z != cz + radius)
                        continue;
                    var cell = CellAt(x, z);
                    if (cell < 0 || !IsReachable(cell))
                        continue;
                    var ox = CenterX(x) - position.x;
                    var oz = CenterZ(z) - position.z;
                    var distanceSqr = ox * ox + oz * oz;
                    if (distanceSqr < bestDistanceSqr)
                    {
                        bestDistanceSqr = distanceSqr;
                        best = cell;
                    }
                }

                if (best < 0)
                    continue;
                // En la celda de partida se respeta el punto pedido; si hubo que moverse, se usa el centro de la celda.
                return radius == 0
                    ? new Vector3(position.x, HeightAt(position, _height[best]), position.z)
                    : new Vector3(CenterX(best % _width), _height[best], CenterZ(best / _width));
            }
            return position;
        }

        // ---------------------------------------------------------------- medición y flow field

        private void EnsureBaked()
        {
            if (_baked)
                return;
            _baked = true;
            Bake();
            Repath(true);
        }

        /// <summary>
        /// Mide el mapa una vez: 5 raycasts por celda. Una celda es caminable si todas las muestras tocan algo y la
        /// diferencia entre la más alta y la más baja no supera maxStep (así las barandas, columnas, paredes y bordes
        /// quedan bloqueados). Se hace en el primer uso, no en el constructor, para que la física de la escena ya esté lista.
        /// Ignora la capa del jugador (Ignore Raycast) y los triggers.
        /// </summary>
        private void Bake()
        {
            Physics.SyncTransforms();
            var offset = SampleOffset * _cellSize;
            var walkable = 0;
            for (var z = 0; z < _depth; z++)
            for (var x = 0; x < _width; x++)
            {
                var cell = z * _width + x;
                var centerX = CenterX(x);
                var centerZ = CenterZ(z);
                var ok = Sample(centerX, centerZ, out var center);
                var min = center;
                var max = center;
                ok &= SampleRange(centerX - offset, centerZ - offset, ref min, ref max);
                ok &= SampleRange(centerX + offset, centerZ - offset, ref min, ref max);
                ok &= SampleRange(centerX - offset, centerZ + offset, ref min, ref max);
                ok &= SampleRange(centerX + offset, centerZ + offset, ref min, ref max);

                _height[cell] = center;
                _walkable[cell] = ok && max - min <= _maxStep;
                if (_walkable[cell])
                    walkable++;
            }
            WalkableCount = walkable;
        }

        private bool SampleRange(float x, float z, ref float min, ref float max)
        {
            if (!Sample(x, z, out var height))
                return false;
            if (height < min) min = height;
            if (height > max) max = height;
            return true;
        }

        private bool Sample(float x, float z, out float height)
        {
            var origin = new Vector3(x, _probeHeight, z);
            if (Physics.Raycast(origin, Vector3.down, out var hit, _probeHeight * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                height = hit.point.y;
                return true;
            }
            height = 0f;
            return false;
        }

        /// <summary>
        /// BFS de 4 vecinos desde la celda del jugador. Con 1 m de celda y 76 x 76 m son ~5.800 celdas: menos de un
        /// milisegundo, y como mucho 4 veces por segundo. Las direcciones usan 8 vecinos al leerse.
        /// </summary>
        private void Repath(bool force)
        {
            var targetCell = NearestWalkableCell(_target.Position);
            if (!force && targetCell == _targetCell)
                return;
            _targetCell = targetCell;

            for (var i = 0; i < _distance.Length; i++)
                _distance[i] = Unreached;

            _hasField = targetCell >= 0;
            if (!_hasField)
                return;

            var head = 0;
            var tail = 0;
            _distance[targetCell] = 0;
            _queue[tail++] = targetCell;
            while (head < tail)
            {
                var cell = _queue[head++];
                var next = _distance[cell] + 1;
                var cx = cell % _width;
                var cz = cell / _width;
                for (var i = 0; i < 4; i++)
                {
                    var neighbour = CellAt(cx + OffsetX[i], cz + OffsetZ[i]);
                    if (neighbour < 0 || _distance[neighbour] != Unreached || !Connected(cell, neighbour))
                        continue;
                    _distance[neighbour] = next;
                    _queue[tail++] = neighbour;
                }
            }
        }

        /// <summary>Celda caminable más cercana sin exigir que esté alcanzada por el flow field (sirve para sembrarlo).</summary>
        private int NearestWalkableCell(Vector3 position)
        {
            var cx = Column(position.x);
            var cz = Row(position.z);
            for (var radius = 0; radius <= SearchRadius; radius++)
            for (var x = cx - radius; x <= cx + radius; x++)
            for (var z = cz - radius; z <= cz + radius; z++)
            {
                if (x != cx - radius && x != cx + radius && z != cz - radius && z != cz + radius)
                    continue;
                var cell = CellAt(x, z);
                if (cell >= 0 && _walkable[cell])
                    return cell;
            }
            return -1;
        }

        // ---------------------------------------------------------------- helpers de grilla

        private bool IsReachable(int cell) => _walkable[cell] && (!_hasField || _distance[cell] != Unreached);

        private bool Connected(int from, int to)
            => to >= 0 && _walkable[to] && Mathf.Abs(_height[to] - _height[from]) <= _maxStep;

        /// <summary>Paso válido entre dos celdas cualquiera (vecinas o en diagonal): en diagonal pide un camino por una ortogonal.</summary>
        private bool CanStep(int from, int to)
        {
            if (!Connected(from, to))
                return false;
            var fx = from % _width;
            var fz = from / _width;
            var tx = to % _width;
            var tz = to / _width;
            if (fx == tx || fz == tz)
                return true;
            var viaX = CellAt(tx, fz);
            var viaZ = CellAt(fx, tz);
            return (Connected(from, viaX) && Connected(viaX, to)) || (Connected(from, viaZ) && Connected(viaZ, to));
        }

        private void Accumulate(int cell, int other, float weight, ref float sum, ref float weights)
        {
            if (other < 0 || weight <= 0f || !Connected(cell, other))
                return;
            sum += _height[other] * weight;
            weights += weight;
        }

        private int CellOf(Vector3 position) => CellAt(Column(position.x), Row(position.z));

        private int Column(float x) => Mathf.FloorToInt((x - _originX) * _inverseCellSize);

        private int Row(float z) => Mathf.FloorToInt((z - _originZ) * _inverseCellSize);

        private int CellAt(int x, int z) => x < 0 || z < 0 || x >= _width || z >= _depth ? -1 : z * _width + x;

        private float CenterX(int x) => _originX + (x + 0.5f) * _cellSize;

        private float CenterZ(int z) => _originZ + (z + 0.5f) * _cellSize;
    }
}
