using UnityEditor;
using UnityEngine.SceneManagement;

internal static class RidgeOpeningPreview
{
    const string Path = "Tools/Sand Miner/Preview opening";

    [MenuItem(Path, true)]
    static bool CanPlay() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        SceneManager.GetActiveScene().name == "Sand_Miner";

    [MenuItem(Path)]
    public static void Play()
    {
        SessionState.SetBool("RidgeOpening.Preview", true);
        EditorApplication.EnterPlaymode();
    }
}
