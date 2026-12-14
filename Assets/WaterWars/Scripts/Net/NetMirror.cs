// NetMirror.cs
// ---------------------------------------------------------------------------
// Heroes put things into the world: the butler, the box fan, the Toy Wall,
// stink clouds, footprints, Max the dog... On the host those are real objects
// with real rules. A computer that joined a game only needs to SEE them.
//
// So instead of teaching every gadget about the network, the host looks at all
// the simple shapes the gadgets are made of (boxes, balls, cylinders) a few
// times a second and tells the joiners: "shape 12 is a brown box, here, this
// big". Joiners build the same shapes and move them when the host says so.
// New gadgets added later show up online without any extra work.
// ---------------------------------------------------------------------------

using System.Collections.Generic;
using UnityEngine;

namespace WaterWars
{
    /// Put on a shape that only one crew should see (the Boy Scout's footprints).
    public class TeamOnly : MonoBehaviour
    {
        public Team Team;
    }

    public static class NetMirror
    {
        const int OpEnd = 0, OpShape = 1, OpRemove = 2;

        // =====================================================================
        // HOST: notice what changed and write it down
        // =====================================================================
        class Sent
        {
            public int Id;
            public bool Seen, Resend;
            public int ParentKid, Kind, Flags;
            public Vector3 Position, Scale;
            public Quaternion Rotation;
            public Color Color;
        }

        static readonly Dictionary<Renderer, Sent> sent = new Dictionary<Renderer, Sent>();
        static readonly List<Renderer> gone = new List<Renderer>();
        static readonly List<Renderer> found = new List<Renderer>();
        static int nextId = 1;

        /// Start from nothing (when you begin hosting).
        public static void HostReset()
        {
            sent.Clear();
            nextId = 1;
        }

        /// Send every shape again, with the same numbers (when a friend joins and needs to see them all).
        public static void HostResend()
        {
            foreach (var s in sent.Values) s.Resend = true;
        }

        /// Writes every shape that is new, moved or gone since last time. Returns false if nothing changed.
        public static bool HostWrite(NetWriter w, RoundManager rm)
        {
            bool any = false;
            foreach (var s in sent.Values) s.Seen = false;

            // Everything the hero kits built this round.
            var root = HeroWorld.ExistingRoot;
            if (root != null)
            {
                found.Clear();
                root.GetComponentsInChildren(false, found);
                foreach (var r in found) any |= HostCheck(w, r, -1, null);
            }
            // Extras stuck onto a kid (Lil' Timmy riding Max).
            for (int i = 0; i < rm.Kids.Count; i++)
            {
                var kid = rm.Kids[i];
                found.Clear();
                kid.Model.GetComponentsInChildren(false, found);
                foreach (var r in found)
                {
                    if (kid.IsBodyPart(r) || r.transform.IsChildOf(kid.BackSlot)) continue;
                    any |= HostCheck(w, r, i, kid.Model);
                }
            }

            gone.Clear();
            foreach (var pair in sent) if (!pair.Value.Seen) gone.Add(pair.Key);
            foreach (var r in gone)
            {
                w.Byte(OpRemove);
                w.UShort(sent[r].Id);
                sent.Remove(r);
                any = true;
            }
            w.Byte(OpEnd);
            return any;
        }

        static bool HostCheck(NetWriter w, Renderer r, int parentKid, Transform parent)
        {
            if (!(r is MeshRenderer)) return false;
            var t = r.transform;
            Vector3 pos = t.position, scale = t.lossyScale;
            Quaternion rot = t.rotation;
            if (parent != null)
            {
                // Riding on a kid: say where it is compared with the kid, so it moves with them.
                pos = parent.InverseTransformPoint(pos);
                rot = Quaternion.Inverse(parent.rotation) * rot;
                Vector3 ps = parent.lossyScale;
                scale = new Vector3(scale.x / Mathf.Max(0.01f, ps.x), scale.y / Mathf.Max(0.01f, ps.y), scale.z / Mathf.Max(0.01f, ps.z));
            }
            var col = r.GetComponent<Collider>();
            var only = r.GetComponent<TeamOnly>();
            int flags = (col != null && col.enabled && !col.isTrigger ? 1 : 0) |
                        (only != null ? (only.Team == Team.Orange ? 2 : 4) : 0) |
                        (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off ? 8 : 0);
            int kind = KindOf(r);
            Color color = r.sharedMaterial != null ? r.sharedMaterial.color : Color.white;

            Sent s;
            bool isNew = !sent.TryGetValue(r, out s);
            if (isNew)
            {
                s = new Sent { Id = nextId++ };
                if (nextId > 60000) nextId = 1;
                sent[r] = s;
            }
            s.Seen = true;
            if (!isNew && !s.Resend && s.ParentKid == parentKid && s.Kind == kind && s.Flags == flags && s.Color == color &&
                (s.Position - pos).sqrMagnitude < 0.00003f && (s.Scale - scale).sqrMagnitude < 0.00003f &&
                Quaternion.Angle(s.Rotation, rot) < 0.5f)
                return false;

            s.Resend = false;
            s.ParentKid = parentKid; s.Kind = kind; s.Flags = flags; s.Color = color;
            s.Position = pos; s.Scale = scale; s.Rotation = rot;
            w.Byte(OpShape);
            w.UShort(s.Id);
            w.SByte(parentKid);
            w.Byte(kind);
            w.Byte(flags);
            w.Vec(pos);
            w.Rotation(rot);
            w.Vec(scale);
            w.Color(color);
            return true;
        }

        /// Which of Unity's simple shapes this is: 0 box, 1 ball, 2 capsule, 3 cylinder.
        static int KindOf(Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>();
            string name = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : "";
            if (name.StartsWith("Sphere")) return 1;
            if (name.StartsWith("Capsule")) return 2;
            if (name.StartsWith("Cylinder")) return 3;
            return 0;
        }

        // =====================================================================
        // JOINER: build and move the same shapes
        // =====================================================================
        class Shape
        {
            public GameObject Go;
            public Renderer Renderer;
            public int Kind, ParentKid, Flags;
            public Vector3 Target;
            public Quaternion TargetRotation;
            public float Speed, TurnSpeed;
        }

        static readonly Dictionary<int, Shape> shapes = new Dictionary<int, Shape>();
        static Transform clientRoot;

        public static void ClientClear()
        {
            if (clientRoot != null) Object.Destroy(clientRoot.gameObject);
            clientRoot = null;
            shapes.Clear();
        }

        public static void ClientRead(NetReader r, RoundManager rm)
        {
            while (!r.Bad)
            {
                int op = r.Byte();
                if (op == OpEnd) return;
                int id = r.UShort();
                Shape s;
                shapes.TryGetValue(id, out s);
                if (op == OpRemove)
                {
                    if (s != null) { if (s.Go != null) Object.Destroy(s.Go); shapes.Remove(id); }
                    continue;
                }
                if (op != OpShape) return;
                int parentKid = r.SByte(), kind = r.Byte(), flags = r.Byte();
                Vector3 pos = r.Vec();
                Quaternion rot = r.Rotation();
                Vector3 scale = r.Vec();
                Color color = r.Color();
                if (r.Bad) return;

                Transform parent = rm != null && parentKid >= 0 && parentKid < rm.Kids.Count ? rm.Kids[parentKid].Model : null;
                bool fresh = s == null || s.Go == null || s.Kind != kind || s.ParentKid != parentKid || ((s.Flags ^ flags) & 1) != 0;
                if (fresh)
                {
                    if (s != null && s.Go != null) Object.Destroy(s.Go);
                    if (clientRoot == null) clientRoot = new GameObject("Hero Stuff (from the host)").transform;
                    var type = kind == 1 ? PrimitiveType.Sphere : kind == 2 ? PrimitiveType.Capsule : kind == 3 ? PrimitiveType.Cylinder : PrimitiveType.Cube;
                    var go = GameObject.CreatePrimitive(type);
                    go.name = "Hero Thing";
                    if ((flags & 1) == 0) Shapes.RemoveCollider(go);   // not solid: you can walk and shoot through it
                    go.transform.SetParent(parent != null ? parent : clientRoot, false);
                    s = new Shape { Go = go, Renderer = go.GetComponent<Renderer>(), Kind = kind, ParentKid = parentKid };
                    shapes[id] = s;
                }
                s.Flags = flags;
                s.Renderer.sharedMaterial = Shapes.Mat(color);
                s.Renderer.shadowCastingMode = (flags & 8) != 0 ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                s.Go.transform.localScale = scale;
                var t = s.Go.transform;
                if (parent != null) { t.localPosition = pos; t.localRotation = rot; s.Speed = 0f; }
                else if (fresh) { t.position = pos; t.rotation = rot; s.Speed = 0f; }
                else
                {
                    // Glide to the new spot over the time until the next update.
                    s.Speed = Vector3.Distance(t.position, pos) * NetGame.SendRate;
                    s.TurnSpeed = Quaternion.Angle(t.rotation, rot) * NetGame.SendRate;
                }
                s.Target = pos;
                s.TargetRotation = rot;
            }
        }

        /// Every frame on a joiner: glide the shapes, and hide the ones meant for the other crew.
        public static void ClientUpdate(RoundManager rm)
        {
            foreach (var s in shapes.Values)
            {
                if (s.Go == null) continue;
                if ((s.Flags & 6) != 0)
                {
                    Team team = (s.Flags & 2) != 0 ? Team.Orange : Team.Teal;
                    s.Renderer.enabled = rm != null && rm.Player != null && rm.Player.Team == team;
                }
                if (s.ParentKid >= 0 || s.Speed <= 0f && s.TurnSpeed <= 0f) continue;
                var t = s.Go.transform;
                t.position = Vector3.MoveTowards(t.position, s.Target, s.Speed * Time.deltaTime);
                t.rotation = Quaternion.RotateTowards(t.rotation, s.TargetRotation, s.TurnSpeed * Time.deltaTime);
            }
        }
    }
}
