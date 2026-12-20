using System;
using System.Collections.Generic;

namespace Arena.Gameplay
{
    public sealed class ArenaGridPathfinder
    {
        private const float DefaultCellSize = 1.25f;
        private const float DiagonalCost = 1.41421356f;

        private readonly ArenaMap _map;
        private readonly float _cellSize;
        private readonly float _clearanceRadius;
        private readonly int _cols;
        private readonly int _rows;
        private readonly bool[] _blocked;
        private readonly float[] _gScore;
        private readonly int[] _cameFrom;
        private readonly int[] _visitStamp;
        private readonly int[] _closedStamp;
        private readonly int[] _heapNodes;
        private readonly float[] _heapF;
        private readonly List<(float x, float z)> _rawPoints = new List<(float x, float z)>(64);
        private int _currentStamp;

        private static readonly int[] DirX = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private static readonly int[] DirZ = { 0, 0, 1, -1, 1, -1, 1, -1 };
        private static readonly float[] DirCost = { 1f, 1f, 1f, 1f, DiagonalCost, DiagonalCost, DiagonalCost, DiagonalCost };

        public ArenaGridPathfinder(ArenaMap map, float clearanceRadius, float cellSize = DefaultCellSize)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _clearanceRadius = Math.Max(0.1f, clearanceRadius);
            _cellSize = Math.Max(0.5f, cellSize);
            _cols = Math.Max(4, (int)MathF.Ceiling(_map.Width / _cellSize));
            _rows = Math.Max(4, (int)MathF.Ceiling(_map.Height / _cellSize));

            int total = _cols * _rows;
            _blocked = new bool[total];
            _gScore = new float[total];
            _cameFrom = new int[total];
            _visitStamp = new int[total];
            _closedStamp = new int[total];
            _heapNodes = new int[total + 1];
            _heapF = new float[total + 1];

            for (int r = 0; r < _rows; r++)
            {
                for (int c = 0; c < _cols; c++)
                {
                    (float wx, float wz) = CellToWorld(c, r);
                    bool outOfBounds = MathF.Abs(wx) > (_map.HalfWidth - _clearanceRadius) ||
                                       MathF.Abs(wz) > (_map.HalfHeight - _clearanceRadius);
                    _blocked[(r * _cols) + c] = outOfBounds || _map.OverlapsAnyWall(wx, wz, _clearanceRadius);
                }
            }
        }

        public bool HasDirectClearPath(float x0, float z0, float x1, float z1)
        {
            if (_map.SegmentHitsWall(x0, z0, x1, z1, out _, out _))
            {
                return false;
            }

            float dx = x1 - x0;
            float dz = z1 - z0;
            float lenSq = (dx * dx) + (dz * dz);
            if (lenSq < 0.0001f)
            {
                return true;
            }

            float invLen = 1f / MathF.Sqrt(lenSq);
            float perpX = (-dz * invLen) * _clearanceRadius;
            float perpZ = (dx * invLen) * _clearanceRadius;

            if (_map.SegmentHitsWall(x0 + perpX, z0 + perpZ, x1 + perpX, z1 + perpZ, out _, out _))
            {
                return false;
            }

            if (_map.SegmentHitsWall(x0 - perpX, z0 - perpZ, x1 - perpX, z1 - perpZ, out _, out _))
            {
                return false;
            }

            return true;
        }

        public bool TryFindPath(float startX, float startZ, float goalX, float goalZ, List<(float x, float z)> outWaypoints)
        {
            outWaypoints.Clear();

            if (HasDirectClearPath(startX, startZ, goalX, goalZ))
            {
                outWaypoints.Add((goalX, goalZ));
                return true;
            }

            if (!TryFindNearestPassableCell(startX, startZ, out int startIdx) ||
                !TryFindNearestPassableCell(goalX, goalZ, out int goalIdx))
            {
                return false;
            }

            if (startIdx == goalIdx)
            {
                outWaypoints.Add((goalX, goalZ));
                return true;
            }

            _currentStamp++;
            if (_currentStamp == int.MaxValue)
            {
                Array.Clear(_visitStamp, 0, _visitStamp.Length);
                Array.Clear(_closedStamp, 0, _closedStamp.Length);
                _currentStamp = 1;
            }

            int goalCol = goalIdx % _cols;
            int goalRow = goalIdx / _cols;

            int heapSize = 0;
            _visitStamp[startIdx] = _currentStamp;
            _gScore[startIdx] = 0f;
            _cameFrom[startIdx] = -1;
            HeapPush(ref heapSize, startIdx, Heuristic(startIdx % _cols, startIdx / _cols, goalCol, goalRow));

            bool found = false;
            while (heapSize > 0)
            {
                int current = HeapPop(ref heapSize);
                if (_closedStamp[current] == _currentStamp)
                {
                    continue;
                }

                if (current == goalIdx)
                {
                    found = true;
                    break;
                }

                _closedStamp[current] = _currentStamp;
                int c = current % _cols;
                int r = current / _cols;
                float currentG = _gScore[current];

                for (int d = 0; d < 8; d++)
                {
                    int nc = c + DirX[d];
                    int nr = r + DirZ[d];
                    if (nc < 0 || nc >= _cols || nr < 0 || nr >= _rows)
                    {
                        continue;
                    }

                    int nextIdx = (nr * _cols) + nc;
                    if (_blocked[nextIdx] || _closedStamp[nextIdx] == _currentStamp)
                    {
                        continue;
                    }

                    // Prevent diagonal corner-cutting across wall corners.
                    if (d >= 4)
                    {
                        if (_blocked[(r * _cols) + nc] || _blocked[(nr * _cols) + c])
                        {
                            continue;
                        }
                    }

                    float tentativeG = currentG + DirCost[d];
                    if (_visitStamp[nextIdx] != _currentStamp || tentativeG < _gScore[nextIdx])
                    {
                        _visitStamp[nextIdx] = _currentStamp;
                        _gScore[nextIdx] = tentativeG;
                        _cameFrom[nextIdx] = current;
                        float f = tentativeG + Heuristic(nc, nr, goalCol, goalRow);
                        HeapPush(ref heapSize, nextIdx, f);
                    }
                }
            }

            if (!found)
            {
                return false;
            }

            _rawPoints.Clear();
            int trace = goalIdx;
            while (trace != -1 && trace != startIdx)
            {
                _rawPoints.Add(CellToWorld(trace % _cols, trace / _cols));
                trace = _cameFrom[trace];
            }

            _rawPoints.Reverse();
            _rawPoints.Add((goalX, goalZ));

            // Greedy line-of-sight string-pulling to remove unnecessary grid stair-stepping.
            float anchorX = startX;
            float anchorZ = startZ;
            int idx = 0;
            while (idx < _rawPoints.Count)
            {
                int furthest = idx;
                for (int probe = _rawPoints.Count - 1; probe > idx; probe--)
                {
                    if (HasDirectClearPath(anchorX, anchorZ, _rawPoints[probe].x, _rawPoints[probe].z))
                    {
                        furthest = probe;
                        break;
                    }
                }

                (float wx, float wz) chosen = _rawPoints[furthest];
                outWaypoints.Add(chosen);
                anchorX = chosen.wx;
                anchorZ = chosen.wz;
                idx = furthest + 1;
            }

            return outWaypoints.Count > 0;
        }

        private bool TryFindNearestPassableCell(float wx, float wz, out int cellIdx)
        {
            int baseCol = Math.Clamp((int)MathF.Floor((wx + _map.HalfWidth) / _cellSize), 0, _cols - 1);
            int baseRow = Math.Clamp((int)MathF.Floor((wz + _map.HalfHeight) / _cellSize), 0, _rows - 1);

            int direct = (baseRow * _cols) + baseCol;
            if (!_blocked[direct])
            {
                cellIdx = direct;
                return true;
            }

            int bestIdx = -1;
            float bestDistSq = float.MaxValue;
            for (int radius = 1; radius <= 4; radius++)
            {
                for (int dr = -radius; dr <= radius; dr++)
                {
                    int nr = baseRow + dr;
                    if (nr < 0 || nr >= _rows) continue;
                    for (int dc = -radius; dc <= radius; dc++)
                    {
                        if (Math.Abs(dr) != radius && Math.Abs(dc) != radius) continue;
                        int nc = baseCol + dc;
                        if (nc < 0 || nc >= _cols) continue;
                        int idx = (nr * _cols) + nc;
                        if (_blocked[idx]) continue;

                        (float cx, float cz) = CellToWorld(nc, nr);
                        float dx = cx - wx;
                        float dz = cz - wz;
                        float dSq = (dx * dx) + (dz * dz);
                        if (dSq < bestDistSq)
                        {
                            bestDistSq = dSq;
                            bestIdx = idx;
                        }
                    }
                }

                if (bestIdx >= 0)
                {
                    cellIdx = bestIdx;
                    return true;
                }
            }

            cellIdx = -1;
            return false;
        }

        private (float x, float z) CellToWorld(int col, int row)
        {
            float wx = -_map.HalfWidth + ((col + 0.5f) * _cellSize);
            float wz = -_map.HalfHeight + ((row + 0.5f) * _cellSize);
            return (wx, wz);
        }

        private static float Heuristic(int c0, int r0, int c1, int r1)
        {
            int dx = Math.Abs(c1 - c0);
            int dz = Math.Abs(r1 - r0);
            int min = Math.Min(dx, dz);
            int max = Math.Max(dx, dz);
            return (min * DiagonalCost) + (max - min);
        }

        private void HeapPush(ref int size, int node, float f)
        {
            if (size + 1 >= _heapNodes.Length)
            {
                return;
            }

            int i = ++size;
            while (i > 1)
            {
                int parent = i >> 1;
                if (_heapF[parent] <= f)
                {
                    break;
                }

                _heapNodes[i] = _heapNodes[parent];
                _heapF[i] = _heapF[parent];
                i = parent;
            }

            _heapNodes[i] = node;
            _heapF[i] = f;
        }

        private int HeapPop(ref int size)
        {
            int root = _heapNodes[1];
            int lastNode = _heapNodes[size];
            float lastF = _heapF[size];
            size--;

            int i = 1;
            while ((i << 1) <= size)
            {
                int child = i << 1;
                if (child + 1 <= size && _heapF[child + 1] < _heapF[child])
                {
                    child++;
                }

                if (lastF <= _heapF[child])
                {
                    break;
                }

                _heapNodes[i] = _heapNodes[child];
                _heapF[i] = _heapF[child];
                i = child;
            }

            if (size > 0)
            {
                _heapNodes[i] = lastNode;
                _heapF[i] = lastF;
            }

            return root;
        }
    }
}
