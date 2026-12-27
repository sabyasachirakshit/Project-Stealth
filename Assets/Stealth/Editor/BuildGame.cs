using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectStealth.EditorTools
{
    /// Makes the Windows game. The names below are only used while building; the project keeps its own.
    public static class BuildGame
    {
        const string Folder = "Build/Silent Ops Ghost", Exe = Folder + "/Silent Ops Ghost.exe", TestExe = "Temp/ExeTest/Silent Ops Ghost Test.exe", Report = "Logs/StealthReport/exe.txt";

        [MenuItem("Project Stealth/Build the game (exe)", priority = 30)]
        static void Release() { if (Make(Exe, "Silent Ops Ghost", null)) EditorUtility.RevealInFinder(Exe); }

        [MenuItem("Project Stealth/Build a test exe", priority = 42)]
        static void Test() { Make(TestExe, "Silent Ops Ghost Test", new[] { "STEALTH_TEST" }); }

        /// Starts the test exe. It plays the steps in Temp/stealth_test_steps.txt and closes itself.
        public static void RunTest()
        {
            string steps = File.Exists("Temp/stealth_test_steps.txt") ? File.ReadAllText("Temp/stealth_test_steps.txt").Trim() : "speed";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.GetFullPath(TestExe), "-logFile \"" + Path.GetFullPath("Logs/StealthReport/exe_player.txt") + "\" -steps " + steps) { WorkingDirectory = Path.GetFullPath("."), UseShellExecute = false });
        }

        static bool Make(string exe, string name, string[] defines)
        {
            var target = NamedBuildTarget.Standalone;
            string product = PlayerSettings.productName, company = PlayerSettings.companyName, version = PlayerSettings.bundleVersion;
            var icons = PlayerSettings.GetIcons(target, IconKind.Application);
            Directory.CreateDirectory(Path.GetDirectoryName(exe));
            Directory.CreateDirectory("Logs/StealthReport");
            File.WriteAllText(Report, "BUILDING " + exe + "\n");
            try
            {
                Shaders("Stealth/Cctv", "Hidden/Stealth/VolumetricFog");
                PlayerSettings.productName = name;
                PlayerSettings.companyName = "Silent Ops";
                PlayerSettings.bundleVersion = "0.1.0";
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetFactory.Root + "/Textures/GameIcon.png");
                if (icon) PlayerSettings.SetIcons(target, Enumerable.Repeat(icon, PlayerSettings.GetIconSizes(target, IconKind.Application).Length).ToArray(), IconKind.Application);
                var o = new BuildPlayerOptions { scenes = new[] { MissionBuilder.ScenePath }, locationPathName = exe, target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.CompressWithLz4HC, extraScriptingDefines = defines ?? new string[0] };
                var r = BuildPipeline.BuildPlayer(o);
                string text = r.summary.result + "  errors " + r.summary.totalErrors + "  warnings " + r.summary.totalWarnings + "  " + (r.summary.totalSize / 1048576) + " MB  " + r.summary.totalTime.TotalMinutes.ToString("0.0") + " min\n";
                foreach (var s in r.steps) foreach (var m in s.messages) if (m.type == LogType.Error || m.type == LogType.Exception) text += "ERROR " + m.content + "\n";
                File.WriteAllText(Report, text + "EXE DONE\n");
                return r.summary.result == BuildResult.Succeeded;
            }
            catch (Exception e) { File.WriteAllText(Report, "FAILED " + e + "\nEXE DONE\n"); return false; }
            finally
            {
                PlayerSettings.productName = product; PlayerSettings.companyName = company; PlayerSettings.bundleVersion = version;
                PlayerSettings.SetIcons(target, icons, IconKind.Application);
                AssetDatabase.SaveAssets();
            }
        }

        /// Shaders that are only found by name must be told to come along.
        static void Shaders(params string[] names)
        {
            var g = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var list = g.FindProperty("m_AlwaysIncludedShaders");
            foreach (var n in names)
            {
                var s = Shader.Find(n);
                if (!s || Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == s)) continue;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = s;
            }
            g.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
