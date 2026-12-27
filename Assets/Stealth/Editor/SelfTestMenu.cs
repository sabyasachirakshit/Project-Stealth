#pragma warning disable UAL0013
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ProjectStealth.EditorTools
{
    [InitializeOnLoad]
    public static class SelfTestMenu
    {
        const string Key = "ProjectStealth.SelfTest";

        static SelfTestMenu()
        {
            EditorApplication.playModeStateChanged -= Changed;
            EditorApplication.playModeStateChanged += Changed;
            EditorApplication.update -= Watchdog;
            EditorApplication.update += Watchdog;
        }

        // Remembered across script reloads, so a test can always be ended.
        static float started
        {
            get => SessionState.GetFloat(Key + ".started", -1f);
            set => SessionState.SetFloat(Key + ".started", value);
        }
        static bool reloaded = true, looked;

        /// Ends a self-test that hangs, or that was told to stop. Never touches normal play.
        static void Watchdog()
        {
            if (!EditorApplication.isPlaying) return;
            if (reloaded && !looked) { looked = true; if (Object.FindAnyObjectByType<SelfTest>()) started = 0f; } // a reload cut a test short
            if (started < 0f) return;
            if (reloaded && !Object.FindAnyObjectByType<SelfTest>()) { started = -1f; return; }
            bool stop = reloaded || File.Exists("Temp/stealth_stop_test.txt");
            if (!stop && EditorApplication.timeSinceStartup - started < 420) return;
            if (File.Exists("Temp/stealth_stop_test.txt")) File.Delete("Temp/stealth_stop_test.txt");
            File.AppendAllText(MissionBuilder.ReportDir + "/test.txt", "TEST STOPPED EARLY\n");
            started = -1f;
            EditorApplication.ExitPlaymode();
        }

        [MenuItem("Project Stealth/Run self-test", priority = 41)]
        static void Run()
        {
            if (EditorApplication.isPlaying) return;
            if (EditorSceneManager.GetActiveScene().path != MissionBuilder.ScenePath) EditorSceneManager.OpenScene(MissionBuilder.ScenePath);
            string only = "Temp/stealth_test_steps.txt";
            SessionState.SetString(Key, File.Exists(only) ? "only:" + File.ReadAllText(only).Trim() : "only:");
            File.Delete(MissionBuilder.ReportDir + "/test.txt");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            SessionState.SetBool(Key + ".background", Application.runInBackground);
            Application.runInBackground = true; // keep going when another window is in front
            EditorApplication.EnterPlaymode();
        }

        static bool locked;

        static void Changed(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredEditMode && started >= 0f) started = -1f;
            if (s == PlayModeStateChange.EnteredEditMode && locked)
            {
                locked = false;
                Application.runInBackground = SessionState.GetBool(Key + ".background", false);
                EditorApplication.UnlockReloadAssemblies();
            }
            string v = SessionState.GetString(Key, "");
            if (s != PlayModeStateChange.EnteredPlayMode || !v.StartsWith("only:")) return;
            SessionState.EraseString(Key);
            started = (float)EditorApplication.timeSinceStartup;
            reloaded = false;
            locked = true;
            EditorApplication.LockReloadAssemblies(); // new scripts wait until the test is over
            SelfTest.Only = v.Substring(5);
            SelfTest.Finished = () => EditorApplication.ExitPlaymode();
            new GameObject("Self test").AddComponent<SelfTest>();
        }
    }
}
