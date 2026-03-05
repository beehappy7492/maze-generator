/*
 * Maze Generator — C# console app
 * Algorithms: Recursive Backtracker (DFS), Prim's, Kruskal's, Aldous-Broder
 * Features: animated generation, multiple render styles, solve with A*
 *
 * Usage:  dotnet run
 *         dotnet run -- --width 40 --height 20 --algo prim --style block --solve
 */

using System.Text;

// ── CLI args ──────────────────────────────────────────────────────────────────
int W = 39, H = 21;
string algoName = "dfs";
string style = "block";
bool solve = false;
bool animate = true;
int animDelay = 18; // ms per frame

for (int i = 0; i < args.Length; i++)
    switch (args[i])
    {
        case "--width":  W = int.Parse(args[++i]); break;
        case "--height": H = int.Parse(args[++i]); break;
        case "--algo":   algoName = args[++i].ToLower(); break;
        case "--style":  style = args[++i].ToLower(); break;
        case "--solve":  solve = true; break;
        case "--fast":   animate = false; break;
    }

// ensure odd dimensions (cells sit on odd indices)
if (W % 2 == 0) W++;
if (H % 2 == 0) H++;

// ── Grid ──────────────────────────────────────────────────────────────────────
// 0 = wall, 1 = passage
var grid = new byte[H, W];

// cell coords in passage-space
int CW = W / 2, CH = H / 2;  // number of cells

(int r, int c) CellToGrid(int cr, int cc) => (cr * 2 + 1, cc * 2 + 1);
(int r, int c) WallBetween((int r, int c) a, (int r, int c) b) =>
    (a.r + b.r, a.c + b.c); // wall in grid coords (divide passage coords by 1)

static (int r, int c)[] Neighbours(int cr, int cc, int CH, int CW) =>
[
    (cr - 1, cc), (cr + 1, cc), (cr, cc - 1), (cr, cc + 1)
];

void Carve(int cr, int cc)
{
    var (gr, gc) = CellToGrid(cr, cc);
    grid[gr, gc] = 1;
}
void CarveWall((int r, int c) a, (int r, int c) b)
{
    var (gr, gc) = WallBetween(CellToGrid(a.r, a.c), CellToGrid(b.r, b.c));
    grid[gr / 2, gc / 2] = 1; // wall grid coords = avg of two cell grid coords
}

// ── Rendering ────────────────────────────────────────────────────────────────
void Render(HashSet<(int, int)>? path = null, (int, int)? current = null)
{
    var sb = new StringBuilder();
    for (int r = 0; r < H; r++)
    {
        for (int c = 0; c < W; c++)
        {
            bool isPath = path != null && path.Contains((r, c));
            bool isCurrent = current.HasValue && current.Value == (r, c);
            char ch;
            if (style == "block")
                ch = grid[r, c] == 0 ? '█' : ' ';
            else if (style == "ascii")
                ch = grid[r, c] == 0 ? '#' : '.';
            else
                ch = grid[r, c] == 0 ? '▓' : ' ';

            if (isCurrent) sb.Append('◈');
            else if (isPath && grid[r, c] == 1) sb.Append('·');
            else sb.Append(ch);
        }
        sb.AppendLine();
    }
    Console.SetCursorPosition(0, 0);
    Console.Write(sb);
}

void AnimFrame(HashSet<(int, int)>? path = null, (int, int)? cur = null)
{
    if (!animate) return;
    Render(path, cur);
    Thread.Sleep(animDelay);
}

// ── Algorithms ───────────────────────────────────────────────────────────────

void DFS()
{
    var rng = new Random();
    var stack = new Stack<(int r, int c)>();
    var visited = new HashSet<(int, int)>();

    var start = (r: 0, c: 0);
    visited.Add(start); Carve(start.r, start.c);
    stack.Push(start);

    while (stack.Count > 0)
    {
        var cur = stack.Peek();
        var nbrs = Neighbours(cur.r, cur.c, CH, CW)
            .Where(n => n.r >= 0 && n.r < CH && n.c >= 0 && n.c < CW && !visited.Contains(n))
            .ToArray();

        if (nbrs.Length == 0) { stack.Pop(); continue; }

        var next = nbrs[rng.Next(nbrs.Length)];
        CarveWall(cur, next);
        Carve(next.r, next.c);
        visited.Add(next);
        stack.Push(next);
        AnimFrame(null, CellToGrid(next.r, next.c));
    }
}

void Prims()
{
    var rng = new Random();
    var inMaze = new HashSet<(int, int)>();
    var frontier = new List<((int r, int c) cell, (int r, int c) from)>();

    void AddFrontier(int cr, int cc, (int r, int c) from)
    {
        foreach (var n in Neighbours(cr, cc, CH, CW))
            if (n.r >= 0 && n.r < CH && n.c >= 0 && n.c < CW && !inMaze.Contains(n))
                frontier.Add((n, from));
    }

    var s = (r: 0, c: 0);
    inMaze.Add(s); Carve(s.r, s.c);
    AddFrontier(s.r, s.c, s);

    while (frontier.Count > 0)
    {
        int idx = rng.Next(frontier.Count);
        var (cell, from) = frontier[idx];
        frontier.RemoveAt(idx);

        if (inMaze.Contains(cell)) continue;
        inMaze.Add(cell); Carve(cell.r, cell.c);
        CarveWall(from, cell);
        AddFrontier(cell.r, cell.c, cell);
        AnimFrame(null, CellToGrid(cell.r, cell.c));
    }
}

void Kruskals()
{
    var rng = new Random();
    // Union-Find
    var parent = new (int r, int c)[CH, CW];
    for (int r = 0; r < CH; r++) for (int c = 0; c < CW; c++) { parent[r, c] = (r, c); Carve(r, c); }

    (int r, int c) Find((int r, int c) x)
    {
        while (parent[x.r, x.c] != x) { parent[x.r, x.c] = parent[parent[x.r, x.c].r, parent[x.r, x.c].c]; x = parent[x.r, x.c]; }
        return x;
    }
    bool Union((int r, int c) a, (int r, int c) b)
    {
        var ra = Find(a); var rb = Find(b);
        if (ra == rb) return false;
        parent[ra.r, ra.c] = rb; return true;
    }

    // all edges
    var edges = new List<((int r, int c) a, (int r, int c) b)>();
    for (int r = 0; r < CH; r++)
        for (int c = 0; c < CW; c++)
        {
            if (r + 1 < CH) edges.Add(((r, c), (r + 1, c)));
            if (c + 1 < CW) edges.Add(((r, c), (r, c + 1)));
        }

    // shuffle
    for (int i = edges.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (edges[i], edges[j]) = (edges[j], edges[i]); }

    foreach (var (a, b) in edges)
    {
        if (Union(a, b)) { CarveWall(a, b); AnimFrame(null, CellToGrid(a.r, a.c)); }
    }
}

void AldousBroder()
{
    var rng = new Random();
    var visited = new HashSet<(int, int)>();
    int total = CH * CW;

    var cur = (r: rng.Next(CH), c: rng.Next(CW));
    visited.Add(cur); Carve(cur.r, cur.c);

    while (visited.Count < total)
    {
        var nbrs = Neighbours(cur.r, cur.c, CH, CW)
            .Where(n => n.r >= 0 && n.r < CH && n.c >= 0 && n.c < CW)
            .ToArray();
        var next = nbrs[rng.Next(nbrs.Length)];
        if (!visited.Contains(next)) { CarveWall(cur, next); Carve(next.r, next.c); visited.Add(next); }
        cur = next;
        AnimFrame(null, CellToGrid(cur.r, cur.c));
    }
}

// ── A* solver ────────────────────────────────────────────────────────────────
HashSet<(int, int)> AStar((int r, int c) start, (int r, int c) goal)
{
    var open = new PriorityQueue<(int, int), int>();
    var cameFrom = new Dictionary<(int, int), (int, int)>();
    var gScore = new Dictionary<(int, int), int> { [start] = 0 };

    open.Enqueue(start, 0);

    int H2(int r, int c) => Math.Abs(r - goal.r) + Math.Abs(c - goal.c);

    while (open.Count > 0)
    {
        var cur = open.Dequeue();
        if (cur == goal) break;

        foreach (var dir in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            var n = (cur.Item1 + dir.Item1, cur.Item2 + dir.Item2);
            if (n.Item1 < 0 || n.Item1 >= H || n.Item2 < 0 || n.Item2 >= W) continue;
            if (grid[n.Item1, n.Item2] == 0) continue;
            int ng = gScore[cur] + 1;
            if (!gScore.TryGetValue(n, out int og) || ng < og)
            {
                gScore[n] = ng; cameFrom[n] = cur;
                open.Enqueue(n, ng + H2(n.Item1, n.Item2));
            }
        }
    }

    var path = new HashSet<(int, int)>();
    var at = goal;
    while (cameFrom.ContainsKey(at)) { path.Add(at); at = cameFrom[at]; }
    path.Add(start);
    return path;
}

// ── Main ─────────────────────────────────────────────────────────────────────
Console.OutputEncoding = Encoding.UTF8;
Console.CursorVisible = false;
try
{
    Console.Clear();
    Console.WriteLine($"Generating {W}×{H} maze with {algoName.ToUpper()} algorithm...\n");
    Thread.Sleep(600);

    // open entrance and exit
    grid[1, 0] = 1;
    grid[H - 2, W - 1] = 1;

    if (animate) { Console.Clear(); }

    switch (algoName)
    {
        case "prim":    Prims(); break;
        case "kruskal": Kruskals(); break;
        case "aldous":  AldousBroder(); break;
        default:        DFS(); break;
    }

    Render();

    if (solve)
    {
        Console.SetCursorPosition(0, H + 1);
        Console.WriteLine("Solving with A*...");
        Thread.Sleep(400);
        var path = AStar((1, 0), (H - 2, W - 1));
        // animate path reveal
        var partial = new HashSet<(int, int)>();
        foreach (var p in path.OrderBy(_ => Guid.NewGuid()))
        {
            partial.Add(p);
            if (animate) { Render(partial); Thread.Sleep(8); }
        }
        Render(path);
        Console.SetCursorPosition(0, H + 1);
        Console.WriteLine($"Path length: {path.Count} cells. Press any key to exit.");
    }
    else
    {
        Console.SetCursorPosition(0, H + 1);
        Console.WriteLine($"Done! {W}×{H} maze — {algoName.ToUpper()}. Press any key to exit.");
    }

    Console.ReadKey(true);
}
finally
{
    Console.CursorVisible = true;
}
