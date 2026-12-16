// MapPainter.cs  (Editor only: this never ships in the game)
// ---------------------------------------------------------------------------
// Water Wars > Map Painter (menu at the top of Unity).
//
// Paint a map from above, one 2 m square at a time, with the same letters the old
// Python tools and the web Map Builder used. The maps live as text files in
// Assets/WaterWars/Resources/Maps/, and the game reads them when it starts: a file
// with the same name as a built-in map replaces it, a new name adds a map.
//
//   Left mouse      paint the chosen letter (drag to paint a line)
//   Shift + drag    fill a rectangle
//   Right mouse     pick up the letter under the mouse
//   Mirror          also paints the spot turned half way round (180 degrees), with
//                   Orange's letters swapped for Teal's, so both crews get the same map
//   Check           lists anything wrong (row and column), and walking times
//   Save            writes the file; Play this map starts the game on it
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace WaterWars.EditorTools
{
    public class MapPainter : EditorWindow
    {
        const string Folder = "Assets/WaterWars/Resources/Maps";

        string[] files = new string[0];
        int fileIndex = -1;
        string path = "";
        BlueprintText map;
        char brush = '.';
        bool mirror = true, dirty;
        float cellPx = 7f;
        Vector2 gridScroll, sideScroll;
        readonly List<List<string>> undo = new List<List<string>>();
        List<string> report = new List<string>();
        Vector2Int? dragFrom;
        int newW = 52, newH = 80;

        static readonly Dictionary<char, char> Swap = new Dictionary<char, char>
            { { '1', '2' }, { '2', '1' }, { 'A', 'B' }, { 'B', 'A' }, { '3', '5' }, { '5', '3' }, { '4', '6' }, { '6', '4' },
              { '^', 'v' }, { 'v', '^' }, { '<', '>' }, { '>', '<' } };

        [MenuItem("Water Wars/Map Painter")]
        static void Open() { GetWindow<MapPainter>("Map Painter").Show(); }

        void OnEnable() { Refresh(); if (fileIndex < 0 && files.Length > 0) Load(0); }

        void Refresh()
        {
            Directory.CreateDirectory(Folder);
            files = Directory.GetFiles(Folder, "*.txt").Select(f => f.Replace('\\', '/')).OrderBy(f => f).ToArray();
        }

        void Load(int i)
        {
            if (i < 0 || i >= files.Length) return;
            fileIndex = i; path = files[i];
            map = BlueprintText.Parse(File.ReadAllText(path));
            undo.Clear(); report.Clear(); dirty = false;
        }

        void OnGUI()
        {
            EditorGUILayout.BeginHorizontal();
            // ---- left: map list, details, letters --------------------------------------
            EditorGUILayout.BeginVertical(GUILayout.Width(280));
            sideScroll = EditorGUILayout.BeginScrollView(sideScroll);
            Side();
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
            // ---- right: the drawing -----------------------------------------------------
            EditorGUILayout.BeginVertical();
            if (map != null) Grid();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
        }

        void Side()
        {
            EditorGUILayout.LabelField("Maps in Resources/Maps", EditorStyles.boldLabel);
            var names = files.Select(Path.GetFileNameWithoutExtension).ToArray();
            int pick = EditorGUILayout.Popup(fileIndex, names);
            if (pick != fileIndex && (!dirty || EditorUtility.DisplayDialog("Map Painter", "Drop your unsaved changes?", "Drop them", "Keep editing"))) Load(pick);
            EditorGUILayout.BeginHorizontal();
            newW = EditorGUILayout.IntField(newW, GUILayout.Width(40)); GUILayout.Label("x", GUILayout.Width(10));
            newH = EditorGUILayout.IntField(newH, GUILayout.Width(40));
            if (GUILayout.Button("New map")) NewMap();
            if (map != null && GUILayout.Button("Copy")) CopyMap();
            EditorGUILayout.EndHorizontal();
            if (map == null) return;

            EditorGUILayout.Space();
            EditorGUI.BeginChangeCheck();
            map.Name = EditorGUILayout.TextField("Name", map.Name);
            map.Start = EditorGUILayout.TextField("Start (street)", map.Start);
            int mode = map.Mode == "dyeraid" || map.Mode == "flag" ? 1 : 0;
            mode = EditorGUILayout.Popup("Kind", mode, new[] { "Big Splash (sites A and B)", "Two-ended (Dye Raid, Flag Rush)" });
            map.Mode = mode == 1 ? (map.Mode == "" ? "dyeraid" : map.Mode) : "";
            map.A = EditorGUILayout.TextField("A", map.A);
            map.B = EditorGUILayout.TextField("B", map.B);
            map.Radius = EditorGUILayout.FloatField("Site radius (m)", map.Radius);
            EditorGUILayout.LabelField("Note");
            map.Note = EditorGUILayout.TextArea(map.Note, EditorStyles.textArea, GUILayout.MinHeight(48));
            if (EditorGUI.EndChangeCheck()) dirty = true;

            EditorGUILayout.Space();
            mirror = EditorGUILayout.ToggleLeft("Mirror (paint both halves, turned 180°)", mirror);
            cellPx = EditorGUILayout.Slider("Zoom", cellPx, 3f, 16f);
            EditorGUILayout.BeginHorizontal();
            GUI.enabled = undo.Count > 0;
            if (GUILayout.Button("Undo")) { map.Rows = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1); dirty = true; }
            GUI.enabled = true;
            if (GUILayout.Button("Check")) RunCheck();
            if (GUILayout.Button(dirty ? "Save *" : "Save")) Save();
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("Play this map")) { Save(); PlayerPrefs.SetString("WW.TestMap", map.Name); PlayerPrefs.Save(); EditorApplication.EnterPlaymode(); }
            if (report.Count > 0)
                EditorGUILayout.HelpBox(string.Join("\n", report.Take(25)) + (report.Count > 25 ? "\n... and " + (report.Count - 25) + " more" : ""), MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Letters (picked: '" + brush + "')", EditorStyles.boldLabel);
            foreach (var l in BlueprintCompiler.Letters)
            {
                var r = EditorGUILayout.GetControlRect(GUILayout.Height(16));
                EditorGUI.DrawRect(new Rect(r.x, r.y + 2, 12, 12), l.Color);
                var style = l.Letter == brush ? EditorStyles.boldLabel : EditorStyles.label;
                if (GUI.Button(new Rect(r.x + 16, r.y, r.width - 16, r.height), l.Letter + "   " + l.What, style)) brush = l.Letter;
            }
        }

        void Grid()
        {
            int hn = map.Rows.Count, wn = hn > 0 ? map.Rows[0].Length : 0;
            EditorGUILayout.LabelField(map.Name + ": " + wn + " x " + hn + " squares = " + (wn * 2) + " x " + (hn * 2) + " m. North is up.");
            gridScroll = EditorGUILayout.BeginScrollView(gridScroll);
            var area = GUILayoutUtility.GetRect(wn * cellPx, hn * cellPx);
            var colors = BlueprintCompiler.Letters.ToDictionary(l => l.Letter, l => l.Color);
            if (Event.current.type == EventType.Repaint)
            {
                for (int r = 0; r < hn; r++)
                    for (int c = 0; c < wn; c++)
                    {
                        char ch = map.Rows[r][c];
                        Color col; if (!colors.TryGetValue(ch, out col)) col = Color.magenta;
                        EditorGUI.DrawRect(new Rect(area.x + c * cellPx, area.y + r * cellPx, cellPx - (cellPx > 5 ? 0.5f : 0f), cellPx - (cellPx > 5 ? 0.5f : 0f)), col);
                    }
                if (cellPx >= 9)
                    for (int r = 0; r < hn; r++)
                        for (int c = 0; c < wn; c++)
                            if ("12ABF3456".IndexOf(map.Rows[r][c]) >= 0)
                                GUI.Label(new Rect(area.x + c * cellPx, area.y + r * cellPx - 2, cellPx + 6, cellPx + 4), map.Rows[r][c].ToString(), EditorStyles.miniBoldLabel);
                if (dragFrom.HasValue)
                {
                    var a = dragFrom.Value; var b = CellAt(area, Event.current.mousePosition, wn, hn);
                    if (b.HasValue)
                    {
                        int c0 = Mathf.Min(a.x, b.Value.x), r0 = Mathf.Min(a.y, b.Value.y), c1 = Mathf.Max(a.x, b.Value.x), r1 = Mathf.Max(a.y, b.Value.y);
                        var box = new Rect(area.x + c0 * cellPx, area.y + r0 * cellPx, (c1 - c0 + 1) * cellPx, (r1 - r0 + 1) * cellPx);
                        Handles.DrawSolidRectangleWithOutline(box, new Color(1, 1, 1, 0.15f), Color.white);
                    }
                }
            }
            var e = Event.current;
            var cell = CellAt(area, e.mousePosition, wn, hn);
            if (cell.HasValue && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                if (e.button == 1 && e.type == EventType.MouseDown) { brush = map.Rows[cell.Value.y][cell.Value.x]; e.Use(); Repaint(); }
                else if (e.button == 0)
                {
                    if (e.type == EventType.MouseDown) { undo.Add(new List<string>(map.Rows)); if (undo.Count > 60) undo.RemoveAt(0); }
                    if (e.shift) { if (e.type == EventType.MouseDown) dragFrom = cell; }
                    else Paint(cell.Value.x, cell.Value.y);
                    e.Use(); Repaint();
                }
            }
            if (e.type == EventType.MouseUp && dragFrom.HasValue)
            {
                if (cell.HasValue)
                {
                    var a = dragFrom.Value; var b = cell.Value;
                    for (int r = Mathf.Min(a.y, b.y); r <= Mathf.Max(a.y, b.y); r++)
                        for (int c = Mathf.Min(a.x, b.x); c <= Mathf.Max(a.x, b.x); c++) Paint(c, r);
                }
                dragFrom = null; e.Use(); Repaint();
            }
            if (e.type == EventType.MouseMove || dragFrom.HasValue) Repaint();
            EditorGUILayout.EndScrollView();
            if (cell.HasValue) EditorGUILayout.LabelField("row " + cell.Value.y + "  col " + cell.Value.x + "  '" + map.Rows[cell.Value.y][cell.Value.x] + "'");
        }

        Vector2Int? CellAt(Rect area, Vector2 mouse, int wn, int hn)
        {
            int c = Mathf.FloorToInt((mouse.x - area.x) / cellPx), r = Mathf.FloorToInt((mouse.y - area.y) / cellPx);
            if (c < 0 || r < 0 || c >= wn || r >= hn) return null;
            return new Vector2Int(c, r);
        }

        void Paint(int c, int r)
        {
            Set(c, r, brush);
            if (mirror)
            {
                int hn = map.Rows.Count, wn = map.Rows[0].Length;
                char m; if (!Swap.TryGetValue(brush, out m)) m = brush;
                Set(wn - 1 - c, hn - 1 - r, m);
            }
            dirty = true;
        }

        void Set(int c, int r, char ch)
        {
            // a start, zone, flag or goal letter can only be in one place: take the old one away
            if ("12ABF3456".IndexOf(ch) >= 0)
                for (int rr = 0; rr < map.Rows.Count; rr++) map.Rows[rr] = map.Rows[rr].Replace(ch, '.');
            var row = map.Rows[r].ToCharArray();
            row[c] = ch;
            map.Rows[r] = new string(row);
        }

        void NewMap()
        {
            int w = Mathf.Clamp(newW, 10, 200), h = Mathf.Clamp(newH, 10, 200);
            var bp = new BlueprintText { Name = "New Map " + System.DateTime.Now.ToString("HHmm"), Mode = "dyeraid", A = "Orange's home yard", B = "Teal's home yard" };
            for (int r = 0; r < h; r++)
                bp.Rows.Add(r == 0 || r == h - 1 ? new string('X', w) : "X" + new string('.', w - 2) + "X");
            WriteNew(bp);
        }

        void CopyMap()
        {
            var bp = BlueprintText.Parse(map.Write());
            bp.Name = map.Name + " copy";
            WriteNew(bp);
        }

        void WriteNew(BlueprintText bp)
        {
            string file = Folder + "/" + FileName(bp.Name);
            File.WriteAllText(file, bp.Write());
            AssetDatabase.ImportAsset(file);
            Refresh();
            Load(System.Array.IndexOf(files, file));
        }

        static string FileName(string name)
        {
            var s = new string(name.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());
            while (s.Contains("--")) s = s.Replace("--", "-");
            return s.Trim('-') + ".txt";
        }

        void Save()
        {
            if (map == null) return;
            File.WriteAllText(path, map.Write());
            AssetDatabase.ImportAsset(path);
            MapLibrary.Reload();
            dirty = false;
            RunCheck();
        }

        void RunCheck()
        {
            report = BlueprintCompiler.Check(map);
            if (report.Count == 0)
            {
                try
                {
                    BlueprintCompiler.Compile(map);
                    report.Add("No problems. The game can build this map.");
                    report.AddRange(Walks());
                }
                catch (BlueprintProblem p) { report.Add(p.Message); }
            }
            Repaint();
        }

        /// Walking times between the marks, at run speed (squares stepped edge to edge).
        List<string> Walks()
        {
            var o = new List<string>();
            var rows = map.Rows; int hn = rows.Count, wn = rows[0].Length;
            var where = new Dictionary<char, Vector2Int>();
            for (int r = 0; r < hn; r++) for (int c = 0; c < wn; c++) if ("12ABF3456".IndexOf(rows[r][c]) >= 0) where[rows[r][c]] = new Vector2Int(c, r);
            System.Func<char, int[,]> steps = from =>
            {
                var d = new int[hn, wn];
                for (int r = 0; r < hn; r++) for (int c = 0; c < wn; c++) d[r, c] = -1;
                var q = new Queue<Vector2Int>(); var s = where[from]; d[s.y, s.x] = 0; q.Enqueue(s);
                while (q.Count > 0)
                {
                    var p = q.Dequeue();
                    foreach (var k in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
                    {
                        var n = p + k;
                        if (n.x < 0 || n.y < 0 || n.x >= wn || n.y >= hn || d[n.y, n.x] >= 0 || !BlueprintCompiler.IsWalk(rows[n.y][n.x])) continue;
                        d[n.y, n.x] = d[p.y, p.x] + 1; q.Enqueue(n);
                    }
                }
                return d;
            };
            System.Action<char, char, string> line = (a, b, what) =>
            {
                if (!where.ContainsKey(a) || !where.ContainsKey(b)) return;
                var d = steps(a); var t = where[b]; int n = d[t.y, t.x];
                if (n < 0) { o.Add(what + ": no way through"); return; }
                float m = n * BlueprintCompiler.Cell * 0.9f;   // grid steps run a bit longer than real paths
                o.Add(what + ": about " + Mathf.RoundToInt(m) + " m, " + (m / Tuning.RunSpeed).ToString("0") + " s running");
            };
            line('1', '2', "Orange start to Teal start");
            line('1', '3', "Orange start to Orange's laundry");
            line('1', '4', "Orange start to Orange's buckets");
            line('2', '3', "Teal start to Orange's laundry (to defend it)");
            line('2', '4', "Teal start to Orange's buckets (to defend it)");
            line('1', 'A', "Orange start to A");
            line('1', 'B', "Orange start to B");
            line('2', 'A', "Teal start to A");
            line('2', 'B', "Teal start to B");
            line('1', 'F', "Orange start to the flag");
            return o;
        }
    }
}
