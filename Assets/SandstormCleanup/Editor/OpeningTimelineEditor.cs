using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using SandstormCleanup;

[InitializeOnLoad]
public static class OpeningTimelineEditor
{
    static RidgeOpening preview;
    static PlayableDirector owner;
    static double lastTime, refreshAt;
    static bool failed;

    static OpeningTimelineEditor()
    {
        EditorApplication.update += Tick;
        AssemblyReloadEvents.beforeAssemblyReload += Clear;
        EditorApplication.quitting += Clear;
        EditorApplication.playModeStateChanged += _ => Clear();
        EditorSceneManager.sceneClosing += (_, __) => Clear();
        EditorSceneManager.sceneSaving += (_, __) => Clear();
        Undo.undoRedoPerformed += () => refreshAt=0;
    }

    [MenuItem("Tools/Sand Miner/Edit opening in Timeline")]
    public static void Open()
    {
        var save=Object.FindFirstObjectByType<SaveSystem>();
        if(!save || !save.openingDirector)
        {
            Debug.LogWarning("Open the Sand_Miner scene with the Opening Cutscene director.");
            return;
        }
        Selection.activeGameObject=save.openingDirector.gameObject;
        TimelineEditor.GetOrCreateWindow().SetTimeline(save.openingDirector);
    }

    static void Tick()
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
           !AnimationMode.InAnimationMode() || !TimelineEditor.inspectedDirector)
        {
            if(preview || failed)Clear();
            return;
        }
        var director=TimelineEditor.inspectedDirector;
        if(owner!=director)Clear();
        if(failed || !(director.playableAsset is TimelineAsset timeline))return;
        if(!preview)
        {
            var save=Object.FindFirstObjectByType<SaveSystem>();
            if(!save || save.openingDirector!=director ||
               save.gameObject.scene!=SceneManager.GetActiveScene())return;
            owner=director;
            try { preview=RidgeOpening.CreatePreview(save); }
            catch(System.Exception ex){failed=true;Debug.LogException(ex);return;}
        }
        if(lastTime==director.time && EditorApplication.timeSinceStartup<refreshAt)return;
        lastTime=director.time;
        refreshAt=EditorApplication.timeSinceStartup+.15;
        try
        {
            preview.PreviewFrame(timeline,lastTime);
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
        catch(System.Exception ex)
        {
            Clear();
            owner=director;
            failed=true;
            Debug.LogException(ex);
        }
    }

    static void Clear()
    {
        if(preview)preview.ClosePreview();
        owner=null;
        failed=false;
        refreshAt=0;
    }
}
