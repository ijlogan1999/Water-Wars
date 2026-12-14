// Shapes.cs
// ---------------------------------------------------------------------------
// Little helpers for making grey-box shapes (boxes, balls, ramps) in code and
// giving them simple colors. Grey-boxing means building a level out of plain
// blocks first, to test how it plays before anyone makes real art. When Ian's
// Blender models are ready, they replace these blocks.
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    public static class Shapes
    {
        // Unity's "Ignore Raycast" layer is built in (number 2). Kids' movement
        // capsules live on it so water shots pass through them and hit the
        // head/body/legs zones inside instead.
        public const int IgnoreRaycastLayer = 2;

        // Unity's "Water" layer is built in too (number 4). A pond or creek on a map is an
        // invisible wall on this layer: kids cannot wade in, but shots and eyes go across.
        public const int WaterLayer = 4;

        /// Layers that water shots and line-of-sight checks can hit (everything except
        /// Ignore Raycast and the ponds' invisible edges).
        public static int ShotMask { get { return ~((1 << IgnoreRaycastLayer) | (1 << WaterLayer)); } }

        /// Layers a walking kid bumps into (everything except other kids' movement capsules).
        public static int WalkMask { get { return ~(1 << IgnoreRaycastLayer); } }

        static Material baseMaterial;
        static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();

        /// A plain colored material. We copy Unity's default material (the one
        /// every new cube gets) so this works in any build without extra setup.
        public static Material Mat(Color color)
        {
            Material m;
            if (cache.TryGetValue(color, out m) && m != null) return m;
            if (baseMaterial == null)
            {
                // A built game (.exe) only contains materials that are saved in the project,
                // so we use the ones in Assets/WaterWars/Resources (made automatically by
                // Editor/BuildMaterials.cs). Without them a built game draws everything pink.
                baseMaterial = Resources.Load<Material>(SolidName);
                if (baseMaterial == null) baseMaterial = DefaultMaterial();
            }
            m = new Material(baseMaterial);
            m.color = color;
            SetShine(m, 0.15f);
            cache[color] = m;
            return m;
        }

        // Names of the saved materials in Assets/WaterWars/Resources.
        public const string SolidName = "WWSolid", WaterName = "WWWater", LineName = "WWLine";

        /// The material Unity gives every new cube.
        public static Material DefaultMaterial()
        {
            var temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mat = temp.GetComponent<Renderer>().sharedMaterial;
            Object.DestroyImmediate(temp);
            return mat;
        }

        /// How shiny a material is: 0 = chalk, 1 = mirror.
        public static void SetShine(Material m, float shine)
        {
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", shine);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", shine);
        }

        /// Switch a material to its see-through ("Transparent") setting.
        public static void MakeSeeThrough(Material m)
        {
            if (m.HasProperty("_Mode") && m.HasProperty("_SrcBlend") && m.HasProperty("_ZWrite"))
            {
                // Unity's Standard material.
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                m.renderQueue = 3000;
            }
            else if (m.HasProperty("_Surface") && m.HasProperty("_SrcBlend") && m.HasProperty("_ZWrite"))
            {
                // The "Lit" material of Unity's newer Universal Render Pipeline.
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = 3000;
            }
        }

        /// A unique (not shared) material, for things whose color changes, like kids getting wetter.
        public static Material UniqueMat(Color color)
        {
            var m = new Material(Mat(color));
            m.color = color;
            return m;
        }

        /// A solid box you can stand on and hide behind.
        public static GameObject Box(string name, Vector3 center, Vector3 size, Color color, Transform parent, bool solid = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            if (!solid) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// A box whose bottom sits on the given point (easier for walls and houses).
        public static GameObject BoxOnGround(string name, Vector3 bottomCenter, Vector3 size, Color color, Transform parent, bool solid = true)
        {
            return Box(name, bottomCenter + Vector3.up * size.y * 0.5f, size, color, parent, solid);
        }

        /// A sloped plank from one point up to another (used for treehouse ramps).
        public static GameObject Ramp(string name, Vector3 bottom, Vector3 top, float width, Color color, Transform parent)
        {
            var dir = top - bottom;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = (bottom + top) * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            go.transform.localScale = new Vector3(width, 0.25f, dir.magnitude);
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            return go;
        }

        /// A ball with no collider (for decoration and effects).
        public static GameObject Ball(string name, Vector3 center, float diameter, Color color, Transform parent)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.localScale = Vector3.one * diameter;
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        // ---- Water looks ---------------------------------------------------
        static Mesh ballMesh, discMesh;
        static readonly Dictionary<Color, Material> waterCache = new Dictionary<Color, Material>();
        static Material lineMaterial;

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            return mesh;
        }

        /// A shiny, see-through material for water. The color's last number (alpha) is how
        /// see-through it is: 1 = solid, 0 = invisible. If this Unity setup can't do
        /// see-through, the water is simply drawn solid instead.
        public static Material WaterMat(Color color)
        {
            Material m;
            if (waterCache.TryGetValue(color, out m) && m != null) return m;
            var saved = Resources.Load<Material>(WaterName);   // already see-through (see Mat above)
            if (saved != null) m = new Material(saved);
            else
            {
                m = new Material(Mat(new Color(color.r, color.g, color.b, 1f)));
                MakeSeeThrough(m);
            }
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            SetShine(m, 0.9f);
            waterCache[color] = m;
            return m;
        }

        /// The material for drawn lines of water (streams). It can fade along its length.
        public static Material LineMat()
        {
            if (lineMaterial != null) return lineMaterial;
            var saved = Resources.Load<Material>(LineName);
            var shader = saved != null ? saved.shader : Shader.Find("Sprites/Default");
            lineMaterial = shader != null ? new Material(shader) : new Material(Mat(Color.white));
            return lineMaterial;
        }

        /// A ball with no collider, made the cheap way (for lots of little drops).
        public static GameObject Blob(string name, Vector3 center, float diameter, Material material)
        {
            if (ballMesh == null) ballMesh = PrimitiveMesh(PrimitiveType.Sphere);
            return Decoration(name, ballMesh, center, Vector3.one * diameter, material);
        }

        /// A flat round patch with no collider (wet spots).
        public static GameObject Disc(string name, Vector3 center, Material material)
        {
            if (discMesh == null) discMesh = PrimitiveMesh(PrimitiveType.Cylinder);
            return Decoration(name, discMesh, center, Vector3.one, material);
        }

        static GameObject Decoration(string name, Mesh mesh, Vector3 center, Vector3 scale, Material material)
        {
            var go = new GameObject(name);
            go.transform.position = center;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// Destroys an object's collider right away (used for purely visual pieces).
        public static void RemoveCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) Object.DestroyImmediate(c);
        }
    }
}
