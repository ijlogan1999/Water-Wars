// BlueprintCompiler.cs
// ---------------------------------------------------------------------------
// Maps drawn as letters, read straight into the game. (This is the Unity port of
// Tools/blueprint.py: the same letters, the same rules, the same pieces.)
//
// A map is a text file in Assets/WaterWars/Resources/Maps/ that looks like this:
//
//   name: Juniper Green
//   start: Juniper St
//   mode: flag                (flag = two-ended map: Flag Rush and Dye Raid. Leave out for Big Splash.)
//   A: the big back yard behind the corner house (Orange's zone)
//   B: the big back yard behind the corner house (Teal's zone)
//   radius: 11
//   note: anything you like
//   grid:
//   XXXXXXXXXXXXXXX
//   X......1......X
//   ...
//
// One letter is one 2 m square, north is at the top, everything starts solid and
// you carve the paths. The letters are listed in Letters below (and in the map
// painter: Water Wars > Map Painter). Dye Raid goals can be placed by hand with
// 3 (Orange's laundry), 4 (Orange's buckets), 5 (Teal's laundry), 6 (Teal's
// buckets); each crew's goals go in the OTHER crew's half. Leave them out and the
// game picks spots itself.
//
// Compile() checks the drawing and turns it into a MapDef, or throws a
// BlueprintProblem that says what's wrong, row and column.
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WaterWars
{
    public class BlueprintProblem : System.Exception
    {
        public BlueprintProblem(string message) : base(message) { }
    }

    /// A map file read into its parts (before compiling).
    public class BlueprintText
    {
        public string Name = "Untitled", Start = "", Mode = "", A = "site A", B = "site B", Note = "";
        public float Radius = 8f;
        public List<string> Rows = new List<string>();

        public bool TwoEnded { get { return Mode == "flag" || Mode == "dyeraid"; } }

        public static BlueprintText Parse(string text)
        {
            var bp = new BlueprintText();
            bool inGrid = false;
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                if (inGrid)
                {
                    var t = raw.Trim();
                    if (t.Length == 0) continue;
                    bp.Rows.Add(t.Split(' ', '\t')[0]);   // anything after a space is a row number or a note
                    continue;
                }
                int colon = raw.IndexOf(':');
                if (colon < 0) continue;
                string key = raw.Substring(0, colon).Trim().ToLowerInvariant(), val = raw.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "name": bp.Name = val; break;
                    case "start": bp.Start = val; break;
                    case "mode": bp.Mode = val.ToLowerInvariant(); break;
                    case "a": bp.A = val; break;
                    case "b": bp.B = val; break;
                    case "note": bp.Note = val; break;
                    case "radius": float.TryParse(val, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out bp.Radius); break;
                    case "grid": inGrid = true; break;
                }
            }
            return bp;
        }

        public string Write()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("name: ").Append(Name).Append('\n');
            if (Start != "") sb.Append("start: ").Append(Start).Append('\n');
            if (Mode != "") sb.Append("mode: ").Append(Mode).Append('\n');
            sb.Append("A: ").Append(A).Append('\n');
            sb.Append("B: ").Append(B).Append('\n');
            sb.Append("radius: ").Append(Radius.ToString(System.Globalization.CultureInfo.InvariantCulture)).Append('\n');
            if (Note != "") sb.Append("note: ").Append(Note.Replace('\n', ' ')).Append('\n');
            sb.Append("grid:\n");
            for (int r = 0; r < Rows.Count; r++) sb.Append(Rows[r]).Append("  ").Append(r.ToString("00")).Append('\n');
            return sb.ToString();
        }
    }

    public static class BlueprintCompiler
    {
        public const float Cell = 2f;   // meters per letter (MapBuilder.BlueprintCell)

        // ---- The letters ------------------------------------------------------------
        static readonly Dictionary<char, int> Ground = new Dictionary<char, int> { { '.', -1 }, { ',', 0 }, { ':', 1 }, { ';', 2 }, { 's', 3 } };   // paint number, -1 = grass
        static readonly string Marks = "12ABF3456";
        static readonly string Optional = "F3456";
        static readonly Dictionary<char, int> Ramp = new Dictionary<char, int> { { '>', 0 }, { '^', 90 }, { '<', 180 }, { 'v', 270 } };
        static readonly Dictionary<char, float> Houses = new Dictionary<char, float>
            { { 'H', 8.8f }, { 'I', 8.8f }, { 'J', 8.8f }, { 'K', 8.8f }, { 'h', 5.7f }, { 'i', 5.7f }, { 'j', 5.7f }, { 'k', 5.7f } };
        const float HouseDeep = 8f;
        static readonly Dictionary<char, Prop.Kind> Boxes = new Dictionary<char, Prop.Kind>
        {
            { 'G', Prop.Kind.Lockup }, { 'S', Prop.Kind.Shed }, { 'X', Prop.Kind.Bush }, { 'T', Prop.Kind.Thicket }, { 'o', Prop.Kind.Crate },
            { '_', Prop.Kind.Yard }, { 'w', Prop.Kind.Pool }, { '~', Prop.Kind.Water }, { 'Q', Prop.Kind.School }, { 'P', Prop.Kind.Portable },
            { 'b', Prop.Kind.Bleachers }, { 'D', Prop.Kind.Dumpster }, { 'c', Prop.Kind.Step }, { 'C', Prop.Kind.Tallstep }, { 'n', Prop.Kind.Chainlink },
        };
        const string Fence = "-|+";
        static readonly Dictionary<int, Prop.Kind> Vehicles = new Dictionary<int, Prop.Kind> { { 2, Prop.Kind.Car }, { 3, Prop.Kind.Van }, { 4, Prop.Kind.Truck }, { 5, Prop.Kind.RV } };

        /// Every letter and what it is (for the map painter's palette).
        public static readonly (char Letter, string What, Color Color)[] Letters =
        {
            ('.', "grass", new Color(0.62f, 0.81f, 0.48f)), (',', "pavement", new Color(0.86f, 0.84f, 0.8f)),
            (':', "street", new Color(0.45f, 0.45f, 0.48f)), (';', "dirt", new Color(0.78f, 0.66f, 0.47f)),
            ('s', "sand", new Color(0.93f, 0.86f, 0.62f)),
            ('1', "Orange start (attackers)", new Color(1f, 0.54f, 0.12f)), ('2', "Teal start (defenders)", new Color(0.1f, 0.72f, 0.72f)),
            ('A', "site A / Orange zone", new Color(0.24f, 0.55f, 1f)), ('B', "site B / Teal zone", new Color(0.24f, 0.55f, 1f)),
            ('F', "flag (two-ended maps)", new Color(1f, 0.83f, 0f)),
            ('3', "Dye Raid: Orange's laundry", new Color(1f, 0.7f, 0.4f)), ('4', "Dye Raid: Orange's buckets", new Color(1f, 0.7f, 0.4f)),
            ('5', "Dye Raid: Teal's laundry", new Color(0.45f, 0.85f, 0.85f)), ('6', "Dye Raid: Teal's buckets", new Color(0.45f, 0.85f, 0.85f)),
            ('H', "two-storey house", new Color(0.71f, 0.4f, 0.29f)), ('I', "two-storey house (next door)", new Color(0.66f, 0.36f, 0.26f)),
            ('J', "two-storey house", new Color(0.71f, 0.4f, 0.29f)), ('K', "two-storey house", new Color(0.66f, 0.36f, 0.26f)),
            ('h', "one-storey house", new Color(0.85f, 0.64f, 0.55f)), ('i', "one-storey house (next door)", new Color(0.8f, 0.6f, 0.5f)),
            ('j', "one-storey house", new Color(0.85f, 0.64f, 0.55f)), ('k', "one-storey house", new Color(0.8f, 0.6f, 0.5f)),
            ('G', "garage, door shut", new Color(0.5f, 0.5f, 0.5f)), ('g', "open garage floor (3 x 4)", new Color(0.33f, 0.33f, 0.35f)),
            ('S', "shed", new Color(0.44f, 0.5f, 0.4f)), ('X', "hedge", new Color(0.18f, 0.42f, 0.18f)),
            ('T', "trees and brush", new Color(0.12f, 0.3f, 0.12f)),
            ('-', "fence east-west", new Color(0.45f, 0.3f, 0.18f)), ('|', "fence north-south", new Color(0.45f, 0.3f, 0.18f)),
            ('+', "fence corner", new Color(0.45f, 0.3f, 0.18f)),
            ('o', "crates (shoot over)", new Color(0.82f, 0.62f, 0.42f)), ('w', "pool (see over)", new Color(0.45f, 0.75f, 0.95f)),
            ('V', "vehicle (2 car, 3 van, 4 truck, 5 RV)", new Color(0.2f, 0.35f, 0.62f)), ('Y', "school bus (5)", new Color(0.95f, 0.75f, 0.1f)),
            ('Q', "school", new Color(0.7f, 0.42f, 0.35f)), ('P', "portable classroom", new Color(0.85f, 0.7f, 0.43f)),
            ('b', "bleachers (shoot over)", new Color(0.7f, 0.72f, 0.75f)), ('Z', "road work", new Color(0.95f, 0.55f, 0.1f)),
            ('D', "dumpster", new Color(0.2f, 0.4f, 0.3f)), ('l', "logs (one wide)", new Color(0.55f, 0.36f, 0.2f)),
            ('~', "water (see across)", new Color(0.3f, 0.6f, 0.9f)), ('c', "climb crates 1 m", new Color(0.8f, 0.6f, 0.35f)),
            ('C', "tall climb crates 2.1 m", new Color(0.65f, 0.45f, 0.25f)), ('n', "chain-link", new Color(0.65f, 0.67f, 0.7f)),
            ('_', "closed yard", new Color(0.55f, 0.7f, 0.45f)), ('p', "party tent floor", new Color(1f, 0.6f, 0.75f)),
            ('^', "treehouse, ramp north", new Color(0.48f, 0.32f, 0.19f)), ('v', "treehouse, ramp south", new Color(0.48f, 0.32f, 0.19f)),
            ('<', "treehouse, ramp west", new Color(0.48f, 0.32f, 0.19f)), ('>', "treehouse, ramp east", new Color(0.48f, 0.32f, 0.19f)),
        };

        public static bool IsWalk(char ch) { return Ground.ContainsKey(ch) || Marks.IndexOf(ch) >= 0 || Ramp.ContainsKey(ch) || ch == 'g' || ch == 'p'; }
        static bool Known(char ch)
        {
            return IsWalk(ch) || Houses.ContainsKey(ch) || Boxes.ContainsKey(ch) || Fence.IndexOf(ch) >= 0 || ch == 'V' || ch == 'Y' || ch == 'Z' || ch == 'l';
        }

        // (column, row) steps; row 0 is the north edge
        static readonly Vector2Int N = new Vector2Int(0, -1), E = new Vector2Int(1, 0), S = new Vector2Int(0, 1), W = new Vector2Int(-1, 0);

        struct Rect4 { public char Ch; public int C, R, W, H; }

        /// Join touching squares of the same letter into rectangles.
        static List<Rect4> Rectangles(List<string> rows, System.Func<char, bool> letters)
        {
            int hn = rows.Count, wn = rows[0].Length;
            var used = new bool[hn, wn];
            var o = new List<Rect4>();
            for (int r = 0; r < hn; r++)
                for (int c = 0; c < wn; c++)
                {
                    char ch = rows[r][c];
                    if (!letters(ch) || used[r, c]) continue;
                    int w = 1;
                    while (c + w < wn && rows[r][c + w] == ch && !used[r, c + w]) w++;
                    int h = 1;
                    while (r + h < hn && Enumerable.Range(0, w).All(k => rows[r + h][c + k] == ch && !used[r + h, c + k])) h++;
                    for (int rr = r; rr < r + h; rr++) for (int cc = c; cc < c + w; cc++) used[rr, cc] = true;
                    o.Add(new Rect4 { Ch = ch, C = c, R = r, W = w, H = h });
                }
            return o;
        }

        /// Check the drawing and return the problems (empty = fine).
        public static List<string> Check(BlueprintText bp)
        {
            var bad = new List<string>();
            var rows = bp.Rows;
            if (rows.Count < 3) { bad.Add("the grid is empty"); return bad; }
            int wn = rows[0].Length, hn = rows.Count;
            for (int i = 0; i < hn; i++) if (rows[i].Length != wn) bad.Add("row " + i + " is " + rows[i].Length + " long, row 0 is " + wn);
            if (bad.Count > 0) return bad;
            System.Func<int, int, char?> at = (c, r) => r >= 0 && r < hn && c >= 0 && c < wn ? rows[r][c] : (char?)null;
            System.Func<int, int, bool> walk = (c, r) => { var ch = at(c, r); return ch.HasValue && IsWalk(ch.Value); };
            for (int r = 0; r < hn; r++)
                for (int c = 0; c < wn; c++)
                {
                    char ch = rows[r][c];
                    if (!Known(ch)) bad.Add("row " + r + " col " + c + ": no such letter '" + ch + "'");
                    if ((r == 0 || r == hn - 1 || c == 0 || c == wn - 1) && IsWalk(ch)) bad.Add("row " + r + " col " + c + ": the outside ring must be solid");
                }
            if (bad.Count > 0) return bad;
            var where = Where(rows);
            foreach (char m in Marks)
            {
                int n = where.ContainsKey(m) ? where[m].Count : 0;
                if (Optional.IndexOf(m) >= 0 && n == 0) continue;
                if (n != 1) bad.Add("needs exactly one '" + m + "', found " + n);
            }
            for (int r = 0; r < hn; r++)
                for (int c = 0; c < wn; c++)
                {
                    char ch = rows[r][c];
                    if (IsWalk(ch))
                        foreach (int dc in new[] { 1, -1 })
                            if (walk(c + dc, r + 1) && !walk(c + dc, r) && !walk(c, r + 1))
                                bad.Add("row " + r + " col " + c + ": floor touches floor only at a corner (toward row " + (r + 1) + " col " + (c + dc) + ")");
                    if (ch == '_')
                        for (int dc = -1; dc <= 1; dc++) for (int dr = -1; dr <= 1; dr++)
                                if (walk(c + dc, r + dr)) bad.Add("row " + r + " col " + c + ": closed yard is open to floor at row " + (r + dr) + " col " + (c + dc));
                    if (ch == '-' || ch == '|')
                        foreach (var d in ch == '-' ? new[] { N, S } : new[] { E, W })
                        {
                            var nb = at(c + d.x, r + d.y);
                            if (nb.HasValue && !IsWalk(nb.Value) && Fence.IndexOf(nb.Value) < 0 && nb.Value != '_')
                                bad.Add("row " + r + " col " + c + ": fence '" + ch + "' runs right beside a solid '" + nb.Value + "': leave floor or yard on both sides");
                        }
                }
            if (bad.Count == 0)
            {
                var start = where['1'][0];
                var seen = new HashSet<Vector2Int> { start };
                var todo = new Stack<Vector2Int>(); todo.Push(start);
                while (todo.Count > 0)
                {
                    var p = todo.Pop();
                    foreach (var d in new[] { N, E, S, W })
                    {
                        var q = p + d;
                        if (walk(q.x, q.y) && seen.Add(q)) todo.Push(q);
                    }
                }
                int lost = 0; string first = null;
                for (int r = 0; r < hn; r++) for (int c = 0; c < wn; c++)
                        if (walk(c, r) && !seen.Contains(new Vector2Int(c, r))) { lost++; if (first == null) first = "row " + r + " col " + c; }
                if (lost > 0) bad.Add(lost + " squares of floor cannot be reached from the start, e.g. " + first);
            }
            return bad;
        }

        static Dictionary<char, List<Vector2Int>> Where(List<string> rows)
        {
            var where = new Dictionary<char, List<Vector2Int>>();
            for (int r = 0; r < rows.Count; r++)
                for (int c = 0; c < rows[r].Length; c++)
                {
                    char ch = rows[r][c];
                    if (Marks.IndexOf(ch) < 0) continue;
                    if (!where.ContainsKey(ch)) where[ch] = new List<Vector2Int>();
                    where[ch].Add(new Vector2Int(c, r));
                }
            return where;
        }

        /// Turn a drawing into a map the game builds. Throws BlueprintProblem if it doesn't make sense.
        public static MapDef Compile(BlueprintText bp)
        {
            var bad = Check(bp);
            if (bad.Count > 0) throw new BlueprintProblem(bp.Name + ":\n  " + string.Join("\n  ", bad.Take(30)));
            var rows = bp.Rows;
            int hn = rows.Count, wn = rows[0].Length;
            System.Func<int, int, char?> at = (c, r) => r >= 0 && r < hn && c >= 0 && c < wn ? rows[r][c] : (char?)null;
            System.Func<int, int, bool> walk = (c, r) => { var ch = at(c, r); return ch.HasValue && IsWalk(ch.Value); };
            System.Func<int, float> X = c => c * Cell;               // west edge of column c
            System.Func<int, float> Y = r => (hn - r) * Cell;        // north edge of row r
            System.Func<int, int, Vector2> mid = (c, r) => new Vector2(X(c) + Cell / 2, Y(r) - Cell / 2);
            var props = new List<Prop>();
            System.Action<Prop.Kind, float[]> add = (k, v) => props.Add(new Prop(k, v));

            // ---- ground colors ------------------------------------------------------
            System.Func<int, int, int> ground = (c, r) =>
            {
                char ch = rows[r][c];
                if (Ground.ContainsKey(ch)) return Ground[ch];
                if (ch == 'g' || ch == 'p') return 0;
                if (Marks.IndexOf(ch) >= 0 || Ramp.ContainsKey(ch))
                {
                    var near = new List<int>();
                    foreach (var d in new[] { W, E, N, S }) { var nb = at(c + d.x, r + d.y); if (nb.HasValue && Ground.ContainsKey(nb.Value)) near.Add(Ground[nb.Value]); }
                    if (near.Count == 0) return -1;
                    // the most common (ties: the biggest number, like Python's max over a set)
                    return near.Distinct().OrderByDescending(v => near.Count(x => x == v)).ThenByDescending(v => v).First();
                }
                return -2;   // solid
            };
            var gl = new List<string>();
            for (int r = 0; r < hn; r++)
            {
                var sb = new System.Text.StringBuilder();
                for (int c = 0; c < wn; c++) { int g = ground(c, r); sb.Append(g >= 0 ? "abcd"[g] : ' '); }
                gl.Add(sb.ToString());
            }
            foreach (var b in Rectangles(gl, ch => "abcd".IndexOf(ch) >= 0))
            {
                var bx = Box(b, X, Y);
                add(Prop.Kind.Paint, new[] { bx.x, bx.y, bx.z, bx.w, "abcd".IndexOf(b.Ch) });
            }

            System.Func<Rect4, Dictionary<int, float>> floorAlong = b => new Dictionary<int, float>
            {
                { 0, Enumerable.Range(b.R, b.H).Count(rr => walk(b.C + b.W, rr)) }, { 90, Enumerable.Range(b.C, b.W).Count(cc => walk(cc, b.R - 1)) },
                { 180, Enumerable.Range(b.R, b.H).Count(rr => walk(b.C - 1, rr)) }, { 270, Enumerable.Range(b.C, b.W).Count(cc => walk(cc, b.R + b.H)) },
            };
            System.Func<int, int, bool> rim = (cc, rr) => !(0 < cc && cc < wn - 1 && 0 < rr && rr < hn - 1);
            System.Func<int, int, float> v = (cc, rr) =>
            {
                if (walk(cc, rr)) { char ch = at(cc, rr).Value; return ch == ':' ? 3f : ch == ',' ? 2f : 1f; }
                return rim(cc, rr) ? 1.2f : 0f;
            };
            System.Func<Rect4, Dictionary<int, float>> streetAlong = b => new Dictionary<int, float>
            {
                { 0, Enumerable.Range(b.R, b.H).Sum(rr => v(b.C + b.W, rr)) }, { 90, Enumerable.Range(b.C, b.W).Sum(cc => v(cc, b.R - 1)) },
                { 180, Enumerable.Range(b.R, b.H).Sum(rr => v(b.C - 1, rr)) }, { 270, Enumerable.Range(b.C, b.W).Sum(cc => v(cc, b.R + b.H)) },
            };

            // ---- houses -------------------------------------------------------------
            foreach (var b in Rectangles(rows, ch => Houses.ContainsKey(ch)))
            {
                var bx = Box(b, X, Y);
                float x = bx.x, y = bx.y, sx = bx.z, sy = bx.w;
                var f = streetAlong(b);
                System.Func<int, bool> longSide = k => ((k == 90 || k == 270) == (b.W >= b.H));
                // max by (floor score, long side, k == 270 or 0); ties keep the first in 0, 90, 180, 270
                int a = 0; bool firstPick = true; (float, int, int) best = (0, 0, 0);
                foreach (int k in new[] { 0, 90, 180, 270 })
                {
                    var key = (f[k], longSide(k) ? 1 : 0, (k == 270 || k == 0) ? 1 : 0);
                    if (firstPick || key.CompareTo(best) > 0) { best = key; a = k; firstPick = false; }
                }
                var outSide = new Dictionary<int, bool>
                {
                    { 0, Enumerable.Range(b.R, b.H).All(rr => rim(b.C + b.W, rr)) }, { 90, Enumerable.Range(b.C, b.W).All(cc => rim(cc, b.R - 1)) },
                    { 180, Enumerable.Range(b.R, b.H).All(rr => rim(b.C - 1, rr)) }, { 270, Enumerable.Range(b.C, b.W).All(cc => rim(cc, b.R + b.H)) },
                };
                foreach (int k in outSide.Keys.Where(k => outSide[k]).OrderBy(k => (k == 0 || k == 180) ? sx : sy))
                {
                    float thick = (k == 0 || k == 180) ? sx : sy;
                    if (thick >= HouseDeep) break;
                    float edge = k == 0 ? X(wn) - X(b.C + b.W) : k == 180 ? X(b.C) - X(0) : k == 90 ? Y(0) - Y(b.R) : Y(b.R + b.H) - Y(hn);
                    float grow = Mathf.Min(HouseDeep - thick, edge + 4.5f);
                    int dx = k == 0 ? 1 : k == 180 ? -1 : 0, dy = k == 90 ? 1 : k == 270 ? -1 : 0;
                    x += dx * grow / 2; y += dy * grow / 2;
                    if (dx != 0) sx += grow; else sy += grow;
                    break;
                }
                bool turned = a == 90 || a == 270;
                add(Prop.Kind.House, new[] { x, y, a, turned ? sx : sy, turned ? sy : sx, Houses[b.Ch] });
            }
            // ---- plain boxes ----------------------------------------------------------
            foreach (var b in Rectangles(rows, ch => Boxes.ContainsKey(ch)))
            {
                var bx = Box(b, X, Y);
                if (b.Ch == 'G' || b.Ch == 'b')
                {
                    var f = floorAlong(b);
                    int a = 0; float bf = -1;
                    foreach (int k in new[] { 0, 90, 180, 270 }) if (f[k] > bf) { bf = f[k]; a = k; }
                    int ang = a == 270 ? 0 : a == 0 ? 90 : a == 90 ? 180 : 270;
                    bool turned = a == 90 || a == 270;
                    add(Boxes[b.Ch], new[] { bx.x, bx.y, ang, turned ? bx.z : bx.w, turned ? bx.w : bx.z });
                }
                else if (b.Ch == 'D') add(Prop.Kind.Dumpster, new[] { bx.x, bx.y, 0f, bx.z - 0.4f, bx.w - 0.4f });
                else add(Boxes[b.Ch], new[] { bx.x, bx.y, 0f, bx.z, bx.w });
            }
            // ---- road work -------------------------------------------------------------
            foreach (var b in Rectangles(rows, ch => ch == 'Z'))
            {
                var bx = Box(b, X, Y); var f = floorAlong(b);
                int bits = (f[270] > 0 ? 1 : 0) | (f[0] > 0 ? 2 : 0) | (f[90] > 0 ? 4 : 0) | (f[180] > 0 ? 8 : 0);
                add(Prop.Kind.Roadwork, new[] { bx.x, bx.y, 0f, bx.z, bx.w, bits });
            }
            // ---- logs -------------------------------------------------------------------
            foreach (var b in Rectangles(rows, ch => ch == 'l'))
            {
                if (Mathf.Min(b.W, b.H) != 1) throw new BlueprintProblem(bp.Name + ": row " + b.R + " col " + b.C + ": logs are one square wide, these are " + b.W + " x " + b.H);
                var bx = Box(b, X, Y);
                add(Prop.Kind.Logs, new[] { bx.x, bx.y, b.W >= b.H ? 0f : 90f, Mathf.Max(bx.z, bx.w) - 0.3f });
            }
            // ---- vehicles -------------------------------------------------------------
            foreach (var b in Rectangles(rows, ch => ch == 'V'))
            {
                int n = Mathf.Max(b.W, b.H);
                if (Mathf.Min(b.W, b.H) != 1 || !Vehicles.ContainsKey(n)) throw new BlueprintProblem(bp.Name + ": row " + b.R + " col " + b.C + ": a vehicle is 2 to 5 squares in one line, this is " + b.W + " x " + b.H);
                var bx = Box(b, X, Y);
                add(Vehicles[n], new[] { bx.x, bx.y, b.W > 1 ? 0f : 90f });
            }
            foreach (var b in Rectangles(rows, ch => ch == 'Y'))
            {
                if (Mathf.Min(b.W, b.H) != 1 || Mathf.Max(b.W, b.H) != 5) throw new BlueprintProblem(bp.Name + ": row " + b.R + " col " + b.C + ": a school bus is 5 squares in one line");
                var bx = Box(b, X, Y);
                add(Prop.Kind.Bus, new[] { bx.x, bx.y, b.W > 1 ? 0f : 90f });
            }
            // ---- open garages -------------------------------------------------------------
            foreach (var b in Rectangles(rows, ch => ch == 'g'))
            {
                if (!((b.W == 3 && b.H == 4) || (b.W == 4 && b.H == 3))) throw new BlueprintProblem(bp.Name + ": row " + b.R + " col " + b.C + ": an open garage is 3 x 4 squares, this is " + b.W + " x " + b.H);
                var ends = b.H == 4
                    ? new[] { (90, new Vector2Int(b.C + 1, b.R - 1)), (270, new Vector2Int(b.C + 1, b.R + b.H)) }
                    : new[] { (180, new Vector2Int(b.C - 1, b.R + 1)), (0, new Vector2Int(b.C + b.W, b.R + 1)) };
                var opens = ends.Where(e => walk(e.Item2.x, e.Item2.y)).ToList();
                if (opens.Count == 0) throw new BlueprintProblem(bp.Name + ": row " + b.R + " col " + b.C + ": the open garage has no floor at either end");
                opens = opens.OrderBy(o => ground(o.Item2.x, o.Item2.y) == -1 ? 1 : 0).ToList();   // the big door goes on the paved side
                var bx = Box(b, X, Y);
                add(Prop.Kind.Garage, new[] { bx.x, bx.y, opens[0].Item1, opens.Count > 1 ? 1f : 0f });
            }
            // ---- party tents ------------------------------------------------------------
            foreach (var b in Rectangles(rows, ch => ch == 'p'))
            {
                var bx = Box(b, X, Y);
                add(Prop.Kind.Tent, new[] { bx.x, bx.y, 0f, bx.z, bx.w });
            }
            // ---- treehouses ------------------------------------------------------------
            for (int r = 0; r < hn; r++)
                for (int c = 0; c < wn; c++)
                    if (Ramp.ContainsKey(rows[r][c])) { var m = mid(c, r); add(Prop.Kind.Treehouse, new[] { m.x, m.y, Ramp[rows[r][c]] }); }
            // ---- fences: lines from square middle to square middle --------------------------
            var wants = new Dictionary<char, Vector2Int[]> { { '-', new[] { E, W } }, { '|', new[] { N, S } }, { '+', new[] { N, E, S, W } } };
            var horiz = new SortedDictionary<float, List<Vector2>>();
            var vert = new SortedDictionary<float, List<Vector2>>();
            for (int r = 0; r < hn; r++)
                for (int c = 0; c < wn; c++)
                {
                    char ch = rows[r][c];
                    if (Fence.IndexOf(ch) < 0) continue;
                    var m = mid(c, r);
                    foreach (var d in wants[ch])
                    {
                        var nb = at(c + d.x, r + d.y);
                        var opp = new Vector2Int(-d.x, -d.y);
                        if (nb.HasValue && IsWalk(nb.Value) && ch == '+') continue;
                        float reach = nb.HasValue && Fence.IndexOf(nb.Value) >= 0 && !wants[nb.Value].Contains(opp) ? Cell : Cell / 2;
                        if (d.y == 0)
                        {
                            float key = Mathf.Round(m.y * 1000f) / 1000f;
                            if (!horiz.ContainsKey(key)) horiz[key] = new List<Vector2>();
                            float a1 = m.x, a2 = m.x + d.x * reach;
                            horiz[key].Add(new Vector2(Mathf.Min(a1, a2), Mathf.Max(a1, a2)));
                        }
                        else
                        {
                            float key = Mathf.Round(m.x * 1000f) / 1000f;
                            if (!vert.ContainsKey(key)) vert[key] = new List<Vector2>();
                            float a1 = m.y, a2 = m.y - d.y * reach;
                            vert[key].Add(new Vector2(Mathf.Min(a1, a2), Mathf.Max(a1, a2)));
                        }
                    }
                }
            foreach (var kv in horiz) foreach (var s in Joined(kv.Value)) add(Prop.Kind.Fence, new[] { s.x, kv.Key, s.y, kv.Key, -1f, 0f });
            foreach (var kv in vert) foreach (var s in Joined(kv.Value)) add(Prop.Kind.Fence, new[] { kv.Key, s.x, kv.Key, s.y, -1f, 0f });

            // ---- the map --------------------------------------------------------------
            float x1 = wn * Cell, y1 = hn * Cell;
            var area = new[] { 0f, 0f, x1, 0f, x1, y1, 0f, y1 };
            var where = Where(rows);
            System.Func<char, float[]> pt = m => { var p = mid(where[m][0].x, where[m][0].y); return new[] { p.x, p.y }; };
            var edges = new[]
            {
                new Edge(new[] { 0f, 0f }, new[] { x1, 0f }, Edge.Kind.Wall), new Edge(new[] { x1, 0f }, new[] { x1, y1 }, Edge.Kind.Wall),
                new Edge(new[] { x1, y1 }, new[] { 0f, y1 }, Edge.Kind.Wall), new Edge(new[] { 0f, y1 }, new[] { 0f, 0f }, Edge.Kind.Wall),
            };
            var sites = new[] { new SiteDef(bp.A, SiteKind.Spot, -1, pt('A'), bp.Radius), new SiteDef(bp.B, SiteKind.Spot, -1, pt('B'), bp.Radius) };
            float[] flag = where.ContainsKey('F') ? pt('F') : bp.TwoEnded ? new[] { x1 / 2f, y1 / 2f } : null;
            var def = new MapDef(bp.Name, bp.Note, bp.Start, area, pt('1'), pt('2'), sites, new Roadblock[0], edges, props.ToArray(), new int[0], new int[0], flag);
            // Dye Raid goals placed by hand (3 4 5 6), if any.
            if ("3456".All(ch => where.ContainsKey(ch)))
                def.DyeGoals = "3456".Select(ch => { var p = pt(ch); return new Vector2(p[0], p[1]); }).ToArray();
            return def;
        }

        static Vector4 Box(Rect4 b, System.Func<int, float> X, System.Func<int, float> Y)
        {
            return new Vector4(X(b.C) + b.W * Cell / 2, Y(b.R) - b.H * Cell / 2, b.W * Cell, b.H * Cell);   // center x, y, size x, y
        }

        static List<Vector2> Joined(List<Vector2> spans)
        {
            var o = new List<Vector2>();
            foreach (var s in spans.OrderBy(s => s.x).ThenBy(s => s.y))
            {
                if (o.Count > 0 && s.x <= o[o.Count - 1].y + 1e-6f) o[o.Count - 1] = new Vector2(o[o.Count - 1].x, Mathf.Max(o[o.Count - 1].y, s.y));
                else o.Add(s);
            }
            return o;
        }
    }

    /// Every map the game can play: the built-in ones (NeighborhoodData.cs), with any drawn
    /// map in Resources/Maps/ taking the place of a built-in map of the same name (or added
    /// at the end). Same list, same order on every computer, so online play agrees.
    public static class MapLibrary
    {
        static MapDef[] all;
        /// Problems found in map files (shown in the Console when the game starts).
        public static readonly List<string> Problems = new List<string>();

        public static MapDef[] All
        {
            get
            {
                if (all != null) return all;
                var list = new List<MapDef>(NeighborhoodData.Maps);
                var files = Resources.LoadAll<TextAsset>("Maps");
                System.Array.Sort(files, (a, b) => string.CompareOrdinal(a.name, b.name));
                foreach (var f in files)
                {
                    try
                    {
                        var def = BlueprintCompiler.Compile(BlueprintText.Parse(f.text));
                        int i = list.FindIndex(m => m.Name == def.Name);
                        if (i >= 0) list[i] = def; else list.Add(def);
                    }
                    catch (BlueprintProblem p)
                    {
                        Problems.Add(p.Message);
                        Debug.LogWarning("Water Wars: map file " + f.name + " has problems, so the game skipped it:\n" + p.Message);
                    }
                }
                all = list.ToArray();
                return all;
            }
        }

        /// Forget the list (the map painter calls this after saving).
        public static void Reload() { all = null; Problems.Clear(); }
    }
}
