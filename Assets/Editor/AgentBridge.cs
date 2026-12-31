#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Development-only command channel for the coding agent. It polls Temp/AgentCommand.txt and writes
// Temp/AgentResult.txt. Commands: play | stop | refresh | menu <path> | build <apk path> | status |
// ask <request> | keep | cancel | report | shot <png path> | view x y z pitch yaw | view off.
[InitializeOnLoad]
static class AgentBridge
{
    const string CommandFile = "Temp/AgentCommand.txt";
    const string ResultFile = "Temp/AgentResult.txt";
    const string Scene = "Assets/Scenes/WorldPrototype.unity";
    static double next;
    static bool autoKeep;
    static int releaseKey;

    static AgentBridge()
    {
        EditorApplication.update += Poll;
        Application.logMessageReceived += Log;
    }

    static void Log(string text, string stack, LogType type)
    {
        if (type == LogType.Log || type == LogType.Warning) return;
        try
        {
            string first = stack == null ? "" : stack.Split('\n')[0];
            File.AppendAllText("Temp/AgentErrors.txt", DateTime.Now.ToString("HH:mm:ss") + " " + type + " " + text + " | " + first + "\n");
        }
        catch { }
    }

    static string State()
    {
        return (EditorApplication.isPlaying ? "playing" : "stopped") + (EditorApplication.isCompiling ? " compiling" : "") +
            " scene=" + EditorSceneManager.GetActiveScene().path + (EditorSceneManager.GetActiveScene().isDirty ? " dirty" : "");
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + .25;
        if (autoKeep && EditorApplication.isPlaying)
        {
            // Mirror the headset flow: a finished request is kept automatically, including valid partial results.
            var live = UnityEngine.Object.FindAnyObjectByType<WorldCreation.LakeOverlook>();
            if (!live) autoKeep = false;
            else if (live.Reviewing)
            {
                if (live.CanKeep) live.KeepActions(); else live.Cancel();
            }
            else if (!live.Busy)
            {
                autoKeep = false;
                File.WriteAllText("Temp/AgentAsk.txt", live.EditorReport);
            }
        }
        if (releaseKey > 0 && --releaseKey == 0 && UnityEngine.InputSystem.Keyboard.current != null)
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState());
        if (!File.Exists(CommandFile)) return;
        string command;
        try { command = File.ReadAllText(CommandFile).Trim(); File.Delete(CommandFile); }
        catch { return; }
        string result;
        try { result = Run(command); }
        catch (Exception e) { result = "error " + e.GetType().Name + " " + e.Message; }
        File.WriteAllText(ResultFile, command + " => " + result + " | " + State());
    }

    static string Run(string command)
    {
        int space = command.IndexOf(' ');
        string verb = space < 0 ? command : command.Substring(0, space);
        string argument = space < 0 ? "" : command.Substring(space + 1).Trim();
        switch (verb)
        {
            case "status": return "ok";
            case "refresh": AssetDatabase.Refresh(); return "refreshed";
            case "play":
                if (EditorApplication.isPlayingOrWillChangePlaymode) return "already playing";
                if (EditorApplication.isCompiling) return "compiling, retry";
                EditorApplication.EnterPlaymode(); return "entering play";
            case "stop":
                if (!EditorApplication.isPlaying) return "not playing";
                EditorApplication.ExitPlaymode(); return "exiting play";
            case "menu":
                return EditorApplication.ExecuteMenuItem(argument) ? "executed" : "menu item unavailable";
            case "build":
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return "busy, retry";
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) return "active target is not Android";
                string path = argument;
                EditorApplication.delayCall += () =>
                {
                    string outcome;
                    try
                    {
                        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                        { scenes = new[] { Scene }, locationPathName = path, target = BuildTarget.Android, options = BuildOptions.None });
                        outcome = report.summary.result + " errors " + report.summary.totalErrors + " seconds " + report.summary.totalTime.TotalSeconds.ToString("F0");
                    }
                    catch (Exception e) { outcome = "error " + e.Message; }
                    File.WriteAllText("Temp/AgentBuild.txt", path + " => " + outcome);
                };
                return "build queued";
            case "ask":
            case "keep":
            case "cancel":
            case "report":
            case "library":
            case "shelf":
            case "placeheld":
            case "key":
            case "sketch":
            case "point":
                var world = UnityEngine.Object.FindAnyObjectByType<WorldCreation.LakeOverlook>();
                if (!EditorApplication.isPlaying || !world) return "no running world";
                if (verb == "ask")
                {
                    if (!world.AskFromEditor(argument)) return "not started / " + world.EditorReport;
                    autoKeep = true;
                    return "started";
                }
                if (verb == "point")
                {
                    var uv = argument.Split(' ');
                    return world.PointFromEditor(float.Parse(uv[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(uv[1], System.Globalization.CultureInfo.InvariantCulture), uv.Length > 2);
                }
                if (verb == "sketch")
                    return world.SketchFromEditor(Array.ConvertAll(argument.Split(' '), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)));
                if (verb == "shelf") return UnityEngine.Object.FindAnyObjectByType<WorldCreation.CreationPanel>().ShelfFromEditor(argument);
                if (verb == "library") return world.LibraryReport;
                if (verb == "placeheld")
                {
                    var a = argument.Split(' ');
                    return world.PlaceFromEditor(a[0], float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture));
                }
                if (verb == "key")
                {
                    var device = UnityEngine.InputSystem.Keyboard.current;
                    var key = (UnityEngine.InputSystem.Key)Enum.Parse(typeof(UnityEngine.InputSystem.Key), argument, true);
                    UnityEngine.InputSystem.InputSystem.QueueStateEvent(device, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
                    releaseKey = 2;
                    return "pressed " + key;
                }
                if (verb == "keep") world.KeepActions();
                if (verb == "cancel") world.Cancel();
                return world.EditorReport;
            case "shot":
                if (!EditorApplication.isPlaying) return "not playing";
                ScreenCapture.CaptureScreenshot(argument);
                return "capturing";
            case "view":
                if (!EditorApplication.isPlaying) return "not playing";
                var existing = GameObject.Find("Agent camera");
                if (existing) UnityEngine.Object.Destroy(existing);
                if (argument == "off") return "closed";
                var p = Array.ConvertAll(argument.Split(' '), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
                var eye = new GameObject("Agent camera").AddComponent<Camera>();
                if (Camera.main) eye.CopyFrom(Camera.main);
                eye.stereoTargetEye = StereoTargetEyeMask.None;
                eye.targetTexture = null;
                eye.depth = 100;
                eye.fieldOfView = 60;
                eye.transform.SetPositionAndRotation(new Vector3(p[0], p[1], p[2]), Quaternion.Euler(p[3], p[4], 0));
                return "viewing";
            default: return "unknown command";
        }
    }
}
#endif
