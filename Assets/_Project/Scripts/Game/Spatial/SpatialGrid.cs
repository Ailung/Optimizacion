using System.Collections.Generic;
using UnityEngine;

namespace Opti.Game.Spatial
{
    /// <summary>
    /// Grilla espacial uniforme en el plano XZ. Se reconstruye cada frame en O(n) y permite
    /// consultas por radio en O(vecinos) en lugar de comparar todos contra todos.
    /// Las celdas se reutilizan entre frames para no generar basura.
    /// </summary>
    public sealed class SpatialGrid<T> where T : class
    {
        private readonly float _cellSize;
        private readonly float _inverseCellSize;
        private readonly Dictionary<long, List<T>> _cells = new Dictionary<long, List<T>>(256);
        private readonly List<List<T>> _usedCells = new List<List<T>>(256);
        private readonly Stack<List<T>> _freeCells = new Stack<List<T>>(256);

        public SpatialGrid(float cellSize)
        {
            _cellSize = cellSize;
            _inverseCellSize = 1f / cellSize;
        }

        public float CellSize => _cellSize;

        public void Clear()
        {
            for (var i = 0; i < _usedCells.Count; i++)
            {
                _usedCells[i].Clear();
                _freeCells.Push(_usedCells[i]);
            }
            _usedCells.Clear();
            _cells.Clear();
        }

        public void Insert(T item, Vector3 position)
        {
            var key = Key(Cell(position.x), Cell(position.z));
            if (!_cells.TryGetValue(key, out var cell))
            {
                cell = _freeCells.Count > 0 ? _freeCells.Pop() : new List<T>(8);
                _cells.Add(key, cell);
                _usedCells.Add(cell);
            }
            cell.Add(item);
        }

        /// <summary>Agrega a <paramref name="results"/> los items de las celdas que tocan el radio. El llamador filtra por distancia exacta.</summary>
        public void QueryCells(Vector3 center, float radius, List<T> results)
        {
            var minX = Cell(center.x - radius);
            var maxX = Cell(center.x + radius);
            var minZ = Cell(center.z - radius);
            var maxZ = Cell(center.z + radius);

            for (var x = minX; x <= maxX; x++)
            for (var z = minZ; z <= maxZ; z++)
            {
                if (_cells.TryGetValue(Key(x, z), out var cell))
                    results.AddRange(cell);
            }
        }

        private int Cell(float value) => Mathf.FloorToInt(value * _inverseCellSize);

        private static long Key(int x, int z) => ((long)x << 32) | (uint)z;
    }
}
