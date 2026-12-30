#if UNITY_EDITOR || (DEVELOPMENT_BUILD && SAND_DEVICE_TESTS)
#define SAND_AD_TIMER_PREVIEW
#endif
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using TMPro;
using AdsMediation;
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
        internal static TMP_Text SetTab(Image frame,bool selected,Sprite gold,Sprite brown)
        {
            // Compensate for different nine-slice borders in the two source sprites.
            if(gold && brown)
            {
                frame.sprite=selected?gold:brown;
                frame.pixelsPerUnitMultiplier=(selected?1650f:990f)/Mathf.Max(1f,frame.rectTransform.rect.height);
                frame.color=Color.white;
            }
            var label=frame.GetComponentInChildren<TMP_Text>(true);
            label.color=selected?new Color32(56,25,3,255):new Color32(255,242,222,255);
            return label;
        }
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
                b.image.color=active?new Color32(255,203,95,255):Color.white;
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
        internal RectTransform CoinTarget=>coins.transform.parent.Find("Coin") as RectTransform ?? coins.rectTransform;
        [SerializeField] TMP_Text pauseCoins;
        float displayedPauseCoins;
        internal bool IsPaused => paused;
        [SerializeField] Button replayOpening;
        [SerializeField] Image tank,progress;
        [SerializeField] Button sendTruck,autoKey,ladderKey;
        [SerializeField] Sprite truckGuideFrame,truckGuideIcon,toolGuideSprite;
        [SerializeField] Sprite autoOffSprite,autoOnSprite,ladderPlaceSprite,ladderPlacedSprite;
        [SerializeField] GameObject panel,pausePanel;
        [SerializeField] GameplayStore store;
        [SerializeField] SandSurveyUI survey;
        [SerializeField] TMP_Text[] upgradeLabels=new TMP_Text[5];
        [SerializeField] Button[] purchase=new Button[5];
        readonly string[] names={"Range & width","Suction power","Tank capacity","Move speed","Truck capacity"};
        readonly string[] districts={"Residential West","City Park","Downtown","Grand Plaza"};
        [SerializeField] RectTransform safe,hud;
        internal RectTransform Controls=>hud;
        Rect lastSafe;
        Vector2 lastHudArea;
        bool tankHasBadge;
        [SerializeField] TMP_Text tankMode,tripState;
        [SerializeField] Image tripLight,autoIcon,ladderIcon;
        RectTransform truckGuide,truckArrow;
        enum HandPrompt { None, HoldButton, TapButton, JoystickDrag, LookSwipe }
        [SerializeField] Button baseKey,returnKey;
        Button toolKey;
        RectTransform joystickRect,toolGuidePanel;
        [SerializeField] Image moveArea;
        TMP_Text toolGuideTitle,toolGuideBody;
        Image toolHandPointer,toolPressRing;
        UnityEngine.UI.Outline toolButtonHighlight;
        Graphic highlightedGraphic;
        bool toolTutorialArmed,holdReadyToComplete,dumpTutorialPending,dumpingForTutorial;
        float holdElapsed,autoTutorialElapsed,autoPauseUntil,dumpElapsed,feedbackUntil;
        string feedbackTitle,feedbackBody;
        const int TutHoldBit=1,TutAutoBit=2,TutDumpBit=4;
        readonly Vector3[] tutCorners=new Vector3[4];
        void RefreshReturnButtons()
        {
            if(!returnKey)return;
            var campaign=save.campaign;
            bool site=vacuum.truck && campaign &&
                ((campaign.Ready && campaign.HasPin && campaign.Active) || campaign.FinalPending) &&
                !InputState.Blocked && save.player.CanReturn;
            if(baseKey && baseKey.gameObject.activeSelf==site)baseKey.gameObject.SetActive(!site);
            if(returnKey.gameObject.activeSelf!=site)returnKey.gameObject.SetActive(site);
        }
        Image ladderPlate;
        float ladderIntroUntil;
        bool ladderIntroduced;
        TMP_Text guideDistance;
        int lastMetres=-1;
        Camera guideCamera;
        float nextRefresh,oldScale,adsTimer;
#if SAND_AD_TIMER_PREVIEW
        [SerializeField, Tooltip("Show the interstitial timer for testing.")]
        bool showAdTimerForTesting=false;
        TMP_Text adTimerLabel;
        int adSecondsLeft, lastAdSeconds=int.MinValue;
#endif
        bool paused,oldAudio,oldBlock,oldMounted,oldHudVisible;
        [SerializeField] GameObject adCountdownOverlay;
        [SerializeField] TMP_Text adCountdownText;
        CitySuctionButton suctionButton;
        bool adInputLocked, blockedBeforeAd;
        int displayedAdCountdown;
        FactoryInput InputState=>vacuum.original.player.input;

        void Start()
        {
            gameObject.AddComponent<CityMusic>();
            if(!FindFirstObjectByType<EventSystem>())new GameObject("City Event System",typeof(EventSystem),typeof(InputSystemUIInputModule));
            // Older sample scenes have no authored canvas.
            if(!safe)BuildLayout();
            // Share the button's anchor so the gap stays fixed as the safe area changes.
            var keyRect=(RectTransform)ladderKey.transform;
            var hintRect=ladderHint.rectTransform;
            const float hintWidth=332f, gap=14f;
            var hintCenter=keyRect.anchoredPosition+new Vector2(keyRect.rect.xMax+gap+hintWidth*.5f,keyRect.rect.center.y);
            hintRect.anchorMin=hintRect.anchorMax=keyRect.anchorMin;
            hintRect.pivot=Center;
            hintRect.anchoredPosition=hintCenter;
            hintRect.sizeDelta=new Vector2(hintWidth-20,66);
            var backing=Box(hintRect.parent,"Ladder guidance",keyRect.anchorMin,hintCenter.x,hintCenter.y,hintWidth,76);
            backing.SetSiblingIndex(ladderHint.transform.GetSiblingIndex());
            ladderPlate=backing.gameObject.AddComponent<Image>();
            ladderPlate.raycastTarget=false;
            ladderPlate.color=new Color(.19f,.095f,.04f,.92f);
            ladderPlate.enabled=false;
            ladderHint.raycastTarget=false;
            ladderHint.textWrappingMode=TextWrappingModes.Normal;
            ladderHint.enableAutoSizing=true;
            ladderHint.fontSizeMin=12;
            ladderHint.fontSizeMax=21;
            ladderHint.overflowMode=TextOverflowModes.Truncate;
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
            if(adCountdownOverlay)adCountdownOverlay.SetActive(false);
            var suctionBtn=GetComponentInChildren<CitySuctionButton>(true);
            if(!suctionBtn && hud)
            {
                var toolNode=hud.Find("Tool");
                if(toolNode)suctionBtn=toolNode.GetComponent<CitySuctionButton>();
            }
            suctionButton=suctionBtn;
            toolKey=suctionBtn?suctionBtn.GetComponent<Button>():null;
            if(hud)joystickRect=hud.Find("Move joystick") as RectTransform;
            if(joystickRect && joystickRect.TryGetComponent<FactoryTouchArea>(out var stick))
            {
                // Preserve the authored touch zone. Only generated HUDs need a fallback.
                if(!moveArea)
                {
                    var zone=Stretch(hud,"Drag to move");
                    zone.anchorMax=new Vector2(.5f,1);
                    zone.SetSiblingIndex(lookImage.transform.GetSiblingIndex()+1);
                    moveArea=zone.gameObject.AddComponent<Image>();
                    moveArea.color=Color.clear;
                    zone.gameObject.AddComponent<FloatingMoveArea>().stick=stick;
                }
                moveArea.raycastTarget=InputState.UseTouchControls;
                joystickRect.GetComponent<Image>().raycastTarget=!InputState.UseTouchControls;
            }
            lookImage.raycastTarget=InputState.UseTouchControls;
            survey.Initialize(save,vacuum);
            if(vacuum.truck)
            {
                if(!returnKey && baseKey)
                {
                    returnKey=Key(hud,"Return to site",Glyph.City,TR,-299,-55,76,null);
                    returnKey.gameObject.SetActive(false);
                }
                if(returnKey)
                {
                    returnKey.onClick.AddListener(save.player.ReturnToSite);
                    returnKey.onClick.AddListener(RefreshReturnButtons);
                }
                if(baseKey)baseKey.onClick.AddListener(RefreshReturnButtons);
                guideCamera=vacuum.original.player.view.GetComponent<Camera>();
                if(!guideCamera)guideCamera=Camera.main;
                truckGuide=Box(hud,"Full tank - dumper",Center,0,0,84,84);
                truckGuide.gameObject.SetActive(false);
                var frame=truckGuide.gameObject.AddComponent<Image>();
                frame.sprite=truckGuideFrame?truckGuideFrame:Art(Glyph.Teal);
                frame.preserveAspect=true;
                frame.raycastTarget=false;
                var truckIcon=Box(truckGuide,"Truck",Center,0,13,47,30).gameObject.AddComponent<Image>();
                truckIcon.sprite=truckGuideIcon?truckGuideIcon:Art(Glyph.Truck);
                truckIcon.preserveAspect=true;
                truckIcon.raycastTarget=false;
                truckArrow=Box(truckGuide,"Direction",Center,0,0,176,176);
                truckArrow.gameObject.AddComponent<DumperArrow>().raycastTarget=false;
                guideDistance=Caption(truckGuide,"",Center,0,-16,64,26,21,Color.white);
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
            if(save.burial)baseKey=Key(hud,"Return to base",Glyph.Tent,TR,-299,-55,76,save.player.ReturnToCamp);
            var scan=Key(hud,"Scan",Glyph.Scan,TR,-56,-141,74,survey.Highlight);
            autoKey=Key(hud,"Auto",Glyph.Manual,TR,-56,-225,74,ToggleAuto);
            var stick=Box(hud,"Move joystick",BL,137,130,188,188);
            Paint(stick,Glyph.Stick,Color.white,true);
            var joy=stick.gameObject.AddComponent<FactoryTouchArea>();joy.input=InputState;joy.isJoystick=true;joy.radius=63;
            joy.knob=Icon(stick,Glyph.Teal,Center,0,0,73,Color.white).rectTransform;
            Icon(joy.knob,Glyph.Gold,Center,0,1,43,Color.white);
            Key(hud,"Jump",Glyph.Jump,BR,-250,189,80,InputState.Jump);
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
            Caption(card,"UPGRADES",TL,201,-52,235,46,32,Cream,TextAlignmentOptions.Left);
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
            Key(card,"Store",Glyph.Coin,Center,-73,-64,90,OpenPauseStore);
            Key(card,"Settings",Glyph.Menu,Center,36,-64,90,OpenPauseSettings);
            Key(card,"Resume",Glyph.Play,Center,167,-64,132,Resume,true);
            pausePanel.SetActive(false);
        }
        public void ToggleAuto()
        {
            save.SetAutoVacuum(!vacuum.autoVacuum);
            FactoryUIAudio.Switch(vacuum.autoVacuum);
            OnAutoButtonToggled();
            Refresh();
        }
        public void UseLadder()
        {
            save.player.Ladder.Use();
            RefreshLadder();
        }

        internal Vector2 AvoidLadderHint(Vector2 position)
        {
            if(!ladderHint.gameObject.activeInHierarchy || string.IsNullOrEmpty(ladderHint.text))return position;
            var hint=ladderHint.rectTransform;
            var bounds=hint.rect;
            var center=(Vector2)hint.localPosition+bounds.center;
            const float clearance=36;
            if(Mathf.Abs(position.y-center.y)<bounds.height*.5f+clearance)
                position.x=Mathf.Max(position.x,center.x+bounds.width*.5f+clearance);
            return position;
        }
        public void OpenPauseStore()
        {
            // The gameplay cart and the pause menu share this scene binding.
            if(store)store.Open();
        }
        public void OpenPauseSettings()
        {
            if(paused && GameManager.instance)GameManager.instance.OnPressSettings();
        }
        public void Purchase(int index)
        {
            if(vacuum.upgrades.locker)
            {
                vacuum.upgrades.locker.AskUpgrade(index);
                return;
            }
            bool upgraded=index==4?vacuum.truck.Upgrade():vacuum.upgrades.Purchase(index);
            if(upgraded)
            {
                if(index!=4)save.SaveInBackground();
                FactoryUIAudio.UpgradeSucceeded();
            }
            Refresh();
        }
        internal bool AudioOn(bool music)
        {
            var sound=SoundController.instance;
            return sound ? (music?sound.isMusicOn:sound.isSoundOn) : PlayerPrefs.GetInt(music?"Music":"Sound",1)!=0;
        }
        void RefreshPauseInfo()
        {
            displayedPauseCoins=vacuum.upgrades.Coins;
            pauseInfo.text=$"{vacuum.Stored:N0} / {vacuum.Capacity:N0} kg";
            if(pauseCoins)pauseCoins.text=displayedPauseCoins.ToString("N0");
            else pauseInfo.text+=$"     •     {displayedPauseCoins:N0} coins";
        }
        public void Pause()
        {
            if(adInputLocked || paused || Time.timeScale<=0)return;
            PauseGameplay();
            RefreshPauseInfo();
            pausePanel.SetActive(true);
        }
        internal void PauseGameplay()
        {
            paused=true;
            oldScale=Time.timeScale;oldAudio=AudioListener.pause;
            oldBlock=InputState.Blocked;oldMounted=InputState.LadderMounted;
            InputState.Blocked=true;InputState.LadderMounted=false;InputState.ResetTouch();
            Time.timeScale=0;AudioListener.pause=true;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            oldHudVisible=hud.gameObject.activeSelf;
            hud.gameObject.SetActive(false);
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
            if(hud)hud.gameObject.SetActive(oldHudVisible);
        }
        void LateUpdate()
        {
#if SAND_AD_TIMER_PREVIEW
            UpdateAdTimerLabel();
#endif
            UpdateTruckGuide();
            UpdateToolTutorial();
        }
        void UpdateTruckGuide()
        {
            if(!truckGuide)return;
            var truck=vacuum.truck;
            bool show=truck && truck.bed && guideCamera && !paused && !panel.activeSelf &&
                !survey.MapOpen && vacuum.TankFull && !vacuum.DumpTarget &&
                truck.CanLoad && !MinerCamp.Contains(save.player.player.transform.position);
            Vector3 targetPosition=default;
            float distance=0f;
            if(show)
            {
                var target=truck.bed.outlet ? truck.bed.outlet : truck.bed.transform;
                targetPosition=target.position;
                distance=Vector3.Distance(vacuum.original.player.view.transform.position,targetPosition);
                // Match the current gun's reach, including range upgrades.
                show=distance>=vacuum.Range-.00005f;
            }
            if(truckGuide.gameObject.activeSelf!=show)truckGuide.gameObject.SetActive(show);
            if(!show)return;

            var screen=guideCamera.WorldToScreenPoint(targetPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hud,screen,null,out var p);
            var half=hud.rect.size*.5f;
            // Stay clear of the top controls, thumb areas and bottom tank panel.
            float x=Mathf.Max(80,half.x-275);
            float row=-Mathf.Min(72,half.y*.2f);
            // Behind-camera projection mirrors left and right. Use the camera bearing instead.
            if(screen.z<=0)
            {
                var delta=targetPosition-guideCamera.transform.position;
                p=new Vector2(Vector3.Dot(delta,guideCamera.transform.right)<0 ? -half.x : half.x,row);
            }
            // Keep the pointer clear of the intake, and the badge below the radio caption.
            float side=p.x<0?-1:1;
            float badgeX=Mathf.Clamp(p.x,-x,x);
            if(Mathf.Abs(p.y-row)<110 && Mathf.Abs(p.x-badgeX)<112)
                badgeX=p.x-side*112;
            var badge=new Vector2(badgeX,row);
            truckGuide.anchoredPosition=badge;
            var dir=p-badge;
            truckArrow.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(dir.y,dir.x)*Mathf.Rad2Deg);
            int metres=Mathf.RoundToInt(distance);
            if(metres!=lastMetres)
            {
                guideDistance.SetText("{0} m",metres);
                lastMetres=metres;
            }
        }
        void OnEnable()
        {
            AdsMediationManager.OnInterstitialTriggered+=ResetAdsTimer;
            AdsMediationManager.OnRewardedVideoCompleted+=ResetAdsTimer;
        }
        void OnDisable()
        {
#if SAND_AD_TIMER_PREVIEW
            if(adTimerLabel)adTimerLabel.transform.parent.gameObject.SetActive(false);
#endif
            AdsMediationManager.OnInterstitialTriggered-=ResetAdsTimer;
            AdsMediationManager.OnRewardedVideoCompleted-=ResetAdsTimer;
            SetAdInputLock(false);
            SetAdCountdown(0);
            ClearToolTutorialVisuals();
            if(paused)Resume();
        }
        void OnDestroy()
        {
            if(adCountdownOverlay)Destroy(adCountdownOverlay);
            ClearToolTutorialVisuals();
            if(toolGuidePanel)Destroy(toolGuidePanel.gameObject);
            if(toolPressRing)Destroy(toolPressRing.gameObject);
            if(toolHandPointer)Destroy(toolHandPointer.gameObject);
        }
        public void ResetAdsTimer()
        {
            adsTimer=0f;
#if SAND_AD_TIMER_PREVIEW
            adSecondsLeft=-1;
#endif
            SetAdCountdown(0);
        }
        void SetAdInputLock(bool locked)
        {
            if(adInputLocked==locked)return;
            adInputLocked=locked;
            if(!vacuum || !vacuum.original || !vacuum.original.player || !InputState)return;
            if(locked)
            {
                blockedBeforeAd=InputState.Blocked;
                InputState.Blocked=true;
                vacuum.CancelToolInput();
                // Release existing pointer captures and reset pressed button visuals.
                if(hud && hud.gameObject.activeSelf)
                {
                    hud.gameObject.SetActive(false);
                    hud.gameObject.SetActive(true);
                }
                if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            }
            else InputState.Blocked=blockedBeforeAd;
            InputState.ResetTouch();
        }
        void SetAdCountdown(int countdown)
        {
            var ads=AdsMediationManager.instance;
            bool showing=adInputLocked && ads && ads.IsInterstitialShowing;
            SetAdInputLock(showing || countdown==1);
            if(countdown<=0)
            {
                if(adCountdownOverlay)adCountdownOverlay.SetActive(showing);
                if(showing && adCountdownText)adCountdownText.text="";
                displayedAdCountdown=0;
                return;
            }
            if(!adCountdownOverlay)CreateAdCountdownOverlay();
            // Keep new taps and existing holds available until the final second.
            if(displayedAdCountdown!=countdown)
            {
                var backdrop=adCountdownOverlay.transform.Find("Backdrop");
                if(backdrop && backdrop.TryGetComponent<Image>(out var image))image.raycastTarget=adInputLocked;
                if(suctionButton)suctionButton.CountdownBackdrop=backdrop;
                adCountdownText.textWrappingMode=TextWrappingModes.NoWrap;
                adCountdownText.text=$"DISPLAY AD IN <size=105%><color=#F2FF5C>{countdown}</color></size>";
                displayedAdCountdown=countdown;
            }
            adCountdownOverlay.SetActive(true);
        }
        void CreateAdCountdownOverlay()
        {
            adCountdownOverlay=new GameObject("AdCountdownOverlay",typeof(RectTransform),typeof(Canvas),
                typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas=adCountdownOverlay.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting=true;
            canvas.sortingOrder=30000;
            var scaler=adCountdownOverlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);
            scaler.matchWidthOrHeight=.5f;

            var backdrop=new GameObject("Backdrop",typeof(RectTransform),typeof(Image));
            backdrop.transform.SetParent(adCountdownOverlay.transform,false);
            var backgroundRect=(RectTransform)backdrop.transform;
            backgroundRect.anchorMin=Vector2.zero;
            backgroundRect.anchorMax=Vector2.one;
            backgroundRect.offsetMin=backgroundRect.offsetMax=Vector2.zero;
            var background=backdrop.GetComponent<Image>();
            background.color=new Color(0,0,0,.25f);
            background.raycastTarget=true;

            var label=new GameObject("Countdown",typeof(RectTransform),typeof(TextMeshProUGUI));
            label.transform.SetParent(adCountdownOverlay.transform,false);
            adCountdownText=label.GetComponent<TextMeshProUGUI>();
            if(status && status.font)adCountdownText.font=status.font;
            adCountdownText.fontSize=60;
            adCountdownText.fontStyle=FontStyles.Bold;
            adCountdownText.color=Color.white;
            adCountdownText.alignment=TextAlignmentOptions.Center;
            adCountdownText.raycastTarget=false;
            var textRect=adCountdownText.rectTransform;
            textRect.anchorMin=new Vector2(.1f,.3f);
            textRect.anchorMax=new Vector2(.9f,.7f);
            textRect.offsetMin=textRect.offsetMax=Vector2.zero;
        }
#if SAND_AD_TIMER_PREVIEW
        void UpdateAdTimerLabel()
        {
            // -1 hides the label. Zero means the countdown is waiting for ad availability.
            bool visible=showAdTimerForTesting && adSecondsLeft>=0 && hud && hud.gameObject.activeInHierarchy;
            if(!visible && !adTimerLabel)return;
            if(!adTimerLabel)
            {
                var plate=Plate(hud,"Ad timer (testing)",TL,252,-188,182,42);
                adTimerLabel=Caption(plate,"",Center,0,0,162,30,21,Amber);
                if(status && status.font)adTimerLabel.font=status.font;
                lastAdSeconds=int.MinValue;
            }
            var root=adTimerLabel.transform.parent.gameObject;
            if(root.activeSelf!=visible)root.SetActive(visible);
            if(!visible || lastAdSeconds==adSecondsLeft)return;
            lastAdSeconds=adSecondsLeft;
            adTimerLabel.text=adSecondsLeft==0 ? "AD WAITING" :
                $"AD IN {adSecondsLeft/60:00}:{adSecondsLeft%60:00}";
        }
#endif
        void UpdateAdsTimer()
        {
            var ads=AdsMediationManager.instance;
            if(!ads || ads.isAdsRemoved || paused || Time.timeScale<=0 || panel.activeSelf ||
               (survey && survey.MapOpen) || (save && save.Tutorial && !save.Tutorial.CampaignOpen) ||
               (save && save.player && save.player.Ladder && save.player.Ladder.IsClimbing))
            {
                SetAdCountdown(0);
                return;
            }
            float interval=GameManager.instance?GameManager.instance.inGameAdsTimer:180f;
            int difference=Mathf.CeilToInt(interval-adsTimer);
            if(difference>5)
            {
#if SAND_AD_TIMER_PREVIEW
                adSecondsLeft=difference;
#endif
                adsTimer+=Time.deltaTime;
                SetAdCountdown(0);
            }
            else if(ads.CanShowInterstitial())
            {
                adsTimer+=Time.deltaTime;
                if(difference<1)
                {
                    adsTimer=0f;
                    InputState.ResetTouch();
                    try { ads.ShowInterstitial(); }
                    finally { SetAdCountdown(0); }
                }
                else SetAdCountdown(difference);
            }
            else
            {
#if SAND_AD_TIMER_PREVIEW
                adSecondsLeft=0;
#endif
                SetAdCountdown(0);
            }
        }
        void Update()
        {
#if SAND_AD_TIMER_PREVIEW
            adSecondsLeft=-1;
#endif
            if(adInputLocked && displayedAdCountdown==0)
            {
                SetAdCountdown(0);
                if(adInputLocked)return;
            }
            if(!status || (save && save.Opening)){SetAdCountdown(0);HideToolTutorial();return;}
#if UNITY_EDITOR
            // The touch preview switch can change after the HUD has started.
            if(lookImage.raycastTarget!=InputState.UseTouchControls)
            {
                lookImage.raycastTarget=InputState.UseTouchControls;
                if(moveArea)
                {
                    moveArea.raycastTarget=InputState.UseTouchControls;
                    joystickRect.GetComponent<Image>().raycastTarget=!InputState.UseTouchControls;
                }
            }
#endif
            UpdateSafeArea();
            var kb=Keyboard.current;
            if(paused && displayedPauseCoins!=vacuum.upgrades.Coins)RefreshPauseInfo();
            if(paused && GameManager.instance && GameManager.instance.SettingPanel.activeInHierarchy)
            {
                if(kb!=null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
                    GameManager.instance.OnCloseSetting();
                SetAdCountdown(0);
                HideToolTutorial();
                return;
            }
            if(store && store.gameObject.activeSelf)
            {
                if(kb!=null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))store.Close();
                SetAdCountdown(0);
                HideToolTutorial();
                return;
            }
            if(save && save.Tutorial && save.Tutorial.Modal){SetAdCountdown(0);HideToolTutorial();return;}
            if(!adInputLocked && kb!=null && (kb.escapeKey.wasPressedThisFrame || kb.pKey.wasPressedThisFrame))
            {
                if(paused)Resume();
                else if(panel.activeSelf)TogglePanel();
                else if(survey.MapOpen)survey.CloseMap();
                else if(Application.isMobilePlatform || kb.pKey.wasPressedThisFrame)Pause();
            }
            if(!paused && Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.2f;Refresh();}
            UpdateAdsTimer();
        }
        bool ReadyForToolTutorial()
        {
            if(!save || !vacuum || !hud || !hud.gameObject.activeInHierarchy || save.Opening || paused || Time.timeScale<=0)return false;
            if(panel && panel.activeSelf)return false;
            if(store && store.gameObject.activeSelf)return false;
            if(survey && survey.MapOpen)return false;
            if(save.Tutorial && (save.Tutorial.Modal || !save.Tutorial.CampaignOpen))return false;
            if(vacuum.AwaitingIssue)return false;
            if(save.player && save.player.Ladder && save.player.Ladder.IsClimbing)return false;
            var view=vacuum.original && vacuum.original.player ? vacuum.original.player.view : null;
            if(view && OutpostTutorial.Inside(view.transform.position))return false;
            return true;
        }
        bool NearCleanableSand()
        {
            if(vacuum.SandCircleVisible)return true;
            var view=vacuum.original && vacuum.original.player ? vacuum.original.player.view : null;
            if(!view)return false;
            Vector3 eyePos=view.transform.position;
            if(MinerCamp.Protected(eyePos))return false;
            if(save.Tutorial)
            {
                var goal=save.Tutorial.Goal;
                Vector2 d=new(eyePos.x-goal.x,eyePos.z-goal.z);
                if(d.sqrMagnitude<=12f*12f)return true;
            }
            var active=save.campaign && save.campaign.HasPin?save.campaign.Active:null;
            return active!=null && active.Contains(eyePos,6f);
        }
        void OnAutoButtonToggled()
        {
            if(!save || !vacuum || vacuum.AwaitingIssue)return;
            if((save.ToolTutorialMask & TutAutoBit)==0 && (toolTutorialArmed || (save.ToolTutorialMask & TutHoldBit)!=0))
            {
                save.CompleteToolTutorial(TutAutoBit);
                ShowToolFeedback(vacuum.autoVacuum?"AUTO VACUUM ON":"AUTO VACUUM OFF",
                    vacuum.autoVacuum?"Collecting sand without holding. Tap Auto again to stop."
                                      :"Back to press-and-hold manual vacuum.",2.2f);
            }
        }
        void ShowToolFeedback(string title,string body,float duration)
        {
            feedbackTitle=title;
            feedbackBody=body;
            feedbackUntil=Time.time+duration;
            autoPauseUntil=Mathf.Max(autoPauseUntil,feedbackUntil);
        }
        void EnsureToolTutorialUI()
        {
            if(toolGuidePanel)return;
            var districtImg=status && status.transform.parent?status.transform.parent.GetComponent<Image>():null;
            var panelRect=Box(hud,"Tool tutorial",TL,15.5f,-204f,374f,92f);
            panelRect.pivot=new Vector2(0f,1f);
            var bg=panelRect.gameObject.AddComponent<Image>();
            var guideSprite=toolGuideSprite?toolGuideSprite:(districtImg && districtImg.sprite?districtImg.sprite:Art(Glyph.Panel));
            bg.sprite=guideSprite;
            bg.type=Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier=toolGuideSprite?10f:(districtImg && districtImg.sprite?2.4f:1.45f);
            bg.color=new Color(1f,1f,1f,.95f);
            bg.raycastTarget=false;
            toolGuideTitle=Caption(panelRect,"",Top,0,-29,332,24,18,Color.white,TextAlignmentOptions.Center);
            toolGuideBody=Caption(panelRect,"",Center,0,-12,330,36,14,new Color32(255,234,199,255),TextAlignmentOptions.Center);
            toolGuideBody.textWrappingMode=TextWrappingModes.Normal;
            toolGuideBody.fontSizeMin=11;
            toolGuideBody.fontSizeMax=14;
            if(status && status.font)toolGuideTitle.font=toolGuideBody.font=status.font;
            panelRect.gameObject.SetActive(false);
            toolGuidePanel=panelRect;

            var ringObj=new GameObject("Tool tutorial ring",typeof(RectTransform),typeof(Image));
            ringObj.transform.SetParent(hud,false);
            toolPressRing=ringObj.GetComponent<Image>();
            toolPressRing.sprite=Art(Glyph.Round);
            toolPressRing.preserveAspect=true;
            toolPressRing.raycastTarget=false;
            toolPressRing.color=new Color(1f,.84f,.28f,.7f);
            toolPressRing.rectTransform.sizeDelta=new Vector2(96,96);
            ringObj.SetActive(false);

            var style=FactoryTutorialStyle.Load();
            if(style && style.hand)
            {
                var handObj=new GameObject("Tool tutorial hand",typeof(RectTransform),typeof(Image));
                handObj.transform.SetParent(hud,false);
                toolHandPointer=handObj.GetComponent<Image>();
                toolHandPointer.sprite=style.hand;
                toolHandPointer.preserveAspect=true;
                toolHandPointer.raycastTarget=false;
                var hr=toolHandPointer.rectTransform;
                hr.sizeDelta=new Vector2(76,56);
                hr.pivot=new Vector2(.92f,.55f);
                var shadow=handObj.AddComponent<Shadow>();
                shadow.effectColor=new Color(0,0,0,.85f);
                shadow.effectDistance=new Vector2(2,-2);
                handObj.SetActive(false);
            }
        }
        void ClearToolTutorialVisuals()
        {
            if(toolButtonHighlight)
            {
                Destroy(toolButtonHighlight);
                toolButtonHighlight=null;
            }
            highlightedGraphic=null;
            if(toolPressRing)toolPressRing.gameObject.SetActive(false);
            if(toolHandPointer)toolHandPointer.gameObject.SetActive(false);
        }
        void HideToolTutorial()
        {
            ClearToolTutorialVisuals();
            if(toolGuidePanel)toolGuidePanel.gameObject.SetActive(false);
        }
        Vector2 HudLocalCenter(RectTransform rt)
        {
            rt.GetWorldCorners(tutCorners);
            return (Vector2)hud.InverseTransformPoint((tutCorners[0]+tutCorners[2])*.5f);
        }
        void SetHighlightGraphic(Graphic g)
        {
            if(highlightedGraphic!=g)
            {
                if(toolButtonHighlight){Destroy(toolButtonHighlight);toolButtonHighlight=null;}
                highlightedGraphic=g;
                if(g)
                {
                    toolButtonHighlight=g.gameObject.AddComponent<UnityEngine.UI.Outline>();
                    toolButtonHighlight.effectColor=Amber;
                    toolButtonHighlight.effectDistance=new Vector2(4,-4);
                    toolButtonHighlight.useGraphicAlpha=false;
                }
            }
            if(toolButtonHighlight)
            {
                float glow=.5f+.5f*Mathf.Sin(Time.unscaledTime*6f);
                toolButtonHighlight.effectColor=Color.Lerp(Amber,Color.white,glow*.75f);
            }
        }
        void AnimateToolHand(HandPrompt mode,RectTransform targetRect)
        {
            EnsureToolTutorialUI();
            if(mode==HandPrompt.None)
            {
                ClearToolTutorialVisuals();
                return;
            }
            if(mode==HandPrompt.LookSwipe)
            {
                SetHighlightGraphic(null);
                if(toolPressRing)toolPressRing.gameObject.SetActive(false);
                if(toolHandPointer)
                {
                    var hr=toolHandPointer.rectTransform;
                    hr.anchorMin=hr.anchorMax=Center;
                    float sway=Mathf.Sin(Time.unscaledTime*2.8f)*80f;
                    hr.anchoredPosition=new Vector2(120f+sway,24f);
                    hr.localRotation=Quaternion.Euler(0,0,75f);
                    hr.localScale=Vector3.one;
                    toolHandPointer.gameObject.SetActive(true);
                    toolHandPointer.transform.SetAsLastSibling();
                }
                return;
            }
            if(!targetRect || !targetRect.gameObject.activeInHierarchy)
            {
                ClearToolTutorialVisuals();
                return;
            }
            Graphic targetGraphic=null;
            if(targetRect.TryGetComponent<Button>(out var btn))targetGraphic=btn.targetGraphic;
            else if(targetRect.childCount>0)targetGraphic=targetRect.GetChild(0).GetComponent<Graphic>();
            SetHighlightGraphic(targetGraphic);

            Vector2 center=HudLocalCenter(targetRect);
            float btnSize=Mathf.Max(64f,Mathf.Min(targetRect.rect.width,targetRect.rect.height));
            if(mode==HandPrompt.JoystickDrag)
            {
                float cycle=Mathf.Repeat(Time.unscaledTime,1.4f)/1.4f;
                float drag=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(cycle*1.3f));
                if(toolPressRing)toolPressRing.gameObject.SetActive(false);
                if(toolHandPointer)
                {
                    var hr=toolHandPointer.rectTransform;
                    hr.anchorMin=hr.anchorMax=Center;
                    hr.anchoredPosition=center+new Vector2(6f,drag*44f-6f);
                    hr.localRotation=Quaternion.Euler(0,0,30f);
                    hr.localScale=Vector3.one*.9f;
                    toolHandPointer.gameObject.SetActive(true);
                    toolHandPointer.transform.SetAsLastSibling();
                }
                return;
            }

            float press=0f,ringPhase=0f;
            if(mode==HandPrompt.HoldButton)
            {
                float cycle=Mathf.Repeat(Time.unscaledTime,1.8f);
                if(cycle<.25f)press=Mathf.SmoothStep(0f,1f,cycle/.25f);
                else if(cycle<1.35f){press=1f;ringPhase=(cycle-.25f)/1.1f;}
                else if(cycle<1.65f)press=1f-Mathf.SmoothStep(0f,1f,(cycle-1.35f)/.3f);
            }
            else
            {
                float cycle=Mathf.Repeat(Time.unscaledTime,1.1f);
                if(cycle<.18f){press=Mathf.SmoothStep(0f,1f,cycle/.18f);ringPhase=press*.4f;}
                else if(cycle<.42f){press=1f-Mathf.SmoothStep(0f,1f,(cycle-.18f)/.24f);ringPhase=.4f+(.6f*(1f-press));}
            }
            if(toolPressRing)
            {
                var rr=toolPressRing.rectTransform;
                rr.anchorMin=rr.anchorMax=Center;
                rr.anchoredPosition=center;
                float ringSize=btnSize*(.68f+.48f*ringPhase);
                rr.sizeDelta=new Vector2(ringSize,ringSize);
                var c=Amber;
                c.a=ringPhase>0f || press>.5f ? Mathf.Lerp(.75f,.1f,ringPhase) : 0f;
                toolPressRing.color=c;
                toolPressRing.gameObject.SetActive(c.a>.01f);
                toolPressRing.transform.SetAsLastSibling();
            }
            if(toolHandPointer)
            {
                var hr=toolHandPointer.rectTransform;
                hr.anchorMin=hr.anchorMax=Center;
                Vector2 lifted=center+new Vector2(-10f,-14f);
                Vector2 pressed=center+new Vector2(8f,-4f);
                hr.anchoredPosition=Vector2.Lerp(lifted,pressed,press);
                hr.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(26f,16f,press));
                float scale=Mathf.Lerp(1.06f,.84f,press);
                hr.localScale=new Vector3(scale,scale,1f);
                toolHandPointer.gameObject.SetActive(true);
                toolHandPointer.transform.SetAsLastSibling();
            }
        }
        void ShowToolGuideBox(string title,string body)
        {
            EnsureToolTutorialUI();
            var district=status?status.transform.parent as RectTransform:null;
            float leftX=district?district.anchoredPosition.x-district.sizeDelta.x*.5f:15.5f;
            float width=district?district.sizeDelta.x:374f;
            float topY=district?district.anchoredPosition.y-district.sizeDelta.y*.5f-8f:-204f;
            var travelKey=returnKey && returnKey.gameObject.activeSelf?returnKey:baseKey;
            if(travelKey && travelKey.gameObject.activeSelf)
            {
                var rr=(RectTransform)travelKey.transform;
                topY=Mathf.Min(topY,rr.anchoredPosition.y-rr.sizeDelta.y*.5f-8f);
            }
            toolGuidePanel.anchorMin=toolGuidePanel.anchorMax=TL;
            toolGuidePanel.pivot=new Vector2(0f,1f);
            toolGuidePanel.anchoredPosition=new Vector2(leftX,topY);
            toolGuidePanel.sizeDelta=new Vector2(width,92f);
            toolGuideTitle.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width-48);
            toolGuideBody.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,width-48);
            toolGuideTitle.text=title;
            toolGuideBody.text=body;
            toolGuidePanel.gameObject.SetActive(true);
            toolGuidePanel.SetAsLastSibling();
        }
        void UpdateToolTutorial()
        {
            if(!ReadyForToolTutorial()){HideToolTutorial();return;}
            int mask=save.ToolTutorialMask;
            if(vacuum.Capacity>1f && vacuum.Stored>1f && vacuum.TankFull && (mask & TutDumpBit)==0)
            {
                dumpTutorialPending=true;
                if((mask & TutHoldBit)==0 && holdElapsed>=.45f)
                {
                    holdReadyToComplete=false;
                    holdElapsed=0;
                    save.CompleteToolTutorial(TutHoldBit);
                    mask=save.ToolTutorialMask;
                }
            }
            if(dumpTutorialPending && vacuum.Stored<=.1f)
            {
                bool finishedDump=dumpingForTutorial;
                dumpTutorialPending=dumpingForTutorial=false;
                dumpElapsed=0;
                if(finishedDump)
                {
                    save.CompleteToolTutorial(TutDumpBit);
                    ShowToolFeedback("DUMP COMPLETE","Tank empty! Collect more sand to continue.",2.2f);
                    return;
                }
            }
            if(Time.time<feedbackUntil && !(dumpTutorialPending && (mask & TutDumpBit)==0))
            {
                ClearToolTutorialVisuals();
                ShowToolGuideBox(feedbackTitle,feedbackBody);
                return;
            }
            if(dumpTutorialPending && (mask & TutDumpBit)==0)
            {
                if(!vacuum.DumpTarget)
                {
                    if(vacuum.NearDumper)
                    {
                        AnimateToolHand(HandPrompt.LookSwipe,null);
                        ShowToolGuideBox("LOOK AT TRUCK",
                            "Aim at the truck to unload sand.");
                        return;
                    }
                    AnimateToolHand(InputState.UseTouchControls && joystickRect?HandPrompt.JoystickDrag:HandPrompt.None,joystickRect);
                    ShowToolGuideBox("GO TO DUMPER",
                        InputState.UseTouchControls?"Tank full! Use the joystick to move near the Truck (dumper)."
                                                   :"Tank full! Move near the Truck (dumper) to unload.");
                    return;
                }
                if(vacuum.State==VacuumGun.Mode.Dumping || vacuum.ManualDumpHeld)
                {
                    dumpingForTutorial=true;
                    if(vacuum.State==VacuumGun.Mode.Dumping)dumpElapsed+=Time.deltaTime;
                    AnimateToolHand(HandPrompt.HoldButton,(RectTransform)toolKey.transform);
                    ShowToolGuideBox("UNLOADING SAND","Keep holding Dump — release to stop.");
                    return;
                }
                if(dumpingForTutorial && (dumpElapsed>=.4f || vacuum.Stored<=.1f))
                {
                    dumpTutorialPending=dumpingForTutorial=false;
                    dumpElapsed=0;
                    save.CompleteToolTutorial(TutDumpBit);
                    ShowToolFeedback("DUMP COMPLETE",
                        vacuum.Stored>.1f?"Release stops dumping. Hold again anytime to unload."
                                         :"Tank empty! Head back to collect more sand.",2.2f);
                    return;
                }
                AnimateToolHand(HandPrompt.HoldButton,(RectTransform)toolKey.transform);
                bool shortDump=Time.time-vacuum.ShortDumpTapAt<2.2f;
                ShowToolGuideBox(shortDump?"HOLD — DON'T TAP":"HOLD TO DUMP",
                    shortDump?(InputState.UseTouchControls?"Single tap won't dump! Press & hold the Dump button.":"Single click won't dump! Hold Right Mouse or Dump.")
                             :(InputState.UseTouchControls?"Press & hold the Dump button to unload. Release to stop.":"Hold Right Mouse or Dump button to unload. Release to stop."));
                return;
            }
            if((mask & TutHoldBit)==0)
            {
                if(vacuum.autoVacuum){HideToolTutorial();return;}
                if(vacuum.State==VacuumGun.Mode.Suction)
                {
                    holdElapsed+=Time.deltaTime;
                    if(holdElapsed>=.45f)holdReadyToComplete=true;
                }
                if(!vacuum.ManualSuctionHeld && holdReadyToComplete)
                {
                    holdReadyToComplete=false;
                    holdElapsed=0;
                    save.CompleteToolTutorial(TutHoldBit);
                    ShowToolFeedback("SUCTION LEARNED","Releasing the button stops sand collection.",1.8f);
                    return;
                }
                if(!vacuum.SandCircleVisible)
                {
                    if(!vacuum.ManualSuctionHeld)holdElapsed=0;
                    HideToolTutorial();
                    return;
                }
                toolTutorialArmed=true;
                AnimateToolHand(HandPrompt.HoldButton,(RectTransform)toolKey.transform);
                if(vacuum.ManualSuctionHeld)
                {
                    ShowToolGuideBox("HOLD TO VACUUM",
                        holdReadyToComplete?"Collecting while held — release the button to stop."
                                           :"Keep holding the button to collect sand...");
                    return;
                }
                holdElapsed=0;
                bool shortTap=Time.time-vacuum.ShortTapAt<2.2f;
                ShowToolGuideBox(shortTap?"HOLD — DON'T TAP":"VACUUM SAND",
                    shortTap?(InputState.UseTouchControls?"Single tap won't collect! Press & hold the Suction button.":"Single click won't collect! Press & hold Left Mouse or Suction.")
                            :(InputState.UseTouchControls?"Press & hold the Suction button to collect. Release to stop.":"Hold Left Mouse or Suction button to collect. Release to stop."));
                return;
            }
            if((mask & TutAutoBit)==0)
            {
                if(!toolTutorialArmed && NearCleanableSand())toolTutorialArmed=true;
                if(!toolTutorialArmed || Time.time<autoPauseUntil){HideToolTutorial();return;}
                if(vacuum.autoVacuum)
                {
                    save.CompleteToolTutorial(TutAutoBit);
                    HideToolTutorial();
                    return;
                }
                autoTutorialElapsed+=Time.deltaTime;
                if(autoTutorialElapsed>=12f)
                {
                    save.CompleteToolTutorial(TutAutoBit);
                    HideToolTutorial();
                    return;
                }
                AnimateToolHand(HandPrompt.TapButton,(RectTransform)autoKey.transform);
                ShowToolGuideBox("AUTO VACUUM",
                    "Tap Auto to collect continuously without holding.");
                return;
            }
            HideToolTutorial();
        }
        void UpdateSafeArea()
        {
            if(lastSafe!=Screen.safeArea)
            {
                lastSafe=Screen.safeArea;
                var resolution=new Vector2(Screen.width,Screen.height);
                safe.anchorMin=lastSafe.position/resolution;
                safe.anchorMax=(lastSafe.position+lastSafe.size)/resolution;
            }
            // Keep the touch surface full bleed while fitting the landscape controls on tablets.
            Vector2 area=safe.rect.size;
            if(area!=lastHudArea && area.x>0 && area.y>0)
            {
                lastHudArea=area;
                float fit=Mathf.Min(1f,Mathf.Min(area.x/1280f,area.y/720f));
                hud.localScale=Vector3.one*fit;
                hud.sizeDelta=area*(1f/fit-1f);
            }
        }
        int lastDistrict;
        string LadderGuide(RescueLadder ladder,bool show)
        {
            if(!ladder)return "";
            var campaign=save.campaign;
            bool teach=campaign && campaign.InCampaign && !campaign.LadderLearned &&
                campaign.Completed("chapter_01.A3");
            if(teach && ladder.Traversed)
            {
                campaign.LadderLearned=true;
                teach=false;
            }
            if(ladder.IsClimbing)
            {
                if(ladder.Message.StartsWith("Route blocked") || ladder.Message.StartsWith("Move to"))return ladder.Message;
                return ladder.IsDescent?"Hold joystick DOWN to descend.\nRelease to stop.":"Hold joystick UP to climb.\nRelease to stop.";
            }
            if(ladder.IsPlaced)
            {
                if(ladder.Message.StartsWith("Route blocked"))return ladder.Message;
                if(ladder.OnPlatform && ladder.CanUse)return "Walk onto the roof or hold\njoystick DOWN to descend.";
                return "Walk to the ladder opening\nto mount automatically.";
            }
            if(Time.time<ladder.PlacementErrorUntil)return ladder.Message;
            if(!teach || vacuum.TankFull || vacuum.State==VacuumGun.Mode.Dumping || InputState.Blocked)return "";
            if(!show)
            {
                if(Time.time>ladderIntroUntil+45)ladderIntroduced=false;
                return "";
            }
            if(!ladderIntroduced){ladderIntroduced=true;ladderIntroUntil=Time.time+10;}
            if(Time.time>=ladderIntroUntil)return "";
            return Time.time<ladderIntroUntil-5
                ? "Face a ledge. Tap the ladder\nbutton to place it."
                : "To climb down, look over an edge\nand tap the ladder button.";
        }
        void RefreshLadder()
        {
            var ladder=save.player.Ladder;
            bool show=ladder && (ladder.IsClimbing || (!ladder.IsPlaced && ladder.CanUse));
            ladderKey.gameObject.SetActive(show);
            ladderHint.text=LadderGuide(ladder,show);
            if(ladderPlate)ladderPlate.enabled=ladderHint.text.Length>0;
            if(show)
            {
                if(ladderIcon)
                    ladderIcon.sprite=ladder.IsClimbing?ladderPlacedSprite:ladderPlaceSprite;
                else if(ladderPlaceSprite && ladderPlacedSprite)
                    ladderKey.image.sprite=ladder.IsClimbing?ladderPlacedSprite:ladderPlaceSprite;
                else SetKey(ladderKey,ladder.IsClimbing?Glyph.Dismount:Glyph.Ladder,ladder.IsClimbing);
            }
        }

        void RefreshCity(ContractSite active)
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
            if(save.campaign)total=save.campaign.CityComplete?1:Mathf.Clamp(total,0,.9999f);
            // P1 rounds the last few samples up to 100.0% before the area is clean.
            if(zoneRemaining>0)zone=Mathf.Min(zone,.999f);
            var player=vacuum.original.player;
            bool digging=vacuum.BurialTarget && save.burial;
            // The yard and hopper have no district surface to replace the last city hit.
            bool inOutpost=(save.Tutorial && OutpostTutorial.Inside(player.view.transform.position))
                || (vacuum.truck && MinerCamp.Active(save) && MinerCamp.Contains(player.transform.position));
            status.text=inOutpost?"Outpost":digging?"Buried City":districts[district];
            if(!inOutpost && !digging && active && active.rule==ContractSite.Rule.Cleanup && active.Contains(player.transform.position))
            {
                status.text=active.title;
                zone=active.remaining>0?Mathf.Min(active.Cleared,.999f):active.Cleared;
            }
            details.text=inOutpost?$"City clearance: <color=#FFCB63>{total:P2}</color>"
                :digging?$"City {total:P2}    •    Depth {save.burial.SurfaceHeight(player.transform.position)-save.burial.excavationFloor:F1} m"
                :$"Area clearance: <color=#FFCB63>{zone:P1}</color>      City clearance: <color=#FFCB63>{total:P2}</color>";
            SetGauge(progress,inOutpost || digging?total:zone);
        }
        static void SetGauge(Image fill,float fraction)
        {
            if(fill.type==Image.Type.Filled)
            {
                // The fill extends past both sides of the rounded mask. Measure progress inside it.
                var bar=fill.rectTransform;
                float margin=bar.sizeDelta.x*.5f/Mathf.Max(1f,bar.rect.width);
                fill.fillAmount=fraction<=0 ? 0 : fraction>=1 ? 1 : Mathf.Lerp(margin,1-margin,fraction);
                return;
            }
            var r=fill.rectTransform;
            var track=((RectTransform)r.parent).rect;
            // The sliced HUD frames include transparent space beyond their rounded ends.
            float inset=track.height>=30 ? (track.width>400 ? 6f : 9f) : 0f;
            float edge=inset/Mathf.Max(track.width,2*inset+1);
            r.anchorMin=new Vector2(edge,0);
            r.anchorMax=new Vector2(Mathf.Lerp(edge,1-edge,fraction),1);
            fill.enabled=fraction>0;
        }
        internal void Refresh()
        {
            var player=vacuum.original.player;
            var active=save.campaign && save.campaign.Ready && save.campaign.HasPin?save.campaign.Active:null;
            var finished=save.campaign && save.campaign.ShowingReward?save.campaign.FinishedChapter:null;
            if(finished)
            {
                status.text=finished.Code+"  "+finished.title;
                details.text="<color=#FFCB63>Chapter complete</color>";
                SetGauge(progress,1);
            }
            else if(active && active.rule==ContractSite.Rule.Cleanup)
            {
                status.text=active.Code+"  "+active.title;
                float fraction=active.remaining>0?Mathf.Min(.999f,active.Cleared):1;
                if(active.remaining==0 && active.NeedsWalkthrough)
                {
                    fraction=(float)active.inspections/active.InspectionCount;
                    details.text=$"Inspections   <color=#FFCB63>{active.inspections} / {active.InspectionCount}</color>";
                }
                else details.text=$"Mission clearance   <color=#FFCB63>{fraction:P1}</color>";
                SetGauge(progress,fraction);
            }
            else if(active && active.rule==ContractSite.Rule.Timetable)
            {
                status.text=active.Code+"  "+active.title;
                details.text=save.campaign.CanCheck?"Tap <color=#FFCB63>Confirm arrival</color>":
                    "Return to the <color=#FFCB63>station plaza</color>";
                SetGauge(progress,0);
            }
            else if(save.campaign && (save.campaign.FinalPending || save.campaign.CityComplete))
            {
                var campaign=save.campaign;
                status.text=campaign.CityComplete?"City clean":campaign.FinalLabel;
                float city=(float)campaign.CityFraction;
                details.text=$"City clearance   <color=#FFCB63>{city:P2}</color>";
                SetGauge(progress,city);
            }
            else RefreshCity(active);
            coins.text=vacuum.upgrades.Coins.ToString("N0");
            if(vacuum.upgrades.locker)vacuum.upgrades.locker.RefreshFocus();
            SetGauge(tank,vacuum.Stored/vacuum.Capacity);
            var mode=vacuum.TankFull && vacuum.State!=VacuumGun.Mode.Dumping?VacuumGun.Mode.Full:vacuum.State;
            string reading=mode==VacuumGun.Mode.Full
                ? $"Unload {vacuum.Stored:N0} kg"
                : $"Tank capacity: {vacuum.Stored:N1} / {vacuum.Capacity:N0} kg";
            if(vacuum.upgrades.locker && vacuum.Stored>vacuum.Capacity)
            {
                prompt.color=Amber;
                reading=$"{vacuum.Stored:N0} kg carried  •  {vacuum.Stored-vacuum.Capacity:N0} over capacity";
            }
            else prompt.color=Color.white;
            if(tankMode)
            {
                prompt.text=reading;
                tankMode.text=mode switch
                {
                    VacuumGun.Mode.Full=>"FULL", VacuumGun.Mode.Digging=>"DIGGING",
                    VacuumGun.Mode.Dumping=>"DUMPING", VacuumGun.Mode.Suction=>"COLLECTING",
                    _=>"READY"
                };
            }
            else if(tankHasBadge)
            {
                // The badge centre is 87% across the text box. Reserve its width even for overflow messages.
                int size=reading.Length<=32?88:reading.Length<=37?76:60;
                string offset=mode==VacuumGun.Mode.Full?"-1.2":mode==VacuumGun.Mode.Ready?"-1.5":"-2.1";
                prompt.text=$"<size={size}%>{reading}</size><pos=87%><space={offset}em><mspace=0.6em><color=#10343B>{mode}</color></mspace>";
            }
            else prompt.text=$"{reading}    •    {mode}";
            if(autoIcon)
            {
                autoIcon.sprite=vacuum.autoVacuum?autoOnSprite:autoOffSprite;
                autoIcon.color=Color.white;
            }
            else if(autoOffSprite && autoOnSprite)
                autoKey.image.sprite=vacuum.autoVacuum?autoOnSprite:autoOffSprite;
            else SetKey(autoKey,vacuum.autoVacuum?Glyph.Auto:Glyph.Manual,vacuum.autoVacuum);
            RefreshLadder();
            RefreshReturnButtons();
            var target=vacuum.NearestBin();
            if(tripState)
            {
                var vehicle=vacuum.truck;
                tripState.text=!vehicle?"":vehicle.Recovering?"RECOVERING":vehicle.Waiting?"WAITING":vehicle.Status;
                bool following=tripState.text=="FOLLOWING";
                tripState.color=following?new Color32(193,238,100,255):Amber;
                if(tripLight)tripLight.enabled=following;
            }
            if(target)
            {
                var delta=target.outlet ? target.outlet.position-player.view.transform.position
                                        : target.transform.position-player.transform.position;
                var local=player.view.transform.InverseTransformDirection(delta);
                string dir=local.z<0?"behind":local.x>2?"right":local.x<-2?"left":"ahead";
                var truck=vacuum.truck;
                string destination=truck?(target==truck.machine?"Machine":"Truck"):"Drop-off";
                string state=truck && target==truck.bed ? (truck.Waiting?"Waiting for route":truck.Status):"";
                truckLabel.text=tripState?$"{destination} {dir}   •   {Mathf.RoundToInt(delta.magnitude)} m":
                    $"{destination} {dir}   {Mathf.RoundToInt(delta.magnitude)} m    {state}";
                if(truck)
                {
                    if(vacuum.DumpTarget && vacuum.Stored>0)truckLabel.text=target==truck.machine?"Hold to sell at intake":"Hold to load truck";
                    else if(truck.Recovering)truckLabel.text="Route blocked   •   Towed to intake";
                    else if(truck.CanSend && vacuum.Stored<=0)truckLabel.text="Empty Truck   •   Send to sell";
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
