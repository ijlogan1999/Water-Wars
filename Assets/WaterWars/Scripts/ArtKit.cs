// ArtKit.cs
// ---------------------------------------------------------------------------
// Puts the Blender models (Assets/WaterWars/Resources/Models, made by the
// scripts in Tools/blender) over the grey boxes.
//
// The grey boxes stay exactly where they were, with their colliders, so walls
// you hide behind, bot paths and online play don't change at all. Only their
// look is switched off and the model is drawn in their place. If a model is
// missing, the grey box simply stays visible.
//
// Turn the models off (back to grey boxes) with Tuning.UseModels = false.
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public static class ArtKit
    {
        /// Blender models face -Y; Unity's FBX import turns that into +Z. Our grey boxes put
        /// their front on -Z, so models are turned half way round. (If every house in the game
        /// faces backwards, set this to 0.)
        public const float ModelYaw = 180f;

        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static List<string> houseNames;

        public static GameObject Load(string name)
        {
            GameObject g;
            if (cache.TryGetValue(name, out g)) return g;
            g = Resources.Load<GameObject>("Models/" + name);
            cache[name] = g;
            return g;
        }

        /// Put a model inside `pivot`, sized to fill the box `size` that stands on `bottomCenter`
        /// (in the pivot's own space, front on -Z). keepHeight: don't stretch it up or down.
        /// Hides the grey boxes among the pivot's children (from firstChild on). Returns null (and leaves the
        /// grey box showing) if there's no such model.
        public static GameObject Dress(Transform pivot, string model, Vector3 bottomCenter, Vector3 size, bool keepHeight = false, float yaw = 0f, int firstChild = 0)
        {
            if (!Tuning.UseModels) return null;
            var prefab = Load(model);
            if (prefab == null) return null;
            // the grey boxes to hide: the pivot's children from firstChild on (the ones just built)
            var grey = new List<Renderer>();
            for (int i = firstChild; i < pivot.childCount; i++) grey.AddRange(pivot.GetChild(i).GetComponentsInChildren<Renderer>());
            var go = Object.Instantiate(prefab, pivot, false);
            go.name = model;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, ModelYaw + yaw, 0f);
            go.transform.localScale = Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);   // the grey boxes do the colliding
            Finish(go);

            // How big is it, measured in the pivot's space?
            Bounds b = LocalBounds(pivot, go);
            if (b.size.x < 0.01f || b.size.z < 0.01f) return go;
            float sx = size.x / b.size.x, sz = size.z / b.size.z;
            float sy = keepHeight ? 1f : size.y / Mathf.Max(0.01f, b.size.y);
            // Scale along the pivot's own axes (the model is turned, so swap if it's a quarter turn).
            bool quarter = Mathf.Abs(Mathf.DeltaAngle(ModelYaw + yaw, 90f)) < 1f || Mathf.Abs(Mathf.DeltaAngle(ModelYaw + yaw, 270f)) < 1f;
            go.transform.localScale = quarter ? new Vector3(sz, sy, sx) : new Vector3(sx, sy, sz);
            b = LocalBounds(pivot, go);
            go.transform.localPosition += bottomCenter - new Vector3(b.center.x, b.min.y, b.center.z);

            foreach (var r in grey) if (r != null) r.enabled = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go;
        }

        // ---- Materials: matte walls and grass, shiny glass, water and plastic --------
        static readonly Dictionary<Material, Material> finished = new Dictionary<Material, Material>();

        /// How shiny a model's material should be, by its name (set in the Blender scripts).
        static float ShineFor(string n)
        {
            if (n.StartsWith("Glass") || n.StartsWith("Window") || n.StartsWith("Tank") || n.StartsWith("Water")) return 0.85f;
            if (n.StartsWith("Paint") || n.StartsWith("Main") || n.StartsWith("Gem") || n.StartsWith("Soda")
                || n.StartsWith("Accent") || n.StartsWith("Trim") || n.StartsWith("Cab") || n.StartsWith("Bumper")) return 0.6f;
            return 0.08f;   // wood, siding, roofs, leaves, cloth: matte
        }

        /// Swap the model's imported materials for ones with the right shine (shared between copies).
        public static void Finish(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    Material f;
                    if (!finished.TryGetValue(m, out f) || f == null)
                    {
                        f = new Material(m) { name = m.name };
                        Shapes.SetShine(f, ShineFor(m.name));
                        if (f.HasProperty("_Metallic")) f.SetFloat("_Metallic", 0f);
                        finished[m] = f;
                    }
                    mats[i] = f;
                }
                r.sharedMaterials = mats;
            }
        }

        /// Give every material whose name starts with `slot` (e.g. "Siding") this color.
        public static void Tint(GameObject model, string slot, Color color)
        {
            if (model == null) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.StartsWith(slot))
                    {
                        mats[i] = TintedMat(mats[i], color);
                        changed = true;
                    }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static readonly Dictionary<(Material, Color), Material> tinted = new Dictionary<(Material, Color), Material>();
        static Material TintedMat(Material m, Color c)
        {
            Material t;
            if (tinted.TryGetValue((m, c), out t) && t != null) return t;
            t = new Material(m) { color = c };
            if (t.HasProperty("_BaseColor")) t.SetColor("_BaseColor", c);
            tinted[(m, c)] = t;
            return t;
        }

        internal static Bounds LocalBounds(Transform space, GameObject go)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = space.InverseTransformPoint(mf.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }


        // ---- Water toys ------------------------------------------------------------
        /// Turn the toy models if they point backwards in your hands.
        public const float ToyYaw = 0f;

        /// "Pump-Action Soaker" -> "Toy_PumpActionSoaker". Mk 2, Mk 3... and (jet)/(mist) share a model.
        public static string ToyModelName(ToyDef def)
        {
            string n = System.Text.RegularExpressions.Regex.Replace(def.Name, @"\(.*?\)|\bMk \d+", "");
            var sb = new System.Text.StringBuilder("Toy_");
            foreach (char c in n) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        /// A toy model under `parent`, grip at the parent's origin, barrel along +Z, about `length` long,
        /// in the toy's color. Null if there's no model for it.
        public static GameObject Toy(Transform parent, ToyDef def, float length)
        {
            if (!Tuning.UseModels) return null;
            var prefab = Load(ToyModelName(def));
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = def.Name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, ToyYaw, 0f);
            go.transform.localScale = Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
            Finish(go);
            Bounds b = LocalBounds(parent, go);
            float longest = Mathf.Max(b.size.z, Mathf.Max(b.size.x, b.size.y));
            if (longest > 0.01f) go.transform.localScale = Vector3.one * (Mathf.Max(0.12f, length) / longest);
            var col = def.ViewColor; col.a = 1f;
            Tint(go, "Main", col);
            return go;
        }

        // ---- The rest of the map, after it's built: swap grey boxes by their names --------
        /// Walks the finished map and puts a model over every grey box it knows by name.
        public static void DressMap(Transform root)
        {
            if (!Tuning.UseModels) return;
            var all = root.GetComponentsInChildren<Transform>(true);
            int n = 0;
            foreach (var t in all)
            {
                if (t == null) continue;
                n++;
                switch (t.name)
                {
                    case "Car": Vehicle(t, "Car_Sedan", "Car Body", null); break;
                    case "Van": Vehicle(t, "Van", "Van Body", null); break;
                    case "Truck": Vehicle(t, "Truck_Box", "Truck Body", "Truck Cab"); break;
                    case "School Bus": Vehicle(t, "Bus", null, null); break;
                    case "RV": Vehicle(t, "RV", null, null); break;
                    case "Dumpster": Thing(t, "Dumpster", 0f, false); break;
                    case "Shed": Thing(t, "Shed", 0f, false); break;
                    case "Shut Garage": Thing(t, "Garage_Shut", 0f, false); break;
                    case "Crates": Thing(t, "Crates", n * 37f % 360f, false); break;
                    case "Logs": Thing(t, "Logs", 0f, false); break;
                    case "Hedge Block": case "Brush": Thing(t, "Hedge_Segment", 0f, true); break;
                    case "Tall Hedge": case "Hedge": Tile(t, "Hedge_Segment", 2f); break;
                    case "Tall Fence": case "Fence": case "Board Fence": Tile(t, "Fence_Segment", 2.4f); break;
                    case "Tree Leaves": Tree(t, n); break;
                    case "Bush": BushBall(t); break;
                }
            }
        }

        /// A pivot holding grey boxes (front +Z for vehicles): dress it with a vehicle model.
        static void Vehicle(Transform t, string model, string paintFrom, string cabFrom)
        {
            if (t.GetComponent<Renderer>() != null) return;   // a single box, not a vehicle pivot
            Color paint = ColorOf(t, paintFrom), cab = ColorOf(t, cabFrom);
            Bounds b = GreyBounds(t);
            var go = Dress(t, model, new Vector3(b.center.x, 0f, b.center.z), b.size, false, 180f);
            if (go == null) return;
            if (paintFrom != null) Tint(go, "Paint", paint);
            if (cabFrom != null) Tint(go, "Cab", cab);
        }

        /// A pivot (or a single box) that is one thing: fill its box with the model.
        /// Long things lie along Z in the model; turned a quarter if the box is longer along X.
        static void Thing(Transform t, string model, float yaw, bool alongLongSide)
        {
            if (t.GetComponent<Renderer>() != null && t.childCount == 0)
            {
                var holder = Holder(t);
                Vector3 size = t.localScale;
                if (alongLongSide && size.x > size.z) yaw += 90f;
                if (Dress(holder, model, new Vector3(0f, -size.y * 0.5f, 0f), size, false, yaw, holder.childCount) != null)
                    t.GetComponent<Renderer>().enabled = false;
                return;
            }
            Bounds b = GreyBounds(t);
            if (alongLongSide && b.size.x > b.size.z) yaw += 90f;
            Dress(t, model, new Vector3(b.center.x, b.min.y, b.center.z), b.size, false, yaw);
        }

        /// A long box (a fence or hedge, length along its Z): a row of model pieces.
        static void Tile(Transform t, string model, float piece)
        {
            var r = t.GetComponent<Renderer>();
            if (r == null || Load(model) == null) return;
            Vector3 size = t.localScale;
            int count = Mathf.Max(1, Mathf.RoundToInt(size.z / piece));
            float each = size.z / count;
            var holder = Holder(t);
            for (int i = 0; i < count; i++)
            {
                var seg = new GameObject(model).transform;
                seg.SetParent(holder, false);
                seg.localPosition = new Vector3(0f, -size.y * 0.5f, -size.z * 0.5f + each * (i + 0.5f));
                Dress(seg, model, Vector3.zero, new Vector3(size.x, size.y, each), false, 0f, seg.childCount);
            }
            r.enabled = false;
        }

        static void Tree(Transform leaves, int n)
        {
            var r = leaves.GetComponent<Renderer>();
            if (r == null) return;
            float d = leaves.localScale.x;                        // the ball's size
            float top = leaves.position.y + d * 0.5f;
            Vector3 ground = new Vector3(leaves.position.x, 0f, leaves.position.z);
            string model = n % 5 == 0 ? "Tree_Pine" : n % 2 == 0 ? "Tree_Round" : "Tree_Round2";
            var holder = new GameObject("Tree").transform;
            holder.SetParent(leaves.parent, true);
            holder.position = ground;
            holder.rotation = Quaternion.Euler(0f, n * 47f % 360f, 0f);
            if (Dress(holder, model, Vector3.zero, new Vector3(d * 1.1f, top, d * 1.1f), false, 0f, 0) == null) return;
            r.enabled = false;
            // and the grey trunk under it
            if (leaves.parent != null)
                foreach (Transform s in leaves.parent)
                    if (s.name == "Tree Trunk" && Vector2.Distance(new Vector2(s.position.x, s.position.z), new Vector2(ground.x, ground.z)) < 1.2f)
                    {
                        var tr = s.GetComponent<Renderer>(); if (tr != null) tr.enabled = false;
                    }
        }

        static void BushBall(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            if (r == null) return;
            float d = t.localScale.x;
            var holder = Holder(t);
            holder.localScale = Vector3.one;
            if (Dress(holder, "Bush", new Vector3(0f, -d * 0.45f, 0f), new Vector3(d, d * 0.9f, d), false, 0f, 0) != null) r.enabled = false;
        }

        /// An empty object standing exactly where a box is (same spot and turn, no stretch).
        static Transform Holder(Transform box)
        {
            var h = new GameObject(box.name + " Look").transform;
            h.SetParent(box.parent, false);
            h.position = box.position;
            h.rotation = box.rotation;
            return h;
        }

        static Color ColorOf(Transform t, string child)
        {
            if (child == null) return Color.white;
            var c = t.Find(child);
            var r = c != null ? c.GetComponent<Renderer>() : null;
            return r != null && r.sharedMaterial != null ? r.sharedMaterial.color : Color.white;
        }

        /// Where the grey boxes in a pivot are, in the pivot's own space.
        static Bounds GreyBounds(Transform t)
        {
            bool any = false; var b = new Bounds();
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = t.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        // ---- Houses -----------------------------------------------------------------
        /// The house model made for this footprint (width x depth, meters), or the closest one.
        public static string HouseFor(float width, float depth, bool twoStorey)
        {
            int s = twoStorey ? 2 : 1;
            string exact = "House_" + Mathf.RoundToInt(width) + "x" + Mathf.RoundToInt(depth) + "_" + s;
            if (Load(exact) != null) return exact;
            if (houseNames == null)
            {
                houseNames = new List<string>();
                foreach (var g in Resources.LoadAll<GameObject>("Models"))
                    if (g.name.StartsWith("House_")) houseNames.Add(g.name);
            }
            // Closest shape: same number of storeys, nearest width and depth (and the same long side).
            string best = null; float bestScore = float.MaxValue;
            foreach (var n in houseNames)
            {
                var parts = n.Substring(6).Split('_');
                var wd = parts[0].Split('x');
                if (parts[1] != s.ToString()) continue;
                float w = float.Parse(wd[0]), d = float.Parse(wd[1]);
                if ((w >= d) != (width >= depth)) continue;
                float score = Mathf.Abs(Mathf.Log(w / width)) + Mathf.Abs(Mathf.Log(d / depth));
                if (score < bestScore) { bestScore = score; best = n; }
            }
            return best;
        }
    }
}
