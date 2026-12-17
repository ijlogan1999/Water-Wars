// GameBootstrap.cs
// ---------------------------------------------------------------------------
// The starting point. When you press Play, this builds the whole game in code:
// the golden-hour sunlight, the grey-box map, the 10 kids, the referee
// (RoundManager) and the on-screen HUD.
//
// Building everything in code (instead of placing objects by hand in the
// editor) keeps the prototype in a few readable files and means nothing can
// get "unhooked" in the editor. As real art arrives, pieces will move into
// normal Unity scenes and prefabs.
//
// Playing online (see the Net folder): the host builds the game exactly like
// this. A computer that joins a friend's game throws this world away and builds
// the host's map instead (BuildClientWorld).
//
// The scene "Assets/Scenes/Prototype.unity" holds one object with this script.
// If you press Play in an empty scene instead, it still starts by itself.
// ---------------------------------------------------------------------------

using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WaterWars
{
    public class GameBootstrap : MonoBehaviour
    {
        static GameBootstrap instance;
        Transform world;
        Transform mapRoot;

        // Safety net: if you press Play in an empty, unsaved scene, start the game anyway.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStartInEmptyScene()
        {
            if (FindAnyObjectByTypeCompat() != null) return;
            if (!string.IsNullOrEmpty(SceneManager.GetActiveScene().path)) return; // a real saved scene: leave it alone
            new GameObject("Water Wars").AddComponent<GameBootstrap>();
        }

        static GameBootstrap FindAnyObjectByTypeCompat()
        {
#if UNITY_2023_1_OR_NEWER
            return FindAnyObjectByType<GameBootstrap>();
#else
            return FindObjectOfType<GameBootstrap>();
#endif
        }

        void Start()
        {
            instance = this;
            Application.targetFrameRate = 144;
            // Keep running when you click on another window. Online, a host who alt-tabs must not
            // freeze the game for everyone (and it lets you test with two copies on one PC).
            Application.runInBackground = true;
            QualitySettings.shadowDistance = 90f;
            StartCoroutine(BuildGame());
        }

        /// Throw everything away and start a new match (used by "Play again").
        /// Online, only the host can do this; everyone who joined follows along.
        public static void Restart()
        {
            if (instance == null || Net.IsClient) return;
            instance.StartCoroutine(instance.Rebuild());
        }

        /// ONLINE, on a computer that joined a game: throw away our own world and build the
        /// host's map, with ten empty kids that will copy what the host's kids do.
        public static void BuildClientWorld(int mapIndex, string[] names, Team[] teams)
        {
            var b = instance;
            if (b == null) return;
            b.StopAllCoroutines();
            if (b.world != null) { b.world.gameObject.SetActive(false); Destroy(b.world.gameObject); }
            Kid.All.Clear();
            HeroWorld.Clear();

            b.world = new GameObject("World (a friend's game)").transform;
            SetUpLighting(b.world);
            b.mapRoot = new GameObject("Neighborhood").transform;
            b.mapRoot.SetParent(b.world, false);
            MapBuilder.ForceMap = mapIndex;
            var map = MapBuilder.Build(b.mapRoot);
            MapBuilder.ForceMap = -1;

            var rmGo = new GameObject("Round Manager");
            rmGo.transform.SetParent(b.world, false);
            var rm = rmGo.AddComponent<RoundManager>();
            rm.SetupClient(map, b.world, names, teams);
            rmGo.AddComponent<Hud>();
        }

        /// ONLINE, joiner: the host switched to another map between rounds.
        public static MapData RegenerateMap(int mapIndex)
        {
            MapBuilder.ForceMap = mapIndex;
            var map = RegenerateMap();
            MapBuilder.ForceMap = -1;
            return map;
        }

        /// Throw away the map and build a different one
        /// (used between rounds when Tuning.NewMapEachRound is on).
        public static MapData RegenerateMap()
        {
            var b = instance;
            if (b.mapRoot != null) DestroyImmediate(b.mapRoot.gameObject);
            b.mapRoot = new GameObject("Neighborhood").transform;
            b.mapRoot.SetParent(b.world, false);
            return MapBuilder.Build(b.mapRoot);
        }

        IEnumerator Rebuild()
        {
            if (world != null) { world.gameObject.SetActive(false); Destroy(world.gameObject); }
            Kid.All.Clear();
            yield return null; // wait one frame so the old map is really gone
            yield return BuildGame();
        }

        IEnumerator BuildGame()
        {
            world = new GameObject("World").transform;
            SetUpLighting(world);
            mapRoot = new GameObject("Neighborhood").transform;
            mapRoot.SetParent(world, false);
            var map = MapBuilder.Build(mapRoot);

            var rmGo = new GameObject("Round Manager");
            rmGo.transform.SetParent(world, false);
            var rm = rmGo.AddComponent<RoundManager>();
            rm.Setup(map, world);
            rmGo.AddComponent<Hud>();
            Net.HostWorldBuilt(rm);   // hosting online: put your friends back on their kids in the new match

            // Turn off any other camera in the scene (like the default "Main Camera"), ours is on the player.
            foreach (var cam in FindAllCameras())
                if (cam.transform.root != world && cam.transform.root != rm.Player.transform.root) cam.gameObject.SetActive(false);
            yield break;
        }

        static Camera[] FindAllCameras()
        {
#if UNITY_2023_1_OR_NEWER
            return FindObjectsByType<Camera>(FindObjectsSortMode.None);
#else
            return FindObjectsOfType<Camera>();
#endif
        }

        static void SetUpLighting(Transform world)
        {
            // Turn off any existing sun (e.g. the default "Directional Light") so there's only one.
            foreach (var l in FindAllLights())
                if (l.type == LightType.Directional) l.gameObject.SetActive(false);

            // Golden-hour sun: warm, low in the sky, long soft shadows.
            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(world, false);
            sunGo.transform.rotation = Quaternion.Euler(32f, -35f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.88f, 0.7f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;

            // Light from all round: blue from the sky above, warm bounce off the grass below,
            // so shaded sides aren't flat grey. (Flat ambient made every box look the same.)
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.6f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.4f, 0.28f);
            // Crisp shadows close up, still there down a long street.
            QualitySettings.shadowDistance = 110f;
            QualitySettings.shadowCascades = 4;
            QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
            QualitySettings.antiAliasing = 4;   // smooth the jaggy edges on every box
            sun.shadowBias = 0.03f; sun.shadowNormalBias = 0.3f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.95f, 0.85f, 0.72f);
            RenderSettings.fogStartDistance = 80f;
            RenderSettings.fogEndDistance = 260f;

            // A real sky with the sun in it (Unity's built-in sky, tuned to a summer afternoon).
            if (Tuning.UseSky)
            {
                var saved = Resources.Load<Material>(SkyMaterialName);
                Shader skyShader = saved != null ? saved.shader : Shader.Find("Skybox/Procedural");
                if (skyShader != null)
                {
                    var sky = saved != null ? new Material(saved) : new Material(skyShader);
                    SetSky(sky);
                    RenderSettings.skybox = sky;
                    RenderSettings.sun = sun;
                }
            }
            // Fog the same color as the sky near the ground, so far houses fade into the haze.
            RenderSettings.fogColor = new Color(0.78f, 0.84f, 0.9f);
        }

        public const string SkyMaterialName = "WWSky";   // saved by Editor/BuildMaterials.cs

        /// Summer-afternoon settings for Unity's built-in sky.
        public static void SetSky(Material sky)
        {
            if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.035f);
            if (sky.HasProperty("_SunSizeConvergence")) sky.SetFloat("_SunSizeConvergence", 6f);
            if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.85f);
            if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.48f, 0.6f, 0.82f));
            if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.45f, 0.5f, 0.4f));
            if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.2f);
        }

        static Light[] FindAllLights()
        {
#if UNITY_2023_1_OR_NEWER
            return FindObjectsByType<Light>(FindObjectsSortMode.None);
#else
            return FindObjectsOfType<Light>();
#endif
        }
    }
}
