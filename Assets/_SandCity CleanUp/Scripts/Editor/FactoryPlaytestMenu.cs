using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// One-click runners for the factory playtests. They drop a request file that FactoryPlaytest picks up
/// after the scene loads, then enter Play mode. Pressing the normal Play button with the request file
/// present runs the test too. Results go to the Console and to the Temp report files.
/// </summary>
static class FactoryPlaytestMenu
{
    [MenuItem("Can Em All/Playtest/Run Factory Playtest")]
    static void RunFactory() => Queue("factory");
    [MenuItem("Can Em All/Playtest/Run Bat Playtest")]
    static void RunBat() => Queue("bat");

    [MenuItem("Can Em All/Playtest/Run Factory Playtest", true)]
    [MenuItem("Can Em All/Playtest/Run Bat Playtest", true)]
    static bool CanRun() => !EditorApplication.isPlayingOrWillChangePlaymode;

    static void Queue(string test)
    {
        Directory.CreateDirectory("Temp");
        File.WriteAllText(CanEmAll.Editor.FactoryPlaytest.RequestFile, test);
        Debug.Log("Playtest '" + test + "' queued; entering Play mode.");
        EditorApplication.EnterPlaymode();
    }
}
