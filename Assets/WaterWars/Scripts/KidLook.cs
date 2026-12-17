// KidLook.cs
// ---------------------------------------------------------------------------
// Draws a kid with the Blender model (Resources/Models/Kid.fbx) instead of the
// grey cube, capsule and ball.
//
// The grey parts stay where they are, with their hit zones, so where water hits
// you is exactly as before. Only their look is switched off. The model borrows
// the grey parts' materials, so the wet and dye tint, the shine and the crew
// color all show up on the shirt and jeans without any extra code.
// Legs and arms swing as the kid moves. If the model is missing, the grey kid
// stays.
// ---------------------------------------------------------------------------

using UnityEngine;
using UnityEngine.Rendering;

namespace WaterWars
{
    public class KidLook : MonoBehaviour
    {
        /// Turn the kid model if kids walk backwards.
        public const float KidYaw = 0f;
        const float Height = 1.86f;          // same as the top of the grey kid's head

        Kid kid;
        Renderer greyBody, greyHat;
        Renderer[] mine;
        Transform legL, legR, armL, armR, capPart;
        Quaternion legLRest, legRRest, armLRest, armRRest;
        float phase, swing;
        readonly System.Collections.Generic.List<(Renderer, int)> capSlots = new System.Collections.Generic.List<(Renderer, int)>();
        Material capMat;

        static readonly Color[] Skins =
        {
            new Color(0.96f, 0.8f, 0.66f), new Color(0.87f, 0.68f, 0.52f), new Color(0.72f, 0.52f, 0.38f),
            new Color(0.55f, 0.38f, 0.26f), new Color(0.4f, 0.27f, 0.18f), new Color(0.98f, 0.86f, 0.75f),
        };
        static readonly Color[] Hairs =
        {
            new Color(0.2f, 0.13f, 0.08f), new Color(0.08f, 0.06f, 0.05f), new Color(0.55f, 0.36f, 0.18f),
            new Color(0.85f, 0.7f, 0.4f), new Color(0.6f, 0.22f, 0.1f),
        };

        /// Called from Kid.Create, before the kid's body parts are listed.
        public static KidLook Attach(Kid kid, Renderer legs, Renderer body, Renderer head, Renderer bandana, Renderer hat)
        {
            if (!Tuning.UseModels) return null;
            var prefab = ArtKit.Load("Kid");
            if (prefab == null) return null;

            var go = Instantiate(prefab, kid.Model, false);
            go.name = "Kid Look";
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.Euler(0f, KidYaw, 0f);
            go.transform.localScale = Vector3.one;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            ArtKit.Finish(go);

            Bounds b = ArtKit.LocalBounds(kid.Model, go);
            if (b.size.y < 0.01f) { Destroy(go); return null; }
            go.transform.localScale = Vector3.one * (Height / b.size.y);
            b = ArtKit.LocalBounds(kid.Model, go);
            go.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);

            // Skin and hair differ from kid to kid (same kid, same look, on every computer).
            int seed = Mathf.Abs((kid.BotName ?? "kid").GetHashCode());
            var skin = Shapes.UniqueMat(Skins[seed % Skins.Length]);
            var hair = Shapes.UniqueMat(Hairs[(seed / 7) % Hairs.Length]);

            var look = go.AddComponent<KidLook>();
            look.kid = kid;
            look.greyBody = body;
            look.greyHat = hat;
            look.mine = go.GetComponentsInChildren<Renderer>(true);
            foreach (var r in look.mine)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name;
                    if (n.StartsWith("Shirt")) mats[i] = body.sharedMaterial;      // crew color + wet + dye
                    else if (n.StartsWith("Pants")) mats[i] = legs.sharedMaterial;
                    else if (n.StartsWith("Skin")) mats[i] = skin;
                    else if (n.StartsWith("Hair")) mats[i] = hair;
                    else if (n.StartsWith("Cap")) { mats[i] = hat.sharedMaterial; look.capSlots.Add((r, i)); }
                }
                r.sharedMaterials = mats;
            }

            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                switch (t.name)
                {
                    case "LegL": look.legL = t; break;
                    case "LegR": look.legR = t; break;
                    case "ArmL": look.armL = t; break;
                    case "ArmR": look.armR = t; break;
                    case "Cap": look.capPart = t; break;
                }
            }
            look.legLRest = look.Rest(look.legL);
            look.legRRest = look.Rest(look.legR);
            look.armLRest = look.Rest(look.armL);
            look.armRRest = look.Rest(look.armR);

            legs.enabled = false;
            body.enabled = false;
            head.enabled = false;
            bandana.enabled = false;   // the shirt shows the crew now
            hat.enabled = false;
            return look;
        }

        // ---- The toy in the kid's hand --------------------------------------------
        readonly System.Collections.Generic.Dictionary<ToyDef, GameObject> toys = new System.Collections.Generic.Dictionary<ToyDef, GameObject>();
        ToyDef shownToy;
        Transform toyHolder;

        /// Show `def` in the kid's hands (where the grey toy box was). False if there's no model for it.
        public bool ShowToy(ToyDef def, Transform greyToy)
        {
            if (def == shownToy) return toys.TryGetValue(def, out var cur) && cur != null;
            if (toyHolder == null)
            {
                toyHolder = new GameObject("Toy In Hand").transform;
                toyHolder.SetParent(kid.Model, false);
                toyHolder.localPosition = greyToy != null ? greyToy.localPosition + new Vector3(-0.08f, 0f, 0.05f) : new Vector3(0.22f, 1.15f, 0.4f);
            }
            if (shownToy != null && toys.TryGetValue(shownToy, out var old) && old != null) old.SetActive(false);
            shownToy = def;
            GameObject g;
            if (!toys.TryGetValue(def, out g))
            {
                g = ArtKit.Toy(toyHolder, def, def.ViewLength * 1.3f);
                toys[def] = g;
                if (g != null)
                {
                    kid.AddBodyParts(g);
                    var rs = g.GetComponentsInChildren<Renderer>(true);
                    System.Array.Resize(ref mine, mine.Length + rs.Length);
                    System.Array.Copy(rs, 0, mine, mine.Length - rs.Length, rs.Length);
                    foreach (var r in rs) r.shadowCastingMode = greyBody.shadowCastingMode;
                }
            }
            if (g != null) g.SetActive(true);
            if (greyToy != null)
            {
                var gr = greyToy.GetComponent<Renderer>();
                if (gr != null) gr.enabled = g == null;
            }
            return g != null;
        }

        Quaternion Rest(Transform t)
        {
            return t == null ? Quaternion.identity : Quaternion.Inverse(kid.Model.rotation) * t.rotation;
        }

        void Pose(Transform t, Quaternion rest, float degrees)
        {
            if (t == null) return;
            var m = kid.Model;
            t.rotation = Quaternion.AngleAxis(degrees, m.right) * m.rotation * rest;
        }

        void LateUpdate()
        {
            if (kid == null) return;

            // Your own kid: only its shadow, like the grey parts.
            var shadows = greyBody.shadowCastingMode;
            if (mine.Length > 0 && mine[0].shadowCastingMode != shadows)
                foreach (var r in mine) r.shadowCastingMode = shadows;

            if (capPart != null)
            {
                bool hatOn = greyHat.gameObject.activeSelf;
                if (capPart.gameObject.activeSelf != hatOn) capPart.gameObject.SetActive(hatOn);
            }
            // The hero's color goes on the cap when a hero is picked.
            if (greyHat.sharedMaterial != capMat)
            {
                capMat = greyHat.sharedMaterial;
                foreach (var (r, i) in capSlots)
                {
                    var mats = r.sharedMaterials;
                    mats[i] = capMat;
                    r.sharedMaterials = mats;
                }
            }

            // Walk cycle: legs swing more the faster you go; arms hold the toy up in front.
            float speed = kid.IsOut ? 0f : kid.HorizontalSpeed;
            float target = Mathf.Clamp01(speed / Mathf.Max(0.1f, Tuning.RunSpeed)) * 32f;
            swing = Mathf.MoveTowards(swing, target, 160f * Time.deltaTime);
            phase += speed * Time.deltaTime * 2.2f;
            float s = Mathf.Sin(phase) * swing;
            Pose(legL, legLRest, s);
            Pose(legR, legRRest, -s);
            float bob = Mathf.Sin(phase) * swing * 0.08f;
            Pose(armR, armRRest, -85f + bob);
            Pose(armL, armLRest, -65f - bob);
        }
    }
}
