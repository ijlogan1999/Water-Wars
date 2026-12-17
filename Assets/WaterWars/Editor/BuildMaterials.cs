// BuildMaterials.cs  (Editor only: this never ships in the game)
// ---------------------------------------------------------------------------
// Why this exists: when Unity builds the game into an .exe, it only packs the
// materials and shaders (the little programs that color things in) that are
// saved somewhere in the project. Our whole game is made in code, so nothing
// was saved, nothing was packed, and the built game drew everything PINK
// (pink is Unity's "I can't find how to draw this" color).
//
// This script saves a few small materials into Assets/WaterWars/Resources:
//   WWSolid  - the plain material every block, kid and toy uses
//   WWWater  - the same, but see-through (flying water, drops, wet patches)
//   WWLine   - for the streams of water
//   WWSky    - the summer sky
//   WWPost   - the camera's final touch (glow, colors, dark corners)
// It does it by itself when the project opens and again right before every
// build, so there is nothing for you to do. If you ever want to redo them:
//   Water Wars > Rebuild Materials   (menu at the top of Unity)
// ---------------------------------------------------------------------------

using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WaterWars.EditorTools
{
    [InitializeOnLoad]
    public class BuildMaterials : IPreprocessBuildWithReport
    {
        const string Folder = "Assets/WaterWars/Resources";

        static BuildMaterials()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                Ensure(false);
            };
        }

        // Unity calls this just before it builds the game.
        public int callbackOrder { get { return 0; } }
        public void OnPreprocessBuild(BuildReport report) { Ensure(false); }

        [MenuItem("Water Wars/Rebuild Materials")]
        static void Rebuild()
        {
            Ensure(true);
            Debug.Log("Water Wars: rebuilt the materials in " + Folder + ".");
        }

        static string PathOf(string name) { return Folder + "/" + name + ".mat"; }

        static void Ensure(bool redo)
        {
            bool made = false;
            Directory.CreateDirectory(Folder);

            if (redo || !File.Exists(PathOf(Shapes.SolidName)))
            {
                var solid = new Material(Shapes.DefaultMaterial());
                Shapes.SetShine(solid, 0.15f);
                Save(solid, Shapes.SolidName);
                made = true;
            }
            if (redo || !File.Exists(PathOf(Shapes.WaterName)))
            {
                var water = new Material(Shapes.DefaultMaterial());
                Shapes.MakeSeeThrough(water);
                Shapes.SetShine(water, 0.9f);
                Save(water, Shapes.WaterName);
                made = true;
            }
            if (redo || !File.Exists(PathOf(Shapes.LineName)))
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader != null) { Save(new Material(shader), Shapes.LineName); made = true; }
            }
            if (redo || !File.Exists(PathOf(GameBootstrap.SkyMaterialName)))
            {
                var shader = Shader.Find("Skybox/Procedural");
                if (shader != null)
                {
                    var sky = new Material(shader);
                    GameBootstrap.SetSky(sky);
                    Save(sky, GameBootstrap.SkyMaterialName);
                    made = true;
                }
            }
            if (redo || !File.Exists(PathOf(PostLook.MaterialName)))
            {
                var shader = Shader.Find(PostLook.ShaderName);
                if (shader != null) { Save(new Material(shader), PostLook.MaterialName); made = true; }
            }
            if (made)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }

        static void Save(Material mat, string name)
        {
            string path = PathOf(name);
            if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mat, path);
        }
    }
}
