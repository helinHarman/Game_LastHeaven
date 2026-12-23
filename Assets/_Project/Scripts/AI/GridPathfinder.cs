using System.Collections.Generic;
using UnityEngine;

namespace LastHaven.AI
{
    /// <summary>
    /// A* (A-Star) yol bulma. PathfindingGrid üzerinde iki nokta arasındaki en kısa yürünebilir yolu bulur.
    /// - 8 yönlü hareket; duvar köşelerinden çapraz kesme yapmaz (zombi köşeye takılmasın diye).
    /// - Hedef duvarın içindeyse en yakın yürünebilir kareye gider.
    /// - Sonuç düz çizgi üzerindeki gereksiz noktalardan temizlenir.
    /// Bir sahne nesnesine eklenmez; ZombieController kodda çağırır.
    /// </summary>
    public static class GridPathfinder
    {
        private const int MaxIterations = 6000;
        private const float StraightCost = 1f;
        private const float DiagonalCost = 1.41421356f;

        private static readonly Vector3Int[] Neighbours =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0),
            new Vector3Int(1, 1, 0), new Vector3Int(1, -1, 0), new Vector3Int(-1, 1, 0), new Vector3Int(-1, -1, 0)
        };

        // Tekrar kullanılan koleksiyonlar (her aramada çöp üretmemek için).
        private static readonly Dictionary<Vector3Int, Vector3Int> CameFrom = new Dictionary<Vector3Int, Vector3Int>();
        private static readonly Dictionary<Vector3Int, float> CostSoFar = new Dictionary<Vector3Int, float>();
        private static readonly HashSet<Vector3Int> Closed = new HashSet<Vector3Int>();
        private static readonly MinHeap Open = new MinHeap();
        private static readonly List<Vector3Int> CellPath = new List<Vector3Int>();

        /// <summary>Yol bulunursa true döner ve dünya koordinatlarındaki noktaları 'result' içine yazar.</summary>
        public static bool FindPath(PathfindingGrid grid, Vector2 startWorld, Vector2 endWorld, List<Vector2> result)
        {
            result.Clear();
            if (grid == null || !grid.IsReady) return false;

            if (!grid.TryGetNearestWalkable(grid.WorldToCell(startWorld), 2, out Vector3Int start)) return false;
            Vector3Int requestedEnd = grid.WorldToCell(endWorld);
            if (!grid.TryGetNearestWalkable(requestedEnd, 3, out Vector3Int end)) return false;

            if (start == end)
            {
                result.Add(end == requestedEnd ? endWorld : grid.CellToWorld(end));
                return true;
            }

            CameFrom.Clear();
            CostSoFar.Clear();
            Closed.Clear();
            Open.Clear();

            CostSoFar[start] = 0f;
            Open.Push(start, Heuristic(start, end));
            bool found = false;
            int iterations = 0;

            while (Open.Count > 0 && iterations++ < MaxIterations)
            {
                Vector3Int current = Open.Pop();
                if (current == end)
                {
                    found = true;
                    break;
                }
                if (!Closed.Add(current)) continue;

                float currentCost = CostSoFar[current];
                foreach (Vector3Int offset in Neighbours)
                {
                    Vector3Int next = current + offset;
                    if (Closed.Contains(next) || !grid.IsWalkable(next)) continue;

                    bool diagonal = offset.x != 0 && offset.y != 0;
                    if (diagonal)
                    {
                        // Köşe kesmeyi engelle: iki yan kare de açık olmalı.
                        if (!grid.IsWalkable(new Vector3Int(current.x + offset.x, current.y, 0)) ||
                            !grid.IsWalkable(new Vector3Int(current.x, current.y + offset.y, 0)))
                        {
                            continue;
                        }
                    }

                    float newCost = currentCost + (diagonal ? DiagonalCost : StraightCost);
                    if (CostSoFar.TryGetValue(next, out float oldCost) && newCost >= oldCost) continue;

                    CostSoFar[next] = newCost;
                    CameFrom[next] = current;
                    Open.Push(next, newCost + Heuristic(next, end));
                }
            }

            if (!found) return false;

            // Yolu geriye doğru topla.
            CellPath.Clear();
            Vector3Int step = end;
            CellPath.Add(step);
            while (step != start)
            {
                step = CameFrom[step];
                CellPath.Add(step);
            }
            CellPath.Reverse();

            // Başlangıç karesini atla; düz giden ara noktaları sil.
            for (int i = 1; i < CellPath.Count; i++)
            {
                bool isLast = i == CellPath.Count - 1;
                if (!isLast)
                {
                    Vector3Int dirIn = CellPath[i] - CellPath[i - 1];
                    Vector3Int dirOut = CellPath[i + 1] - CellPath[i];
                    if (dirIn == dirOut) continue;
                }
                result.Add(grid.CellToWorld(CellPath[i]));
            }

            if (end == requestedEnd && result.Count > 0)
            {
                result[result.Count - 1] = endWorld; // Tam hedef noktaya git.
            }

            return result.Count > 0;
        }

        private static float Heuristic(Vector3Int a, Vector3Int b)
        {
            int dx = Mathf.Abs(a.x - b.x);
            int dy = Mathf.Abs(a.y - b.y);
            int min = Mathf.Min(dx, dy);
            int max = Mathf.Max(dx, dy);
            return DiagonalCost * min + StraightCost * (max - min);
        }

        /// <summary>A* için basit öncelik kuyruğu (en düşük maliyet önce).</summary>
        private class MinHeap
        {
            private readonly List<(float priority, Vector3Int cell)> items = new List<(float, Vector3Int)>();

            public int Count => items.Count;

            public void Clear() => items.Clear();

            public void Push(Vector3Int cell, float priority)
            {
                items.Add((priority, cell));
                int i = items.Count - 1;
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (items[parent].priority <= items[i].priority) break;
                    (items[parent], items[i]) = (items[i], items[parent]);
                    i = parent;
                }
            }

            public Vector3Int Pop()
            {
                Vector3Int top = items[0].cell;
                int last = items.Count - 1;
                items[0] = items[last];
                items.RemoveAt(last);

                int i = 0;
                while (true)
                {
                    int left = i * 2 + 1;
                    int right = left + 1;
                    int smallest = i;
                    if (left < items.Count && items[left].priority < items[smallest].priority) smallest = left;
                    if (right < items.Count && items[right].priority < items[smallest].priority) smallest = right;
                    if (smallest == i) break;
                    (items[smallest], items[i]) = (items[i], items[smallest]);
                    i = smallest;
                }

                return top;
            }
        }
    }
}
