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
        float previousScale, stalled, held;
        bool blocked, mounted, listenerPaused, suspended, paused, playing, finished, failed, inputReady;
        int progress;
        PlayableDirector director;
        EdgeStage stage;
        EdgeSchedule cues;
        readonly List<Canvas> hidden = new List<Canvas>();
        readonly List<AudioSource> muted = new List<AudioSource>();
        Image curtain, captionPanel, pausePanel;
        const string PauseText = "Paused    /    Tap to resume";
        RectTransform skipRect,topControls;
        Rect lastSafeArea;
        bool skipPress;
        GameObject card,pauseControl;
        CanvasGroup orderFade;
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
            var ui=Resources.Load<EdgeSequence>("EdgeIntro");
            Image Frame(RectTransform rect, Sprite sprite, float multiplier)
            {
                var image=rect.gameObject.AddComponent<Image>();
                image.sprite=sprite;
                image.type=Image.Type.Sliced;
                image.pixelsPerUnitMultiplier=multiplier;
                image.raycastTarget=false;
                return image;
            }
            Image TextBackground(RectTransform rect)
            {
                var panelImage=rect.gameObject.AddComponent<Image>();
                panelImage.color=new Color(0,0,0,.70f);
                panelImage.raycastTarget=false;
                panelImage.enabled=false;
                return panelImage;
            }
            captionPanel=TextBackground(Box(transform,"Subtitle background",bottom,0,90,1200,64));
            caption=Caption(transform,"",bottom,0,90,1150,64,34,Color.white);
            var shade=caption.gameObject.AddComponent<Shadow>();
            shade.effectColor=new Color(0,0,0,.8f);
            shade.effectDistance=new Vector2(0,-2);
            chapter=Caption(transform,"",Center,0,0,1100,96,38,Color.white);
            var panel=Box(transform,"Work order",new Vector2(0,.5f),380,-40,580,188);
            card=panel.gameObject;
            orderFade=card.AddComponent<CanvasGroup>();
            card.AddComponent<Image>().color=new Color(.05f,.075f,.10f,.9f);
            Box(panel,"Accent",Center,-287,0,6,188).gameObject.AddComponent<Image>().color=trim;
            Caption(panel,"EDGE MINING CO.    /    07",Center,0,57,510,42,25,trim,TMPro.TextAlignmentOptions.Left);
            Caption(panel,"City recovery",Center,0,4,510,67,49,Color.white,TMPro.TextAlignmentOptions.Left);
            order=Caption(panel,"",Center,0,-55,510,45,29,Color.white,TMPro.TextAlignmentOptions.Left);
            card.SetActive(false);
            // Keep Skip accessible from the first playthrough, including on notched phones.
            topControls=Stretch(transform,"Opening controls");
            skipRect=Box(topControls,"Skip opening",TR,-115,-77,166,80);
            var face=Frame(skipRect,ui.skipFrame,11);
            face.raycastTarget=true;
            var button=skipRect.gameObject.AddComponent<Button>();
            button.targetGraphic=face;
            button.navigation=new Navigation { mode=Navigation.Mode.None };
            button.onClick.AddListener(Skip);
            hint=Caption(skipRect,"SKIP",Center,0,1,120,52,29,new Color32(56,25,3,255));
            hint.raycastTarget=false;
            // The existing tap handler works even before the EventSystem starts.
            var pause=Box(topControls,"Pause",TL,74,-77,84,80);
            pauseControl=pause.gameObject;
            Frame(pause,ui.pauseFrame,18);
            var ivory=new Color32(255,242,222,255);
            for(int side=-1;side<=1;side+=2)
            {
                var bar=Box(pause,"Pause bar",Center,side*9,1,10,34).gameObject.AddComponent<Image>();
                bar.color=ivory;
                bar.raycastTarget=false;
            }
            const int pauseFontSize=34, pauseHeight=62;
            pausePanel=TextBackground(Box(topControls,"Pause background",Top,0,-77,0,pauseHeight));
            var pauseLabel=Caption(pausePanel.transform,PauseText,Center,0,0,1080,pauseHeight,pauseFontSize,Color.white);
            pauseLabel.raycastTarget=false;
            pauseLabel.gameObject.AddComponent<Shadow>();
            pausePanel.rectTransform.sizeDelta=new Vector2(Mathf.Ceil(pauseLabel.GetPreferredValues(PauseText).x)+40,pauseHeight);
            pausePanel.enabled=true;
            pausePanel.gameObject.SetActive(false);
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
            if(Closing(now) && topControls.gameObject.activeSelf)
            {
                skipPress=false;
                held=0;
                topControls.gameObject.SetActive(false);
            }
            if(now>=director.duration-.001){finished=true;return;}
            if(now==lastTime)return;
            lastTime=now; stalled=0;
            SampleFrame(now);
        }

        void SampleFrame(double now)
        {
            cues.Read(now);
            stage.Sample(cues);
            // End at the actual gameplay lens, including the current phone's field of view.
            if(sceneCamera && cues.cameraTime>117 && cues.cameraTime<120)
            {
                float k=Mathf.SmoothStep(0,1,Mathf.InverseLerp(117,119.7f,cues.cameraTime));
                var film=stage.Camera;
                var target=sceneCamera.transform;
                film.transform.SetPositionAndRotation(Vector3.Lerp(film.transform.position,target.position,k),
                    Quaternion.Slerp(film.transform.rotation,target.rotation,k));
                film.fieldOfView=Mathf.Lerp(film.fieldOfView,sceneCamera.fieldOfView,k);
            }
            float t=cues.weatherTime;
            float alpha=Mathf.Max(1-Mathf.Clamp01(t*2),Mathf.Min(Mathf.InverseLerp(47.2f,49f,t),1-Mathf.InverseLerp(52.4f,53.65f,t)));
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
            if(isChapter)chapter.alpha=cues.titleAlpha;
            card.SetActive(!isChapter && cues.title.Length>0);
            if(card.activeSelf){order.text=cues.title;orderFade.alpha=cues.titleAlpha;}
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
            ShowPauseState();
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

        void ShowPauseState()
        {
            pauseControl.SetActive(!paused && !failed);
            pausePanel.gameObject.SetActive(paused && !failed);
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

        const double ClosingSeconds=5;
        bool Closing(double now)=>now>=director.duration-ClosingSeconds;
        bool ControlsLocked=>playing && !failed && Closing(director.time);

        void Skip()
        {
            if(finished || !inputReady || ControlsLocked)return;
            finished=true;
            if(director)director.Stop();
            curtain.color=Color.black;
            topControls.gameObject.SetActive(false);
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
            var safe=Screen.safeArea;
            if(safe!=lastSafeArea && Screen.width>0 && Screen.height>0)
            {
                lastSafeArea=safe;
                topControls.anchorMin=new Vector2(safe.xMin/Screen.width,safe.yMin/Screen.height);
                topControls.anchorMax=new Vector2(safe.xMax/Screen.width,safe.yMax/Screen.height);
            }
            if(!ControlsLocked)ReadOpeningInput(kb,down,dt);
            if (finished || paused) return;
            stalled += dt;
            if (failed) { if (stalled > 6) finished = true; return; }
            if(stalled>8)Fallback(new System.TimeoutException("Opening clock stalled"));
        }

        void ReadOpeningInput(Keyboard kb,bool down,float dt)
        {
            // The opening can run before the HUD creates its EventSystem.
            var touch=Touchscreen.current?.primaryTouch;
            var mouse=Mouse.current;
            if(inputReady && (touch?.press.wasPressedThisFrame==true || mouse?.leftButton.wasPressedThisFrame==true))
            {
                Vector2 pos=touch?.press.wasPressedThisFrame==true?touch.position.ReadValue():mouse.position.ReadValue();
                skipPress=RectTransformUtility.RectangleContainsScreenPoint(skipRect,pos);
            }
            if(skipPress)
            {
                if(!down)
                {
                    skipPress=false;
                    Skip();
                }
                return;
            }
            // Ignore the tap that launched a new game or a replay.
            if (!down) inputReady = true;
            if (inputReady && down) held += dt;
            if ((!down && held > 0 && held < .35f) || kb?.pKey.wasPressedThisFrame == true)
            {
                if (playing && !failed)
                {
                    paused = !paused;
                    SyncPlayback();
                    ShowPauseState();
                }
            }
            if (!down) held = 0;
            int percent = Mathf.Min(100,(int)(held*100));
            if (progress != percent)
            {
                progress = percent;
                hint.text = progress > 0 ? progress + "%" : "SKIP";
            }
            if (held >= 1)
            {
                Skip();
                return;
            }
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

