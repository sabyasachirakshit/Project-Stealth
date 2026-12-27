#pragma warning disable UAL0013
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace ProjectStealth.EditorTools
{
    /// Optional helper, OFF by default. While switched on from the Project Stealth menu, it lets
    /// Claude ask this project (and nothing else) to do a few things: load changed files, rebuild
    /// the mission, run the self-test, or make the exe. It never acts while you are playing or have unsaved changes.
    [InitializeOnLoad]
    public static class ClaudeLink
    {
        const string Menu = "Project Stealth/Let Claude rebuild and test";
        const string Command = "Temp/stealth_command.txt";
        const string Status = "Logs/StealthReport/link.txt";
        static string Key => "ProjectStealth.ClaudeLink." + Path.GetFullPath(".").ToLowerInvariant();

        static double next;

        static ClaudeLink()
        {
            EditorApplication.update += Tick;
            PauseMenu.StopInEditor = () => EditorApplication.isPlaying = false;
        }

        static bool On => EditorPrefs.GetBool(Key, false);

        [MenuItem(Menu, priority = 40)]
        static void Toggle()
        {
            EditorPrefs.SetBool(Key, !On);
            Say(On ? "ON" : "OFF");
        }

        [MenuItem(Menu, true)]
        static bool Validate()
        {
            UnityEditor.Menu.SetChecked(Menu, On);
            return true;
        }

        static void Say(string text)
        {
            Directory.CreateDirectory("Logs/StealthReport");
            File.WriteAllText(Status, DateTime.Now.ToString("HH:mm:ss") + " " + text);
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1.5;
            if (!On || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (!File.Exists(Command)) return;

            // One command per line, done in order.
            string[] lines = File.ReadAllText(Command).Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) { File.Delete(Command); return; }
            string command = lines[0].Trim();
            if (command != "refresh" && EditorSceneManager.GetActiveScene().isDirty)
            {
                Say("WAITING: the open scene has unsaved changes");
                next += 5;
                return;
            }
            if (lines.Length == 1) File.Delete(Command);
            else File.WriteAllText(Command, string.Join("\n", lines, 1, lines.Length - 1));
            Say("running " + command);
            switch (command)
            {
                case "refresh": AssetDatabase.Refresh(); break;
                case "build": EditorApplication.ExecuteMenuItem("Project Stealth/Rebuild without asking"); break;
                case "exe": EditorApplication.ExecuteMenuItem("Project Stealth/Build the game (exe)"); break;
                case "testexe": EditorApplication.ExecuteMenuItem("Project Stealth/Build a test exe"); break;
                case "runexe": BuildGame.RunTest(); break;
                case "test": EditorApplication.ExecuteMenuItem("Project Stealth/Run self-test"); break;
            }
            Say("done " + command);
        }
    }
}
