using CanEmAll;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using System.Collections.Generic;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    [DefaultExecutionOrder(900)]
    public sealed class RidgeOpening : MonoBehaviour
    {
        FactoryInput controls;
        Camera sceneCamera;
        int mask;
        float previousScale, stalled, held, age;
        bool blocked, mounted, listenerPaused, suspended, paused, playing, finished, failed, inputReady;
        int progress;
        PlayableDirector director;
        EdgeStage stage;
        EdgeSchedule cues;
        readonly List<Canvas> hidden = new List<Canvas>();
        readonly List<AudioSource> muted = new List<AudioSource>();
        Image curtain, captionPanel;
        GameObject card;
        TMPro.TMP_Text hint,message,caption,order,chapter;
        SaveSystem session;
        double lastTime = -1;

        public static RidgeOpening Begin(SaveSystem save)
        {
            var overlay = new GameObject("Opening overlay", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var film = overlay.AddComponent<RidgeOpening>();
            film.Initialize(save);
            return film;
        }

        void Initialize(SaveSystem save)
        {
            session = save;
            controls = save.player.player.input;
            blocked = controls.Blocked;
            mounted = controls.LadderMounted;
            controls.Blocked = true;
            controls.LadderMounted = false;
            controls.ResetTouch();
            previousScale = Time.timeScale;
            listenerPaused = AudioListener.pause;
            Time.timeScale = 0;
            AudioListener.pause = true;
            sceneCamera = save.player.player.view.GetComponent<Camera>();
            if (!sceneCamera) sceneCamera = Camera.main;
            SuppressScene();

            BuildOverlay();
        }

        void BuildOverlay()
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280,720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            // Match the reference crop while keeping subtitles inside the picture.
            void Matte(string label, float bottom, float top)
            {
                var strip=Stretch(transform,label);
                strip.anchorMin=new Vector2(0,bottom);
                strip.anchorMax=new Vector2(1,top);
                strip.offsetMin=strip.offsetMax=Vector2.zero;
                strip.gameObject.AddComponent<Image>().color=Color.black;
            }
            Matte("Top matte",.965f,1);
            Matte("Bottom matte",0,.035f);
            curtain=Stretch(transform,"Curtain").gameObject.AddComponent<Image>();
            curtain.color=Color.black;
            var trim=new Color(1,.79f,.38f);
            var bottom=new Vector2(.5f,0);
            captionPanel=Box(transform,"Subtitle background",bottom,0,90,1200,64).gameObject.AddComponent<Image>();
            captionPanel.sprite=Art(Glyph.Panel);
            captionPanel.type=Image.Type.Sliced;
            captionPanel.pixelsPerUnitMultiplier=3f;
            captionPanel.color=new Color(.56f,.64f,.72f,.88f);
            captionPanel.raycastTarget=false;
            captionPanel.enabled=false;
            caption=Caption(transform,"",bottom,0,90,1150,64,34,Color.white);
            var shade=caption.gameObject.AddComponent<Shadow>();
            shade.effectColor=new Color(0,0,0,.8f);
            shade.effectDistance=new Vector2(0,-2);
            chapter=Caption(transform,"",Center,0,0,1100,96,38,Color.white);
            var panel=Box(transform,"Work order",new Vector2(0,.5f),380,-40,580,188);
            card=panel.gameObject;
            card.AddComponent<Image>().color=new Color(.05f,.075f,.10f,.9f);
            Box(panel,"Accent",Center,-287,0,6,188).gameObject.AddComponent<Image>().color=trim;
            Caption(panel,"EDGE MINING CO.    /    07",Center,0,57,510,42,25,trim,TMPro.TextAlignmentOptions.Left);
            Caption(panel,"City recovery",Center,0,4,510,67,49,Color.white,TMPro.TextAlignmentOptions.Left);
            order=Caption(panel,"",Center,0,-55,510,45,29,Color.white,TMPro.TextAlignmentOptions.Left);
            card.SetActive(false);
            hint = Caption(transform,"Tap to pause   /   Hold to skip",TR,-249,-64,426,44,24,Color.white);
            hint.gameObject.AddComponent<Shadow>();
            message = Caption(transform,"",Center,0,0,1080,190,39,Color.white);
            message.gameObject.AddComponent<Shadow>();

        }

        void Start()
        {
            try
            {
                var data=Resources.Load<EdgeSequence>("EdgeIntro");
                if(!data || !data.timeline)throw new System.InvalidOperationException("Missing opening timeline");
                foreach(var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                    if(c.isRootCanvas && c.enabled && c.gameObject!=gameObject){hidden.Add(c);c.enabled=false;}
                foreach(var source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                    if(!source.mute && (!session.openingDirector || source.gameObject!=session.openingDirector.gameObject)){source.mute=true;muted.Add(source);}
                AudioListener.pause=false;
                director=session.openingDirector;
                if(!director)director=gameObject.AddComponent<PlayableDirector>();
                var timeline=director.playableAsset as TimelineAsset ?? data.timeline;
                cues=new EdgeSchedule(timeline);
                director.playOnAwake=false;
                director.playableAsset=timeline;
                director.time=0;
                director.timeUpdateMode=DirectorUpdateMode.UnscaledGameTime;
                director.extrapolationMode=DirectorWrapMode.Hold;
                foreach(var track in timeline.GetOutputTracks())
                {
                    if(!(track is AudioTrack))continue;
                    var audio=director.GetGenericBinding(track) as AudioSource;
                    if(!audio)audio=director.gameObject.AddComponent<AudioSource>();
                    audio.playOnAwake=false;
                    audio.spatialBlend=0;
                    audio.mute=PlayerPrefs.GetInt("Sound",1)==0;
                    director.SetGenericBinding(track,audio);
                }
                stage=new EdgeStage();
                stage.Build(session,data);
                StartCoroutine(StartAfterLoad());
            }
            catch(System.Exception e){Fallback(e);}
        }

        System.Collections.IEnumerator StartAfterLoad()
        {
            yield return null;
            if(finished || failed)yield break;
            try
            {
                director.Play();
                playing=true;
                Present();
            }
            catch(System.Exception e){Fallback(e);}
        }

        void Present()
        {
            double now=director.time;
            if(now>=director.duration-.001){finished=true;return;}
            if(now==lastTime)return;
            lastTime=now; stalled=0;
            SampleFrame(now);
        }

        void SampleFrame(double now)
        {
            cues.Read(now);
            stage.Sample(cues);
            float t=(float)now;
            float alpha=Mathf.Max(1-Mathf.Clamp01(t*2),Mathf.Min(Mathf.InverseLerp(48.2f,49.8f,t),1-Mathf.InverseLerp(52,53.2f,t)));
            curtain.color=new Color(0,0,0,alpha);
            if(caption.text!=cues.caption)
            {
                caption.text=cues.caption;
                captionPanel.enabled=!string.IsNullOrWhiteSpace(cues.caption);
                if(captionPanel.enabled)
                {
                    float width=Mathf.Min(1150,Mathf.Ceil(caption.GetPreferredValues(cues.caption).x));
                    captionPanel.rectTransform.sizeDelta=new Vector2(width+48,64);
                }
            }
            bool isChapter=cues.title=="MONTHS LATER";
            chapter.text=isChapter?cues.title:"";
            card.SetActive(!isChapter && cues.title.Length>0);
            if(card.activeSelf)order.text=cues.title;
        }

#if UNITY_EDITOR
        // The Timeline window owns the clock. Never touch player input, persistence or time scale here.
        public static RidgeOpening CreatePreview(SaveSystem save)
        {
            var root=new GameObject("Opening preview",typeof(Canvas),typeof(CanvasScaler));
            root.hideFlags=HideFlags.HideAndDontSave;
            var view=root.AddComponent<RidgeOpening>();
            try
            {
                view.BuildOverlay();
                view.hint.gameObject.SetActive(false);
                view.stage=new EdgeStage();
                view.stage.Build(save,Resources.Load<EdgeSequence>("EdgeIntro"));
                return view;
            }
            catch
            {
                view.ClosePreview();
                throw;
            }
        }

        public void PreviewFrame(TimelineAsset timeline,double seconds)
        {
            // Re-read the tracks to pick up edits, mute changes and undo at a stationary playhead.
            cues=new EdgeSchedule(timeline);
            SampleFrame(System.Math.Clamp(seconds,0,System.Math.Max(0,timeline.duration-.00001)));
        }

        public void ClosePreview()
        {
            try { stage?.Restore?.Invoke(); }
            finally { stage=null; DestroyImmediate(gameObject); }
        }
#endif

        void Fallback(System.Exception error)
        {
            Debug.LogException(error);
            failed=true;paused=false;stalled=0;
            curtain.color=Color.black;
            card.SetActive(false);
            message.text="Edge Mining assigns you to city recovery.\nStart at the Outpost. Clear the sand and bring families home.";
            if(director)director.Stop();
        }

        void OnApplicationPause(bool value)
        {
            suspended = value;
            held = 0;
            SyncPlayback();
        }

        void SyncPlayback()
        {
            if(!director || !playing || failed || finished)return;
            if(suspended || paused)director.Pause();else director.Resume();
        }

        // RFPS applies its camera layers during startup. Preserve its last configured mask.
        void SuppressScene()
        {
            if (!sceneCamera || sceneCamera.cullingMask == 0) return;
            mask = sceneCamera.cullingMask;
            sceneCamera.cullingMask = 0;
        }

        void LateUpdate()
        {
            SuppressScene();
            if(!playing||finished||failed||suspended)return;
            try{Present();}catch(System.Exception e){Fallback(e);}
        }

        void Update()
        {
            if (suspended) return;
            // The first editor frame can include the entire scene load and domain reload.
            float dt = Mathf.Min(.1f, Time.unscaledDeltaTime);
            var kb = Keyboard.current;
            bool down = Touchscreen.current?.primaryTouch.press.isPressed == true ||
                        Mouse.current?.leftButton.isPressed == true || kb?.spaceKey.isPressed == true;
            if (finished)
            {
                if (!down || (held += dt) > 2.4f) Destroy(gameObject);
                return;
            }
            age += dt;
            // Ignore the tap that launched a new game or a replay.
            if (!down) inputReady = true;
            if (inputReady && down) held += dt;
            if ((!down && held > 0 && held < .35f) || kb?.pKey.wasPressedThisFrame == true)
            {
                if (playing && !failed)
                {
                    paused = !paused;
                    SyncPlayback();
                    message.text = paused ? "Paused    /    Tap to resume" : "";
                }
            }
            if (!down) held = 0;
            hint.enabled = age < 4 || down || paused || failed;
            int percent = Mathf.Min(100,(int)(held*100));
            if (progress != percent)
            {
                progress = percent;
                hint.text = progress > 0 ? "Skip  " + progress + "%" : "Tap to pause   /   Hold to skip";
            }
            if (held >= 1)
            {
                finished = true;
                if(director)director.Stop();
                curtain.color = Color.black;
                return;
            }
            if (paused) return;
            stalled += dt;
            if (failed) { if (stalled > 6) finished = true; return; }
            if(stalled>8)Fallback(new System.TimeoutException("Opening clock stalled"));
        }

        void OnDisable()
        {
            if(!Application.isPlaying && !session)return;
            if(director){director.Stop();director.time=0;}
            stage?.Restore?.Invoke();
            foreach(var c in hidden)if(c)c.enabled=true;
            foreach(var source in muted)if(source)source.mute=false;
            if (sceneCamera) sceneCamera.cullingMask = mask;
            if (controls)
            {
                controls.ResetTouch();
                controls.Blocked = blocked;
                controls.LadderMounted = mounted;
            }
            AudioListener.pause = listenerPaused;
            Time.timeScale = previousScale;
        }
    }
}

