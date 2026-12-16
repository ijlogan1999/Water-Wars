// SteamSetup.cs  (Editor only: this never ships in the game)
// ---------------------------------------------------------------------------
// Playing with friends through Steam needs the free "Steamworks.NET" plugin
// (ONLINE.md says how to add it). This script notices when the plugin is in
// the project and does the fiddly setup for you:
//
//   * switches on the game's Steam code (a "scripting define" called WW_STEAM);
//     if the plugin is taken out again, it switches it back off
//   * makes sure steam_appid.txt exists in the project folder (480, Steam's
//     public test id, until Water Wars has its own page on Steam)
//   * copies steam_appid.txt next to the game every time you build it, so the
//     copy you send to a friend can talk to Steam too
//
// It sits in its own little folder with its own .asmdef so that it keeps
// working even if the game's own scripts have an error.
//
// Menu: Water Wars > Check Steam Setup   (run it again any time)
// ---------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace WaterWars.EditorTools
{
    [InitializeOnLoad]
    public static class SteamSetup
    {
        const string Define = "WW_STEAM";
        const string AppIdFile = "steam_appid.txt";
        const string GameAsmdef = "Assets/WaterWars/Scripts/WaterWars.asmdef";

        static SteamSetup()
        {
            // Wait until Unity has finished loading before changing settings.
            EditorApplication.delayCall += () => Check(false);
        }

        [MenuItem("Water Wars/Check Steam Setup")]
        static void CheckFromMenu() { Check(true); }

        static void Check(bool talk)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            string plugin = FindSteamworks();
            bool usable = plugin != null && !plugin.StartsWith("Assembly-CSharp");
            if (plugin != null && !usable)
                Debug.LogWarning("Water Wars: Steamworks.NET is in the project, but not as a package folder the game can use. " +
                                 "Remove it and add it again the way ONLINE.md describes.");

            var defines = ReadDefines();
            bool on = defines.Contains(Define);
            if (usable)
            {
                EnsureReference(plugin);
                EnsureAppId();
                if (!on)
                {
                    defines.Add(Define);
                    WriteDefines(defines);
                    Debug.Log("Water Wars: found Steamworks.NET. Steam play is now switched on (Play with friends > Host a game for Steam friends).");
                }
                else if (talk) Debug.Log("Water Wars: Steam setup looks good. Steamworks.NET is in the project and Steam play is switched on.");
            }
            else
            {
                if (on)
                {
                    defines.Remove(Define);
                    WriteDefines(defines);
                    Debug.Log("Water Wars: Steamworks.NET is no longer in the project, so Steam play is switched off. Direct connections still work.");
                }
                else if (talk) Debug.Log("Water Wars: Steamworks.NET is not in the project yet. ONLINE.md (in the project folder) says how to add it. Direct connections work without it.");
            }
        }

        /// The name of the code library that holds Steamworks.NET, or null if it isn't in the project.
        static string FindSteamworks()
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (a.GetType("Steamworks.SteamAPI", false) != null) return a.GetName().Name;
                }
                catch (Exception) { }
            }
            return null;
        }

        static List<string> ReadDefines()
        {
            var list = new List<string>();
#if WW_EDITOR_CHECK
            string all = PlayerSettings.GetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone);
#else
            string all = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Standalone);
#endif
            foreach (var d in (all ?? "").Split(';'))
                if (d.Trim() != "" && !list.Contains(d.Trim())) list.Add(d.Trim());
            return list;
        }

        static void WriteDefines(List<string> list)
        {
            string all = string.Join(";", list.ToArray());
#if WW_EDITOR_CHECK
            PlayerSettings.SetScriptingDefineSymbolsForGroup(BuildTargetGroup.Standalone, all);
#else
            PlayerSettings.SetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Standalone, all);
#endif
        }

        /// The game's scripts must list the plugin's library by name to be allowed to use it.
        static void EnsureReference(string plugin)
        {
            try
            {
                if (!File.Exists(GameAsmdef)) return;
                string text = File.ReadAllText(GameAsmdef);
                if (text.Contains("\"" + plugin + "\"")) return;
                int at = text.IndexOf("\"references\": [", StringComparison.Ordinal);
                if (at < 0) return;
                at += "\"references\": [".Length;
                text = text.Substring(0, at) + "\n        \"" + plugin + "\"," + text.Substring(at);
                File.WriteAllText(GameAsmdef, text);
                AssetDatabase.ImportAsset(GameAsmdef);
                Debug.Log("Water Wars: added " + plugin + " to the game's script references.");
            }
            catch (Exception e) { Debug.LogWarning("Water Wars: couldn't update " + GameAsmdef + ": " + e.Message); }
        }

        static void EnsureAppId()
        {
            try
            {
                if (!File.Exists(AppIdFile)) File.WriteAllText(AppIdFile, "480");
            }
            catch (Exception e) { Debug.LogWarning("Water Wars: couldn't create " + AppIdFile + ": " + e.Message); }
        }

        /// After every build: put steam_appid.txt next to the game's .exe.
        [PostProcessBuild(100)]
        public static void OnBuilt(BuildTarget target, string pathToBuiltProject)
        {
            try
            {
                if (!File.Exists(AppIdFile) || string.IsNullOrEmpty(pathToBuiltProject)) return;
                string folder = Directory.Exists(pathToBuiltProject) ? pathToBuiltProject : Path.GetDirectoryName(pathToBuiltProject);
                if (string.IsNullOrEmpty(folder)) return;
                File.Copy(AppIdFile, Path.Combine(folder, AppIdFile), true);
            }
            catch (Exception e) { Debug.LogWarning("Water Wars: couldn't copy " + AppIdFile + " next to the build: " + e.Message); }
        }
    }
}
