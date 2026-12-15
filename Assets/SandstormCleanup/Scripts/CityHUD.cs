using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;
using CanEmAll;
namespace SandstormCleanup
{
    public sealed class CityHUD : MonoBehaviour
    {
        public VacuumGun vacuum;
        public SaveSystem save;
        TMP_Text status,details,prompt,autoLabel,ladderLabel,ladderHint;
        Image tank,progress;
        Button sendTruck;
        TMP_Text truckLabel,capacityLabel;
        GameObject panel;
        readonly TMP_Text[] upgradeLabels=new TMP_Text[4];
        readonly string[] names={"RANGE + WIDTH","SUCTION POWER","TANK CAPACITY","MOVE SPEED"};
        readonly string[] districts={"Residential West","City Park","Downtown","Grand Plaza"};
        RectTransform safe;
        Rect lastSafe;
        float nextRefresh;
        bool raisedPrompt;
        void Start()
        {
            gameObject.AddComponent<CityMusic>();
            if(!FindFirstObjectByType<EventSystem>())new GameObject("City Event System",typeof(EventSystem),typeof(InputSystemUIInputModule));
            var canvas=new GameObject("Sandstorm HUD",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform,false);canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
            safe=Rect("Safe area",canvas.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero);
            status=Label(safe,"CITY RESTORATION",new Vector2(.03f,.86f),new Vector2(.7f,.98f),24);
            details=Label(safe,"",new Vector2(.03f,.77f),new Vector2(.7f,.86f),18);
            progress=Bar(safe,new Vector2(.03f,.85f),new Vector2(.46f,.86f),new Color(.26f,.81f,.66f));
            tank=Bar(safe,new Vector2(.53f,.05f),new Vector2(.94f,.075f),new Color(.95f,.68f,.3f));
            prompt=Label(safe,"",new Vector2(.36f,.08f),new Vector2(.98f,.2f),20);
            var reticle=Label(safe,"+",new Vector2(.48f,.47f),new Vector2(.52f,.53f),28);reticle.alignment=TextAlignmentOptions.Center;
            Button(safe,"UPGRADES",new Vector2(.77f,.88f),new Vector2(.97f,.97f),()=>TogglePanel());
            autoLabel=Button(safe,"AUTO: OFF",new Vector2(.77f,.76f),new Vector2(.97f,.85f),()=>{save.SetAutoVacuum(!vacuum.autoVacuum);Refresh();}).GetComponentInChildren<TMP_Text>();
            var look=Rect("Drag to look",safe,new Vector2(.38f,.23f),new Vector2(.98f,.74f),Vector2.zero,Vector2.zero);
            var lookImage=look.gameObject.AddComponent<Image>();lookImage.color=Color.clear;lookImage.raycastTarget=vacuum.original.player.input.UseTouchControls;
            var area=look.gameObject.AddComponent<FactoryTouchArea>();area.input=vacuum.original.player.input;
            var joystick=Rect("Move joystick",safe,new Vector2(.04f,.07f),new Vector2(.23f,.33f),Vector2.zero,Vector2.zero);
            joystick.gameObject.AddComponent<Image>().color=new Color(.04f,.12f,.16f,.5f);
            var joy=joystick.gameObject.AddComponent<FactoryTouchArea>();joy.input=vacuum.original.player.input;joy.isJoystick=true;joy.radius=70;
            joy.knob=Rect("Knob",joystick,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(-18,-18),new Vector2(18,18));joy.knob.gameObject.AddComponent<Image>().color=new Color(.8f,.9f,.9f,.8f);
            Label(joystick,"MOVE",Vector2.zero,Vector2.one,16).alignment=TextAlignmentOptions.Bottom;
            Button(safe,"JUMP",new Vector2(.8f,.24f),new Vector2(.96f,.34f),()=>vacuum.original.player.input.Jump());
            ladderLabel=Button(safe,"PLACE LADDER",new Vector2(.04f,.38f),new Vector2(.24f,.48f),()=>save.player.Ladder.Use()).GetComponentInChildren<TMP_Text>();
            ladderHint=Label(safe,"",new Vector2(.03f,.49f),new Vector2(.3f,.61f),16);
            if(save.burial)Button(safe,"RETURN TO CAMP",new Vector2(.54f,.88f),new Vector2(.75f,.97f),()=>save.player.ReturnToCamp());
            Button(safe,"SUCK",new Vector2(.8f,.38f),new Vector2(.96f,.49f),()=>{}).gameObject.AddComponent<CitySuctionButton>().gun=vacuum;
            if(vacuum.truck)
            {
                sendTruck=Button(safe,"SEND TRUCK",new Vector2(.54f,.76f),new Vector2(.75f,.85f),()=>vacuum.truck.Send()).GetComponent<Button>();
                truckLabel=sendTruck.GetComponentInChildren<TMP_Text>();
                truckLabel.enableAutoSizing=true;
                truckLabel.fontSizeMin=12;
                truckLabel.fontSizeMax=18;
            }
            var survey=gameObject.AddComponent<SandSurveyUI>();
            var scan=Button(safe,"HIGHLIGHT SAND",new Vector2(.77f,.64f),new Vector2(.97f,.73f),()=>survey.Highlight());
            Button(safe,"SAND MAP",new Vector2(.77f,.53f),new Vector2(.97f,.62f),()=>survey.ToggleMap());
            if(!Application.isMobilePlatform)Label(safe,"WASD move   Right-click dump   Space jump   L ladder   R camp   Esc cursor",new Vector2(.25f,.01f),new Vector2(.98f,.045f),14);
            panel=Rect("Upgrade panel",safe,new Vector2(.17f,.2f),new Vector2(.83f,.78f),Vector2.zero,Vector2.zero).gameObject;
            panel.AddComponent<Image>().color=new Color(.025f,.07f,.1f,.98f);
            Label(panel.transform,"EQUIPMENT WORKSHOP",new Vector2(.06f,.84f),new Vector2(.9f,.97f),25);
            for(int i=0;i<4;i++){int index=i;var button=Button(panel.transform,"",new Vector2(.06f,.695f-i*.135f),new Vector2(.94f,.81f-i*.135f),()=>{if(vacuum.upgrades.Purchase(index))save.SaveInBackground();Refresh();});upgradeLabels[i]=button.GetComponentInChildren<TMP_Text>();}
            if(vacuum.truck)
            {
                capacityLabel=Button(panel.transform,"TRUCK CAPACITY",new Vector2(.06f,.155f),new Vector2(.94f,.27f),
                    ()=>{vacuum.truck.Upgrade();Refresh();}).GetComponentInChildren<TMP_Text>();
                capacityLabel.enableAutoSizing=true;
                capacityLabel.fontSizeMin=12;
                capacityLabel.fontSizeMax=18;
            }
            Button(panel.transform,"CLOSE",new Vector2(.7f,.02f),new Vector2(.95f,.12f),()=>TogglePanel());panel.SetActive(false);
            Button(panel.transform,"MAIN MENU",new Vector2(.06f,.02f),new Vector2(.4f,.12f),ReturnToMainMenu);
            survey.Initialize(safe,save,vacuum,scan.GetComponentInChildren<TMP_Text>());
            Refresh();UpdateSafeArea();
            if(GameManager.instance)GameManager.instance.EnableLoadingScreen(false);
        }
        void Update()
        {
            if(!status)return;UpdateSafeArea();
            if(Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+.2f;Refresh();}
        }
        void UpdateSafeArea()
        {
            if(lastSafe==Screen.safeArea)return;lastSafe=Screen.safeArea;safe.anchorMin=lastSafe.position/new Vector2(Screen.width,Screen.height);safe.anchorMax=(lastSafe.position+lastSafe.size)/new Vector2(Screen.width,Screen.height);
        }
        void Refresh()
        {
            double initial=0,remaining=0,zoneInitial=0,zoneRemaining=0;
            int district=vacuum.Target?vacuum.Target.district:0;
            foreach(var s in save.surfaces){initial+=s.InitialMass;remaining+=s.RemainingMass;if(s.district==district){zoneInitial+=s.InitialMass;zoneRemaining+=s.RemainingMass;}}
            if(save.burial){initial+=save.burial.InitialMass;remaining+=save.burial.RemainingMass;}
            float total=initial>0?(float)(1-remaining/initial):0,zone=zoneInitial>0?(float)(1-zoneRemaining/zoneInitial):0;
            status.text= districts[district].ToUpper()+"  "+(zone*100).ToString("F1")+"% CLEARED";
            if(vacuum.BurialTarget){
                var p=vacuum.original.player.transform.position;
                status.text="BURIED CITY  |  EXCAVATING";
            }
            details.text="CITY "+(total*100).ToString("F2")+"%   |   COINS "+vacuum.upgrades.Coins.ToString("F0")+"   |   AUTO "+(vacuum.autoVacuum?"ON":"OFF");
            if(vacuum.BurialTarget)details.text="DEPTH "+(save.burial.SurfaceHeight(vacuum.original.player.transform.position)-save.burial.excavationFloor).ToString("F1")+" m   |   COINS "+vacuum.upgrades.Coins.ToString("F0")+"   |   AUTO "+(vacuum.autoVacuum?"ON":"OFF");
            progress.rectTransform.anchorMax=new Vector2(Mathf.Clamp01(zone),1);
            tank.rectTransform.anchorMax=new Vector2(Mathf.Clamp01(vacuum.Stored/vacuum.Capacity),1);
            autoLabel.text="AUTO: "+(vacuum.autoVacuum?"ON":"OFF");
            if(save.player.Ladder){ladderLabel.text=save.player.Ladder.ButtonText;ladderLabel.GetComponentInParent<UnityEngine.UI.Button>(true).gameObject.SetActive(save.player.Ladder.CanUse);ladderHint.text=save.player.Ladder.Message;}
            var bin=vacuum.NearestBin();float distance=bin?Vector3.Distance(bin.transform.position,vacuum.original.player.transform.position):0;
            string direction="";if(bin){var local=vacuum.original.player.view.transform.InverseTransformDirection(bin.transform.position-vacuum.original.player.transform.position);direction=local.z<0?"BEHIND":local.x>2?"RIGHT":local.x<-2?"LEFT":"AHEAD";}
            if(raisedPrompt!=(vacuum.upgrades.VacuumTier!=1))
            {
                raisedPrompt=!raisedPrompt;
                prompt.rectTransform.anchorMin=raisedPrompt?new Vector2(.03f,.63f):new Vector2(.36f,.08f);
                prompt.rectTransform.anchorMax=raisedPrompt?new Vector2(.49f,.75f):new Vector2(.98f,.2f);
            }
            prompt.text=vacuum.Stored.ToString("F1")+" / "+vacuum.Capacity.ToString("F0")+" kg  |  "+vacuum.State.ToString().ToUpper()+"\nDROP-OFF "+direction+"  "+distance.ToString("F0")+" m";
            if(vacuum.truck)
            {
                var truck=vacuum.truck;
                sendTruck.interactable=truck.CanSend;
                string action=truck.CanSend ? (Application.isMobilePlatform?"SEND TRUCK":"SEND TRUCK [T]") : truck.Status;
                truckLabel.text=$"{action}\n{truck.Cargo:0} / {truck.Capacity:0} kg";
                string hint=truck.Waiting ? "WAITING FOR ROUTE" : truck.Status;
                string target=bin==truck.machine ? "MACHINE" : "TRUCK";
                if(bin==truck.machine)hint="DIRECT DROP-OFF";
                prompt.text=$"{vacuum.Stored:0} / {vacuum.Capacity:0} kg  |  {vacuum.State.ToString().ToUpper()}\n{target} {direction} {distance:0} m  |  {hint}";
            }
            if(panel.activeSelf)
            {
                if(capacityLabel)
                {
                    var t=vacuum.truck;
                    capacityLabel.text=$"TRUCK CAPACITY   {t.Capacity:0} kg" + (t.NextCost==0 ? "   MAX" :
                        $"  >  {t.Capacity+t.baseCapacity:0} kg   |   {t.NextCost} COINS");
                }
                var u=vacuum.upgrades;
                for(int i=0;i<4;i++)upgradeLabels[i].text=names[i]+"  Lv "+u.levels[i]+"   "+(u.levels[i]>=u.tool.maximumLevel?"MAX":u.Cost(i)+" COINS");
                int tier=u.VacuumTier;
                int unlock=tier==0?UpgradeManager.FirstVacuumLevel:tier==1?UpgradeManager.WideLevel:UpgradeManager.DiscLevel;
                upgradeLabels[1].text+=tier<3?$"   |   LV {unlock}  GUN {tier+1}  ({u.TankCapacity(tier+1):F0} KG)":"   |   GUN 3 EQUIPPED";
                upgradeLabels[2].text+=$"   |   {vacuum.Capacity:F0} KG";
            }
        }
        void TogglePanel(){if(save.player.Ladder && save.player.Ladder.IsClimbing)return;panel.SetActive(!panel.activeSelf);vacuum.original.player.input.Blocked=panel.activeSelf;if(panel.activeSelf)Refresh();}
        public void ReturnToMainMenu()
        {
            save.Save();
            vacuum.original.player.input.Blocked=true;
            Time.timeScale=1;AudioListener.pause=false;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }
        static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max,Vector2 offsetMin,Vector2 offsetMax)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=offsetMin;r.offsetMax=offsetMax;return r;}
        static TMP_Text Label(Transform parent,string text,Vector2 min,Vector2 max,int size)
        {var r=Rect(text,parent,min,max,Vector2.zero,Vector2.zero);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.text=text;t.fontSize=size;t.color=Color.white;t.raycastTarget=false;t.alignment=TextAlignmentOptions.MidlineLeft;return t;}
        static Button Button(Transform parent,string text,Vector2 min,Vector2 max,UnityEngine.Events.UnityAction action)
        {var r=Rect(text,parent,min,max,Vector2.zero,Vector2.zero);r.gameObject.AddComponent<Image>().color=new Color(.08f,.24f,.29f,.95f);var b=r.gameObject.AddComponent<Button>();b.onClick.AddListener(action);Label(r,text,Vector2.zero,Vector2.one,18).alignment=TextAlignmentOptions.Center;return b;}
        static Image Bar(Transform parent,Vector2 min,Vector2 max,Color color)
        {var r=Rect("Gauge",parent,min,max,Vector2.zero,Vector2.zero);r.gameObject.AddComponent<Image>().color=new Color(.03f,.08f,.1f,.9f);var f=Rect("Fill",r,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero).gameObject.AddComponent<Image>();f.color=color;f.type=Image.Type.Filled;f.fillMethod=Image.FillMethod.Horizontal;return f;}
    }
}
