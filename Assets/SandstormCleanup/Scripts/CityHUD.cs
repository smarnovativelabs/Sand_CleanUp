using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using TMPro;
using CanEmAll;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    // Cell order in the shared SandHud texture. Keep frame and icon art in one batch.
    internal enum Glyph
    {
        Teal, Gold, Active, Panel, Stick, Pause, Play, Close,
        Camp, Map, Upgrade, Scan, Manual, Auto, Truck, Jump,
        Ladder, Mount, Dismount, Dig, Dump, Suck, Sound, Muted,
        Music, Silent, Plus, Sand, Range, Power, Tank, Speed,
        Tent, City, Menu, Check, Round, Coin, Aim, Timer
    }

    internal static class SandHudArt
    {
        internal static readonly Color Cream=new Color32(255,241,202,255), Amber=new Color32(255,203,99,255),
            Mint=new Color32(96,226,192,255), Ink=new Color32(10,48,49,255);
        internal static readonly Vector2 TL=new(0,1), TR=Vector2.one, BR=new(1,0), BL=Vector2.zero,
            Bottom=new(.5f,0), Top=new(.5f,1), Center=new(.5f,.5f);
        static readonly Sprite[] cells=new Sprite[40];
        internal static Sprite Art(Glyph id)
        {
            if(!cells[(int)id])
                foreach(var sprite in Resources.LoadAll<Sprite>("SandHud"))
                    if(System.Enum.TryParse(sprite.name,out Glyph glyph))cells[(int)glyph]=sprite;
            return cells[(int)id];
        }
        internal static RectTransform Box(Transform parent,string name,Vector2 anchor,float x,float y,float w,float h)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=anchor;
            rect.anchoredPosition=new Vector2(x,y);
            rect.sizeDelta=new Vector2(w,h);
            return rect;
        }
        internal static RectTransform Stretch(Transform parent,string name)
        {
            var rect=Box(parent,name,Center,0,0,0,0);
            rect.anchorMin=BL;rect.anchorMax=TR;
            return rect;
        }
        internal static Image Paint(RectTransform rect,Glyph id,Color color,bool touch=false)
        {
            var image=rect.gameObject.AddComponent<Image>();
            image.sprite=Art(id);image.color=color;image.raycastTarget=touch;
            if(id==Glyph.Panel || id==Glyph.Round)
            {
                image.type=Image.Type.Sliced;
                image.pixelsPerUnitMultiplier=id==Glyph.Panel?1.45f:12f;
            }
            else image.preserveAspect=true;
            return image;
        }
        internal static Image Icon(Transform parent,Glyph id,Vector2 anchor,float x,float y,float size,Color color)
            =>Paint(Box(parent,id.ToString(),anchor,x,y,size,size),id,color);
        internal static RectTransform Plate(Transform parent,string name,Vector2 anchor,float x,float y,float w,float h)
        {
            var r=Box(parent,name,anchor,x,y,w,h);
            Paint(r,Glyph.Panel,new Color(1,1,1,.95f));return r;
        }
        internal static TMP_Text Caption(Transform parent,string value,Vector2 anchor,float x,float y,float w,float h,int size,Color color,TextAlignmentOptions alignment=TextAlignmentOptions.Center)
        {
            var t=Box(parent,"Info",anchor,x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
            t.raycastTarget=false;t.alignment=alignment;t.fontSize=size;t.color=color;
            t.fontStyle=FontStyles.Bold;t.textWrappingMode=TextWrappingModes.NoWrap;
            t.enableAutoSizing=true;t.fontSizeMax=size;t.fontSizeMin=11;t.text=value;
            return t;
        }
        internal static Button Key(Transform parent,string name,Glyph icon,Vector2 anchor,float x,float y,float size,UnityEngine.Events.UnityAction action,bool primary=false)
        {
            var r=Box(parent,name,anchor,x,y,size,size);
            var face=Paint(r,primary?Glyph.Gold:Glyph.Teal,Color.white,true);
            var glyph=Icon(r,icon,Center,0,2,size*.59f,primary?Ink:Cream);
            glyph.name="Icon";
            var button=r.gameObject.AddComponent<Button>();button.targetGraphic=face;
            var colors=button.colors;colors.pressedColor=new Color(.68f,.8f,.77f);
            colors.disabledColor=new Color(.66f,.69f,.67f,.86f);colors.fadeDuration=.07f;button.colors=colors;
            button.navigation=new Navigation{mode=Navigation.Mode.None};
            if(action!=null)
            {
#if UNITY_EDITOR
                if(!Application.isPlaying)UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,action);
                else
#endif
                    button.onClick.AddListener(action);
            }
            return button;
        }
        internal static void SetKey(Button b,Glyph icon,bool active=false)
        {
            // Scan and dispatch have dedicated artwork in the authored HUD.
            if((icon==Glyph.Scan || icon==Glyph.Truck) && b.image.sprite!=Art(Glyph.Active) && b.image.sprite!=Art(Glyph.Teal))
            {
                b.image.color=active?Mint:Color.white;
                return;
            }
            b.image.sprite=Art(active?Glyph.Active:Glyph.Teal);
            b.transform.GetChild(0).GetComponent<Image>().sprite=Art(icon);
        }
        internal static Image Gauge(Transform parent,float y,float width,Color color)
        {
            var track=Box(parent,"Track",Center,0,y,width,10);
            Paint(track,Glyph.Round,new Color32(4,22,25,255));
            return Paint(Stretch(track,"Fill"),Glyph.Round,color);
        }
    }

    public sealed class CityHUD : MonoBehaviour
    {
        public VacuumGun vacuum;
        public SaveSystem save;
        [SerializeField] TMP_Text status,details,coins,prompt,ladderHint,truckLabel,workshopCoins,pauseInfo;
        [SerializeField] TMP_Text pauseCoins;
        [SerializeField] Image effectsMuted, musicMuted;
        [SerializeField] Button replayOpening;
        [SerializeField] Image tank,progress;
        [SerializeField] Button sendTruck,autoKey,ladderKey,soundKey,musicKey;
        [SerializeField] GameObject panel,pausePanel;
        [SerializeField] SandSurveyUI survey;
        [SerializeField] TMP_Text[] upgradeLabels=new TMP_Text[5];
        [SerializeField] Button[] purchase=new Button[5];
        readonly string[] names={"Range & width","Suction power","Tank capacity","Move speed","Truck capacity"};
        readonly string[] districts={"Residential West","City Park","Downtown","Grand Plaza"};
        [SerializeField] RectTransform safe,hud;
        internal RectTransform Controls=>hud;
        Rect lastSafe;
        bool tankHasBadge;
        RectTransform truckGuide,truckArrow;
        TMP_Text guideDistance;
        int lastMetres=-1;
        Camera guideCamera;
        float nextRefresh,oldScale;
        bool paused,oldAudio,oldBlock,oldMounted;
        FactoryInput InputState=>vacuum.original.player.input;

        void Start()
        {
            gameObject.AddComponent<CityMusic>();
            if(!FindFirstObjectByType<EventSystem>())new GameObject("City Event System",typeof(EventSystem),typeof(InputSystemUIInputModule));
            // Older sample scenes have no authored canvas.
            if(!safe)BuildLayout();
            var plate=prompt.transform.parent.GetComponent<Image>();
            tankHasBadge=plate && plate.sprite && plate.sprite.name=="Gameplay_TankPanel";
            if(save && MinerCamp.Active(save))
            {
                if(!replayOpening)
                {
                    var replay=Plate(pausePanel.transform,"Replay opening",Center,0,-270,264,48);
                    replayOpening=replay.gameObject.AddComponent<Button>();
                    replayOpening.targetGraphic=replay.GetComponent<Image>();
                    replayOpening.targetGraphic.raycastTarget=true;
                    replayOpening.navigation=new Navigation{mode=Navigation.Mode.None};
                    Caption(replay,"Replay opening",Center,0,0,248,42,22,Cream);
                }
                replayOpening.onClick.AddListener(()=>{Resume();save.PlayOpening();});
            }
            hud.gameObject.SetActive(true);
            panel.SetActive(false);
            pausePanel.SetActive(false);
            lookImage.raycastTarget=InputState.UseTouchControls;
            survey.Initialize(save,vacuum);
            if(vacuum.truck)
            {
                guideCamera=vacuum.original.player.view.GetComponent<Camera>();
                if(!guideCamera)guideCamera=Camera.main;
                truckGuide=Box(hud,"Full tank - dumper",Center,0,0,56,56);
                truckGuide.gameObject.SetActive(false);
                Paint(truckGuide,Glyph.Teal,Color.white);
                Icon(truckGuide,Glyph.Truck,Center,0,0,36,Cream);
                truckArrow=Box(truckGuide,"Direction",Center,0,0,110,110);
                truckArrow.gameObject.AddComponent<DumperArrow>().raycastTarget=false;
                var distancePlate=Box(truckGuide,"Dumper distance",Center,-70,0,78,33);
                Paint(distancePlate,Glyph.Round,Ink);
                guideDistance=Caption(distancePlate,"",Center,0,0,70,30,21,Cream);
            }
            Refresh();UpdateSafeArea();
            if(GameManager.instance)GameManager.instance.EnableLoadingScreen(false);
        }

        [SerializeField] Image lookImage;

        [ContextMenu("Create missing HUD layout")]
        public void BuildLayout()
        {
            if(safe)return;
            var canvas=new GameObject("Sandstorm HUD",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvas,gameObject.scene);
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=1;
            safe=Stretch(canvas.transform,"Safe area");
            hud=Stretch(safe,"Controls");
            var look=Stretch(hud,"Drag to look");look.anchorMin=new Vector2(.32f,0);
            lookImage=look.gameObject.AddComponent<Image>();lookImage.color=Color.clear;
            look.gameObject.AddComponent<FactoryTouchArea>().input=InputState;
            var city=Plate(hud,"District",TL,180,-65,326,98);
            Icon(city,Glyph.City,TL,37,-32,39,Amber);
            status=Caption(city,"",TL,182,-31,239,29,21,Cream,TextAlignmentOptions.Left);
            details=Caption(city,"",TL,163,-59,282,22,15,Mint,TextAlignmentOptions.Left);
            progress=Gauge(city,-29,282,Mint);
            var money=Plate(hud,"Balance",TL,96,-137,152,46);
            Icon(money,Glyph.Coin,TL,27,-22,32,Color.white);
            coins=Caption(money,"",Center,17,1,95,28,20,Amber);
            Icon(hud,Glyph.Aim,Center,0,0,34,new Color(0,0,0,.64f));
            Icon(hud,Glyph.Aim,Center,0,0,29,Cream);
            Key(hud,"Pause",Glyph.Pause,TR,-56,-55,76,Pause);
            Key(hud,"Workshop",Glyph.Upgrade,TR,-137,-55,76,TogglePanel);
            survey=gameObject.AddComponent<SandSurveyUI>();
            Key(hud,"Map",Glyph.Map,TR,-218,-55,76,survey.ToggleMap);
            if(save.burial)Key(hud,"Camp",Glyph.Tent,TR,-299,-55,76,save.player.ReturnToCamp);
            var scan=Key(hud,"Scan",Glyph.Scan,TR,-56,-141,74,survey.Highlight);
            autoKey=Key(hud,"Auto",Glyph.Manual,TR,-56,-225,74,ToggleAuto);
            var stick=Box(hud,"Move joystick",BL,137,130,188,188);
            Paint(stick,Glyph.Stick,Color.white,true);
            var joy=stick.gameObject.AddComponent<FactoryTouchArea>();joy.input=InputState;joy.isJoystick=true;joy.radius=63;
            joy.knob=Icon(stick,Glyph.Teal,Center,0,0,73,Color.white).rectTransform;
            Icon(joy.knob,Glyph.Gold,Center,0,1,43,Color.white);
            Key(hud,"Jump",Glyph.Jump,BR,-231,91,90,InputState.Jump);
            ladderKey=Key(hud,"Ladder",Glyph.Ladder,BL,93,294,89,UseLadder);
            ladderHint=Caption(hud,"",BL,185,366,334,40,16,Cream);
            var action=Key(hud,"Tool",Glyph.Dig,BR,-104,139,143,null,true);
            action.gameObject.AddComponent<CitySuctionButton>().gun=vacuum;
            var load=Plate(hud,"Tank",Bottom,0,60,352,94);
            Icon(load,Glyph.Tank,TL,33,-30,33,Amber);
            prompt=Caption(load,"",TL,193,-29,273,26,19,Cream,TextAlignmentOptions.Left);
            tank=Gauge(load,-1,309,Amber);
            truckLabel=Caption(load,"",TL,176,-67,317,24,15,Mint);
            if(vacuum.truck)
            {
                var cargo=Plate(hud,"Truck load",TL,139,-208,228,62);
                sendTruck=Key(hud,"Send truck",Glyph.Truck,TL,58,-208,80,vacuum.truck.Send);
                cargoText=Caption(cargo,"",Center,31,1,143,32,16,Cream);
            }
            BuildWorkshop();
            BuildPause();
            survey.BuildLayout(safe,vacuum,scan,hud.gameObject);
            status.name="District name";details.name="Cleaning progress";coins.name="Coins";
            prompt.name="Tank reading";truckLabel.name="Destination";ladderHint.name="Ladder hint";
            status.text=districts[0];details.text="Area 0.0%    •    City 0.00%";coins.text="0";
            tank.rectTransform.anchorMax=progress.rectTransform.anchorMax=Vector2.up;
            prompt.text="0.0 / 3,000 kg    •    Ready";truckLabel.text="Truck ahead";
            if(cargoText){cargoText.name="Cargo";cargoText.text="0 / 30,000 kg";}
            pauseInfo.text="0 / 3,000 kg    •    0 coins";
            RefreshWorkshop();
        }
        [SerializeField] TMP_Text cargoText;

        GameObject Modal(string name)
        {
            var r=Stretch(safe,name);
            r.gameObject.AddComponent<Image>().color=new Color(.015f,.055f,.07f,.72f);
            return r.gameObject;
        }
        void BuildWorkshop()
        {
            panel=Modal("Workshop panel");
            var card=Plate(panel.transform,"Equipment",Center,0,0,756,584);
            Icon(card,Glyph.Upgrade,TL,55,-51,42,Amber);
            Caption(card,"WORKSHOP",TL,201,-52,235,46,32,Cream,TextAlignmentOptions.Left);
            Icon(card,Glyph.Coin,TR,-261,-51,39,Color.white);
            workshopCoins=Caption(card,"",TR,-169,-51,146,34,23,Amber);
            Key(card,"Close",Glyph.Close,TR,-52,-52,65,TogglePanel);
            var icons=new[]{Glyph.Range,Glyph.Power,Glyph.Tank,Glyph.Speed,Glyph.Truck};
            for(int i=0;i<(vacuum.truck?5:4);i++)
            {
                int index=i;
                float y=-141-i*93;
                var row=Box(card,names[i],TL,378,y,696,84);
                row.gameObject.AddComponent<Image>().color=new Color(.02f,.10f,.11f,.55f);
                Icon(row,icons[i],Center,-302,0,52,Amber);
                Caption(row,names[i],Center,-104,15,295,30,22,Cream,TextAlignmentOptions.Left);
                upgradeLabels[i]=Caption(row,"",Center,-60,-15,385,27,16,Mint,TextAlignmentOptions.Left);
                Icon(row,Glyph.Coin,Center,153,0,32,Color.white);
                costs[i]=Caption(row,"",Center,219,0,95,32,19,Amber);
                purchase[i]=Key(row,"Purchase",Glyph.Plus,Center,303,0,68,null,true);
#if UNITY_EDITOR
                if(!Application.isPlaying)
                    UnityEditor.Events.UnityEventTools.AddIntPersistentListener(purchase[i].onClick,Purchase,index);
                else
#endif
                    purchase[i].onClick.AddListener(()=>Purchase(index));
            }
            panel.SetActive(false);
        }
        [SerializeField] TMP_Text[] costs=new TMP_Text[5];
        void BuildPause()
        {
            pausePanel=Modal("Pause panel");
            var card=Plate(pausePanel.transform,"Break",Center,0,-12,552,369);
            Icon(card,Glyph.Teal,Top,0,-3,111,Color.white);
            Icon(card,Glyph.Pause,Top,0,0,58,Amber);
            Caption(card,"PAUSED",Top,0,-91,430,60,44,Cream);
            pauseInfo=Caption(card,"",Top,0,-141,487,33,19,Mint);
            Key(card,"Main menu",Glyph.Camp,Center,-182,-64,90,ReturnToMainMenu);
            soundKey=Key(card,"Effects",Glyph.Sound,Center,-73,-64,90,ToggleEffects);
            musicKey=Key(card,"Music",Glyph.Music,Center,36,-64,90,ToggleMusic);
            Key(card,"Resume",Glyph.Play,Center,167,-64,132,Resume,true);
            pausePanel.SetActive(false);
        }
        public void ToggleAuto(){save.SetAutoVacuum(!vacuum.autoVacuum);Refresh();}
        public void UseLadder()=>save.player.Ladder.Use();
        public void ToggleEffects()=>ToggleAudio(false);
        public void ToggleMusic()=>ToggleAudio(true);
        public void Purchase(int index)
        {
            if(vacuum.upgrades.locker && index!=4)
            {
                vacuum.upgrades.locker.AskUpgrade(index);
                return;
            }
            if(index==4)vacuum.truck.Upgrade();
            else if(vacuum.upgrades.Purchase(index))save.SaveInBackground();
            Refresh();
        }
        internal bool AudioOn(bool music)
        {
            var sound=SoundController.instance;
            return sound ? (music?sound.isMusicOn:sound.isSoundOn) : PlayerPrefs.GetInt(music?"Music":"Sound",1)!=0;
        }
        void ToggleAudio(bool music)
        {
            int value=AudioOn(music)?0:1;
            var sound=SoundController.instance;
            if(sound){if(music)sound.OnMusicChanged(value);else sound.OnSoundChanged(value);}
            else PlayerPrefs.SetInt(music?"Music":"Sound",value);
            if(music)GetComponent<CityMusic>().SetMusicPreference(value!=0);
            PlayerPrefs.Save();
            AudioIcons();
        }
        void AudioIcons()
        {
            if(effectsMuted)effectsMuted.enabled=!AudioOn(false);
            else SetKey(soundKey,AudioOn(false)?Glyph.Sound:Glyph.Muted);
            if(musicMuted)musicMuted.enabled=!AudioOn(true);
            else SetKey(musicKey,AudioOn(true)?Glyph.Music:Glyph.Silent);
        }
        public void Pause()
        {
            if(paused || Time.timeScale<=0)return;
            paused=true;
            oldScale=Time.timeScale;oldAudio=AudioListener.pause;
            oldBlock=InputState.Blocked;oldMounted=InputState.LadderMounted;
            InputState.Blocked=true;InputState.LadderMounted=false;InputState.ResetTouch();
            Time.timeScale=0;AudioListener.pause=true;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            hud.gameObject.SetActive(false);
            pauseInfo.text=$"{vacuum.Stored:N0} / {vacuum.Capacity:N0} kg";
            if(pauseCoins)pauseCoins.text=$"{vacuum.upgrades.Coins:N0}";
            else pauseInfo.text+=$"     •     {vacuum.upgrades.Coins:N0} coins";
            AudioIcons();pausePanel.SetActive(true);
        }
        public void Resume()
        {
            if(!paused)return;
            paused=false;Time.timeScale=oldScale;AudioListener.pause=oldAudio;
            if(vacuum && vacuum.original && vacuum.original.player && InputState)
            {
                InputState.ResetTouch();InputState.Blocked=oldBlock;InputState.LadderMounted=oldMounted;
            }
            if(pausePanel)pausePanel.SetActive(false);
            if(hud)hud.gameObject.SetActive(true);
        }
        void LateUpdate()
        {
            if(!truckGuide)return;
            var truck=vacuum.truck;
            bool show=truck && truck.bed && guideCamera && !paused && !panel.activeSelf &&
                !survey.MapOpen && vacuum.TankFull;
            if(truckGuide.gameObject.activeSelf!=show)truckGuide.gameObject.SetActive(show);
            if(!show)return;

            var target=truck.bed.outlet ? truck.bed.outlet : truck.bed.transform;
            var screen=guideCamera.WorldToScreenPoint(target.position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hud,screen,null,out var p);
            var half=hud.rect.size*.5f;
            // Stay clear of the top controls, thumb areas and bottom tank panel.
            float x=Mathf.Max(80,half.x-195), y=Mathf.Max(60,half.y-166);
            Vector2 dir;
            if(screen.z>0 && Mathf.Abs(p.x)<=x && Mathf.Abs(p.y)<=y)
            {
                // Offset the badge so the intake and crosshair stay unobstructed.
                dir=p.y+82<=y ? Vector2.down : Vector2.up;
                truckGuide.anchoredPosition=p-dir*82;
            }
            else
            {
                // Behind-camera projection mirrors left and right. Use the camera bearing instead.
                if(screen.z<=0)
                {
                    var delta=target.position-guideCamera.transform.position;
                    p=Vector3.Dot(delta,guideCamera.transform.right)<0 ? Vector2.left : Vector2.right;
                }
                dir=p.normalized;
                truckGuide.anchoredPosition=dir/Mathf.Max(Mathf.Max(Mathf.Abs(dir.x)/x,Mathf.Abs(dir.y)/y),.0001f);
            }
            truckArrow.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
            // Keep the text upright on the side away from the pointer.
            guideDistance.transform.parent.localPosition=new Vector3(dir.x<-.2f?70:-70,0,0);
            int metres=Mathf.RoundToInt(Vector3.Distance(vacuum.original.player.view.transform.position,target.position));
            if(metres!=lastMetres)
            {
                guideDistance.SetText("{0} m",metres);
                lastMetres=metres;
            }
        }
        void OnDisable(){if(paused)Resume();}
        void Update()
        {
            if(!status || (save && save.Opening))return;
#if UNITY_EDITOR
            // The touch preview switch can change after the HUD has started.
            if(lookImage.raycastTarget!=InputState.UseTouchControls)lookImage.raycastTarget=InputState.UseTouchControls;
#endif
            UpdateSafeArea();
            var kb=Keyboard.current;
            if(save && save.Tutorial && save.Tutorial.Modal)return;
            if(kb!=null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
            {
                if(paused)Resume();
                else if(panel.activeSelf)TogglePanel();
                else if(survey.MapOpen)survey.CloseMap();
                else if(Application.isMobilePlatform || kb.pKey.wasPressedThisFrame)Pause();
            }
            if(!paused && Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.2f;Refresh();}
        }
        void UpdateSafeArea()
        {
            if(lastSafe==Screen.safeArea)return;
            lastSafe=Screen.safeArea;
            var resolution=new Vector2(Screen.width,Screen.height);
            safe.anchorMin=lastSafe.position/resolution;safe.anchorMax=(lastSafe.position+lastSafe.size)/resolution;
        }
        int lastDistrict;
        void Refresh()
        {
            double initial=0,remaining=0,zoneInitial=0,zoneRemaining=0;
            // Losing the ray for one frame must not reset the HUD to Residential West.
            if(vacuum.Target)lastDistrict=vacuum.Target.district;
            int district=lastDistrict;
            foreach(var s in save.surfaces)
            {
                initial+=s.InitialMass;remaining+=s.RemainingMass;
                if(s.district==district){zoneInitial+=s.InitialMass;zoneRemaining+=s.RemainingMass;}
            }
            if(save.burial){initial+=save.burial.InitialMass;remaining+=save.burial.RemainingMass;}
            float total=initial>0?(float)(1-remaining/initial):0,zone=zoneInitial>0?(float)(1-zoneRemaining/zoneInitial):0;
            var player=vacuum.original.player;
            bool digging=vacuum.BurialTarget && save.burial;
            status.text=digging?"Buried City":districts[district];
            details.text=digging?$"City {total:P2}    •    Depth {save.burial.SurfaceHeight(player.transform.position)-save.burial.excavationFloor:F1} m"
                :$"Area clearance: <color=#FFCB63>{zone:P1}</color>      City clearance: <color=#FFCB63>{total:P2}</color>";
            progress.rectTransform.anchorMax=new Vector2(Mathf.Clamp01(digging?total:zone),1);
            coins.text=vacuum.upgrades.Coins.ToString("N0");
            if(vacuum.upgrades.locker)vacuum.upgrades.locker.RefreshFocus();
            tank.rectTransform.anchorMax=new Vector2(Mathf.Clamp01(vacuum.Stored/vacuum.Capacity),1);
            var mode=vacuum.State;
            string reading=mode==VacuumGun.Mode.Full
                ? $"Unload {vacuum.Stored:N0} kg"
                : $"Tank capacity: {vacuum.Stored:N1} / {vacuum.Capacity:N0} kg";
            if(vacuum.upgrades.locker && vacuum.Stored>vacuum.Capacity)
            {
                prompt.color=Amber;
                reading=$"{vacuum.Stored:N0} kg carried  •  {vacuum.Stored-vacuum.Capacity:N0} over capacity";
            }
            else prompt.color=Color.white;
            if(tankHasBadge)
            {
                // The badge centre is 87% across the text box. Reserve its width even for overflow messages.
                int size=reading.Length<=32?88:reading.Length<=37?76:60;
                string offset=mode==VacuumGun.Mode.Full?"-1.2":mode==VacuumGun.Mode.Ready?"-1.5":"-2.1";
                prompt.text=$"<size={size}%>{reading}</size><pos=87%><space={offset}em><mspace=0.6em><color=#10343B>{mode}</color></mspace>";
            }
            else prompt.text=$"{reading}    •    {mode}";
            SetKey(autoKey,vacuum.autoVacuum?Glyph.Auto:Glyph.Manual,vacuum.autoVacuum);
            var ladder=save.player.Ladder;
            bool show=ladder && ladder.CanUse;
            ladderKey.gameObject.SetActive(show);
            ladderHint.text=show && ladder.IsPlaced?ladder.Message:"";
            if(show)SetKey(ladderKey,ladder.IsClimbing?Glyph.Dismount:ladder.IsPlaced?Glyph.Mount:Glyph.Ladder,ladder.IsClimbing);
            var target=vacuum.NearestBin();
            if(target)
            {
                var delta=target.outlet ? target.outlet.position-player.view.transform.position
                                        : target.transform.position-player.transform.position;
                var local=player.view.transform.InverseTransformDirection(delta);
                string dir=local.z<0?"behind":local.x>2?"right":local.x<-2?"left":"ahead";
                var truck=vacuum.truck;
                string destination=truck?(target==truck.machine?"Machine":"Truck"):"Drop-off";
                string state=truck && target==truck.bed ? (truck.NeedsClearView?"Look away to reroute":truck.Waiting?"Waiting for route":truck.Status):"";
                truckLabel.text=$"{destination} {dir}   {Mathf.RoundToInt(delta.magnitude)} m    {state}";
                if(truck)
                {
                    sendTruck.interactable=truck.CanSend;
                    SetKey(sendTruck,Glyph.Truck,truck.CanSend);
                    cargoText.text=$"{truck.Cargo:N0} / {truck.Capacity:N0} kg";
                }
            }
            if(vacuum.upgrades.locker && vacuum.Stored>vacuum.Capacity && vacuum.truck)
            {
                var delta=player.view.transform.InverseTransformDirection(vacuum.truck.machine.transform.position-player.view.transform.position);
                truckLabel.text=$"Intake  •  {(delta.z<0?"behind":delta.x>2?"right":delta.x<-2?"left":"ahead")}   {delta.magnitude:N0} m";
            }
            if(panel.activeSelf)RefreshWorkshop();
        }
        void RefreshWorkshop()
        {
            var u=vacuum.upgrades;
            workshopCoins.text=coins.text;
            if(u.locker){u.locker.RefreshRows();return;}
            for(int i=0;i<purchase.Length;i++)
            {
                if(!purchase[i])continue;
                var truck=vacuum.truck;
                int price=i==4?truck.NextCost:u.levels[i]>=u.tool.maximumLevel?0:u.Cost(i);
                costs[i].text=price==0?"MAX":price.ToString("N0");
                purchase[i].interactable=price>0 && u.Coins>=price;
                string info=i==4?$"{truck.Capacity:N0} kg":"Level "+u.levels[i];
                if(i==4 && price>0)info+=$"   →   {truck.Capacity+truck.baseCapacity:N0} kg";
                if(i==2)info+=$"   •   {vacuum.Capacity:N0} kg";
                if(i==1)
                {
                    int tier=u.VacuumTier;
                    int unlock=tier==0?UpgradeManager.FirstVacuumLevel:tier==1?UpgradeManager.WideLevel:UpgradeManager.DiscLevel;
                    info+=tier<3?$"   •   Gun {tier+1} at level {unlock}  ({u.TankCapacity(tier+1):N0} kg)":"   •   Gun 3 equipped";
                }
                upgradeLabels[i].text=info;
            }
        }
        public void TogglePanel()
        {
            if(save.player.Ladder && save.player.Ladder.IsClimbing)return;
            bool open=!panel.activeSelf;
            if(vacuum.upgrades.locker)vacuum.upgrades.locker.SetPanel(open);
            // Release held pointers before showing the HUD behind the modal.
            if(open)hud.gameObject.SetActive(false);
            panel.SetActive(open);
            if(hud.TryGetComponent<CanvasGroup>(out var controls))
            {
                controls.interactable=controls.blocksRaycasts=!open;
                hud.gameObject.SetActive(true);
            }
            else hud.gameObject.SetActive(!open);
            InputState.Blocked=open;InputState.ResetTouch();
            if(open)Refresh();
        }
        public void ReturnToMainMenu()
        {
            save.Save();
            Resume();
            InputState.Blocked=true;
            Time.timeScale=1;AudioListener.pause=false;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
    }
}
