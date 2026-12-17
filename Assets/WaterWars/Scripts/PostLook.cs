// PostLook.cs
// ---------------------------------------------------------------------------
// The camera's final touch, drawn over the whole picture each frame:
//   - a soft glow on bright things (sun on wet clothes, white walls, water)
//   - a gentle film curve, a bit more color and contrast, warm lights and
//     slightly cool shadows (a late summer afternoon)
//   - darker corners, to pull your eye to the middle
// All the knobs are in Tuning.cs under "Looks". Tuning.UsePostLook = false
// turns it off. If the computer can't run it, it switches itself off.
// ---------------------------------------------------------------------------

using UnityEngine;

namespace WaterWars
{
    [RequireComponent(typeof(Camera))]
    public class PostLook : MonoBehaviour
    {
        public const string MaterialName = "WWPost";   // saved by Editor/BuildMaterials.cs
        public const string ShaderName = "Hidden/WaterWars/Post";

        Material mat;

        void Start()
        {
            var saved = Resources.Load<Material>(MaterialName);
            Shader shader = saved != null ? saved.shader : Shader.Find(ShaderName);
            if (!Tuning.UsePostLook || shader == null || !shader.isSupported) { enabled = false; return; }
            mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            GetComponent<Camera>().allowHDR = true;   // so the sun on white walls can glow
        }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null) { Graphics.Blit(src, dst); return; }
            mat.SetFloat("_Threshold", Tuning.GlowThreshold);
            mat.SetFloat("_GlowStrength", Tuning.GlowStrength);
            mat.SetFloat("_Exposure", Tuning.Exposure);
            mat.SetFloat("_Contrast", Tuning.Contrast);
            mat.SetFloat("_Saturation", Tuning.Saturation);
            mat.SetFloat("_Vignette", Tuning.Vignette);
            mat.SetColor("_Tint", Tuning.LightTint);
            mat.SetColor("_ShadowTint", Tuning.ShadowTint);

            // Glow: bright parts at 1/4 size, blurred down and back up.
            var fmt = src.format;
            int w = Mathf.Max(1, src.width / 4), h = Mathf.Max(1, src.height / 4);
            var a = RenderTexture.GetTemporary(w, h, 0, fmt);
            Graphics.Blit(src, a, mat, 0);
            var b = RenderTexture.GetTemporary(w / 2, h / 2, 0, fmt);
            Graphics.Blit(a, b, mat, 1);
            var c = RenderTexture.GetTemporary(w / 4, h / 4, 0, fmt);
            Graphics.Blit(b, c, mat, 1);
            Graphics.Blit(c, b, mat, 1);
            Graphics.Blit(b, a, mat, 1);
            mat.SetTexture("_GlowTex", a);
            Graphics.Blit(src, dst, mat, 2);
            RenderTexture.ReleaseTemporary(a);
            RenderTexture.ReleaseTemporary(b);
            RenderTexture.ReleaseTemporary(c);
        }

        void OnDestroy() { if (mat != null) Destroy(mat); }
    }
}
