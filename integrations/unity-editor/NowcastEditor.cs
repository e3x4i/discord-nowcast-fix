using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
internal static class NowcastEditor {
    [Serializable] private class Snapshot { public string Title, State; public long Updated; }
    private static double next;
    static NowcastEditor() { EditorApplication.update += Tick; }
    private static void Tick() {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 5;
        string target = Path.Combine(__NOWCAST_JSON_PATH__, "unity-editor.json");
        var state = new Snapshot { Title = Application.productName, State = SceneManager.GetActiveScene().name +
            (EditorApplication.isPlaying ? " · Play" : " · Edit"), Updated = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() };
        string temp = target + "." + System.Diagnostics.Process.GetCurrentProcess().Id + ".tmp";
        try {
            File.WriteAllText(temp, JsonUtility.ToJson(state));
            if (File.Exists(target)) File.Replace(temp,target,null); else File.Move(temp,target);
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
