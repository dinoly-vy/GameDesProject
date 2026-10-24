using System.Collections.Generic;
using UnityEngine;

// Shared static grid + A* solver so any enemy can pathfind around Ground-layer geometry.
// Built lazily from every Ground-layer collider in the scene the first time a path is requested.
public static class PathGrid
{
    private const float CellSize = 0.5f;
    private const float BoundsMargin = 3f; // extra room above/around geometry so flyers can path over walls

    private static bool built;
    private static Vector2 origin;
    private static int width, height;
    private static bool[,] blocked;
    private static int groundMask;

    // Rebuild for each loaded scene (and each Play session, even with domain reload disabled)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        built = false;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        built = false;
    }

    private static void EnsureBuilt()
    {
        if (built) return;
        built = true;

        groundMask = LayerMask.GetMask("Ground");
        var colliders = Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None);

        bool any = false;
        Bounds bounds = default;
        foreach (var col in colliders)
        {
            if (((1 << col.gameObject.layer) & groundMask) == 0) continue;
            if (!any) { bounds = col.bounds; any = true; }
            else bounds.Encapsulate(col.bounds);
        }

        if (!any) { width = 0; height = 0; return; }

        origin = new Vector2(bounds.min.x - BoundsMargin, bounds.min.y - BoundsMargin);
        Vector2 topRight = new Vector2(bounds.max.x + BoundsMargin, bounds.max.y + BoundsMargin);
        width = Mathf.CeilToInt((topRight.x - origin.x) / CellSize);
        height = Mathf.CeilToInt((topRight.y - origin.y) / CellSize);
        blocked = new bool[width, height];

        float checkRadius = CellSize * 0.5f;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                blocked[x, y] = Physics2D.OverlapCircle(CellToWorld(x, y), checkRadius, groundMask);
    }

    private static Vector2 CellToWorld(int x, int y) =>
        origin + new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);

    private static void WorldToCell(Vector2 world, out int cx, out int cy)
    {
        cx = Mathf.Clamp(Mathf.FloorToInt((world.x - origin.x) / CellSize), 0, width - 1);
        cy = Mathf.Clamp(Mathf.FloorToInt((world.y - origin.y) / CellSize), 0, height - 1);
    }

    // Expanding-ring search for the nearest open cell (start/goal can land inside solid geometry)
    private static bool FindNearestOpen(int x, int y, out int ox, out int oy)
    {
        if (!blocked[x, y]) { ox = x; oy = y; return true; }

        for (int r = 1; r < Mathf.Max(width, height); r++)
        {
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                    int nx = x + dx, ny = y + dy;
                    if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                    if (!blocked[nx, ny]) { ox = nx; oy = ny; return true; }
                }
            }
        }
        ox = x; oy = y;
        return false;
    }

    private static readonly Vector2Int[] Neighbors =
    {
        new(1,0), new(-1,0), new(0,1), new(0,-1),
        new(1,1), new(1,-1), new(-1,1), new(-1,-1),
    };

    // Returns waypoints (world space, goal last) or null if the goal is unreachable from the start.
    public static List<Vector2> FindPath(Vector2 fromWorld, Vector2 toWorld)
    {
        EnsureBuilt();
        if (width == 0) return null;

        WorldToCell(fromWorld, out int sx, out int sy);
        WorldToCell(toWorld, out int gx, out int gy);
        if (!FindNearestOpen(sx, sy, out sx, out sy)) return null;
        if (!FindNearestOpen(gx, gy, out gx, out gy)) return null;

        int Idx(int x, int y) => y * width + x;
        int start = Idx(sx, sy), goal = Idx(gx, gy);

        var open = new List<int> { start };
        var cameFrom = new Dictionary<int, int>();
        var gScore = new Dictionary<int, float> { [start] = 0f };
        var inOpen = new HashSet<int> { start };
        var closed = new HashSet<int>();

        float Heuristic(int a, int b)
        {
            int ax = a % width, ay = a / width, bx = b % width, by = b / width;
            int dx = Mathf.Abs(ax - bx), dy = Mathf.Abs(ay - by);
            return (dx + dy) + (Mathf.Sqrt(2) - 2) * Mathf.Min(dx, dy);
        }

        while (open.Count > 0)
        {
            int best = 0;
            float bestF = gScore[open[0]] + Heuristic(open[0], goal);
            for (int i = 1; i < open.Count; i++)
            {
                float f = gScore[open[i]] + Heuristic(open[i], goal);
                if (f < bestF) { bestF = f; best = i; }
            }

            int current = open[best];
            if (current == goal) return ReconstructPath(cameFrom, current, width);

            open.RemoveAt(best);
            inOpen.Remove(current);
            closed.Add(current);

            int cx = current % width, cy = current / width;
            foreach (var n in Neighbors)
            {
                int nx = cx + n.x, ny = cy + n.y;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                if (blocked[nx, ny]) continue;

                // Don't let diagonal moves cut through a blocked corner
                if (n.x != 0 && n.y != 0 && (blocked[cx + n.x, cy] || blocked[cx, cy + n.y])) continue;

                int neighbor = Idx(nx, ny);
                if (closed.Contains(neighbor)) continue;

                float stepCost = (n.x != 0 && n.y != 0) ? 1.41421356f : 1f;
                float tentativeG = gScore[current] + stepCost;

                if (!gScore.TryGetValue(neighbor, out float existingG) || tentativeG < existingG)
                {
                    cameFrom[neighbor] = current;
                    gScore[neighbor] = tentativeG;
                    if (!inOpen.Contains(neighbor))
                    {
                        open.Add(neighbor);
                        inOpen.Add(neighbor);
                    }
                }
            }
        }

        return null; // goal unreachable
    }

    private static List<Vector2> ReconstructPath(Dictionary<int, int> cameFrom, int current, int width)
    {
        var cells = new List<int> { current };
        while (cameFrom.TryGetValue(current, out int prev))
        {
            current = prev;
            cells.Add(current);
        }
        cells.Reverse();

        var waypoints = new List<Vector2>(cells.Count);
        foreach (int c in cells) waypoints.Add(CellToWorld(c % width, c / width));
        return SimplifyByLineOfSight(waypoints);
    }

    // Drop waypoints that a straight line-of-sight already covers, for smoother flight
    private static List<Vector2> SimplifyByLineOfSight(List<Vector2> waypoints)
    {
        if (waypoints.Count <= 2) return waypoints;

        var simplified = new List<Vector2> { waypoints[0] };
        int anchor = 0;
        for (int i = 2; i < waypoints.Count; i++)
        {
            if (Physics2D.Linecast(waypoints[anchor], waypoints[i], groundMask))
            {
                simplified.Add(waypoints[i - 1]);
                anchor = i - 1;
            }
        }
        simplified.Add(waypoints[^1]);
        return simplified;
    }
}
