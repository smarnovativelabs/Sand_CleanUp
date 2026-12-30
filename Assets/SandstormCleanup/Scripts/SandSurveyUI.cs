using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    // One small CPU texture; no extra camera, render texture or per-frame scene scans.
    [DefaultExecutionOrder(100)] // Sample after OutpostTruck.LateUpdate moves the truck.
    public sealed class SandSurveyUI : MonoBehaviour
    {
        const int Resolution=256, CampRows=36;
        int side, margin;
        static readonly int Reveal=Shader.PropertyToID("_SandRevealAmount");
        static readonly int Floor=Shader.PropertyToID("_SandRevealFloor");
        SaveSystem save;
        VacuumGun vacuum;
        [SerializeField] GameObject mapPanel;
        [SerializeField] RectTransform mapRect,playerMarker,truckMarker,machineMarker;
        [SerializeField] RectTransform playerTag,truckTag,machineTag;
        [SerializeField] RectTransform[] binMarkers;
        Bounds[] structures;
        Bounds world;
        Texture2D mapTexture;
        RectTransform jobPin,wallPin;
        readonly System.Collections.Generic.List<(ContractSite site,GameObject label,GameObject wallLabel)> landmarks=new();
        float nextDiscovery;
        string pinned;
        [SerializeField] SurveyStation stationPrefab;
        RectTransform station,stationTruck,stationPlayer,stationMachine,stationPlayerTag;
        TMP_Text cleared;
        float nextStationCheck;
        int stationRevision=-1;
        Color32[] pixels;
        [SerializeField] Button scanKey;
        [SerializeField] GameObject controls;
        [SerializeField] Image scanTimer;
        [SerializeField, Min(.5f)] float highlightDuration=8;
        TMP_Text cityProgress;
        void RefreshCityProgress()
        {
            if(!cityProgress)return;
            double initial=0,remaining=0;
            foreach(var surface in save.surfaces)
            {
                initial+=surface.InitialMass;
                remaining+=surface.RemainingMass;
            }
            if(save.burial){initial+=save.burial.InitialMass;remaining+=save.burial.RemainingMass;}
            float fraction=initial>0?(float)(1-remaining/initial):0;
            if(save.campaign)fraction=save.campaign.CityComplete?1:Mathf.Clamp(fraction,0,.9999f);
            cityProgress.text=$"CITY  {fraction:P2}";
        }
        public bool MapOpen=>mapPanel && mapPanel.activeSelf;
        Terrain terrain;
        Material originalTerrain,highlightTerrain;
        float highlightUntil,nextMapRefresh;
        int previewLevel=-1,previewTier=-1;
        int row=-1,renderedRevision=-1,buildingRevision;
        bool wasBlocked,highlighting;

        public void Initialize(SaveSystem saveSystem,VacuumGun gun)
        {
            save=saveSystem;vacuum=gun;
            if(!cityProgress)
            {
                // The authored mobile card has a wider title and compass than the fallback.
                bool wide=((RectTransform)mapRect.parent).rect.width>950;
                cityProgress=Caption(mapRect.parent,"",wide?Center:TL,wide?0:323,wide?222:-55,wide?210:126,32,wide?22:16,Amber);
            }
            mapPanel.SetActive(false);
            Shader.SetGlobalVector("_MinerCampBounds",MinerCamp.Active(save)?
                new Vector4(MinerCamp.Left,MinerCamp.Right,MinerCamp.StartZ,1):Vector4.zero);
            Shader.SetGlobalVector("_MinerApproachBounds",MinerCamp.Active(save)?
                new Vector4(MinerCamp.ApproachLeft,MinerCamp.ApproachRight,MinerCamp.ApproachEndZ,1):Vector4.zero);
            if(save.burial)
            {
                world=save.burial.SurveyBounds;
                // Extend the survey north beyond the terrain without rescaling the baked street mask.
                if(MinerCamp.Active(save))
                {
                    margin=CampRows/2;
                    var step=world.size/(Resolution-1);
                    world=new Bounds(world.center+Vector3.forward*(margin*step.z),
                        world.size+new Vector3(step.x,0,step.z)*CampRows);
                }
                terrain=save.burial.GetComponent<Terrain>();
                originalTerrain=terrain.materialTemplate;
                // Keep the instanced terrain variant in player builds. A runtime-only
                // shader swap leaves Unity's variant stripper unaware of this pairing.
                var template=Resources.Load<Material>("SandTerrainInstanced");
                if(template&&originalTerrain)
                {
                    highlightTerrain=new Material(template);
                    terrain.materialTemplate=highlightTerrain;
                    Shader.SetGlobalFloat(Floor,save.burial.excavationFloor);
                }
            }
            else world=new Bounds(Vector3.zero,new Vector3(1280,128,1280));
            var bounds=new System.Collections.Generic.List<Bounds>();
            foreach(var surface in save.surfaces)
            {
                if(!surface)continue;var renderer=surface.GetComponent<Renderer>();
                if(renderer&&renderer.bounds.size.y>4)bounds.Add(renderer.bounds);
            }
            structures=bounds.ToArray();
            side=Resolution+2*margin;
            pixels=new Color32[side*side];
            mapTexture=new Texture2D(side,side,TextureFormat.RGBA32,false,true);
            mapTexture.name="Live sand coverage map";mapTexture.filterMode=FilterMode.Bilinear;mapTexture.wrapMode=TextureWrapMode.Clamp;
            mapTexture.SetPixels32(pixels);mapTexture.Apply(false,false);
            var coverage=mapRect.GetComponent<RawImage>();
            // Keep the northern outpost in view. The wall display uses the full survey.
            if(((RectTransform)mapRect.parent).rect.width>950)
            {
                const float span=1f/1.13f;
                viewUV=new Rect((1-span)*.5f,(1-span)*(margin>0?.72f:.5f),span,span);
                coverage.uvRect=viewUV;
            }
            coverage.texture=mapTexture;
            coverage.color=Color.white;
            if(save.burial && MinerCamp.Active(save))
            {
                BuildStation();
                AddCampLabels();
            }
        }

        RectTransform SiteLabel(string text,float x,float z,float drop,float width,Color color)
        {
            var pin=Marker(text,mapRect,color,4);
            Place(pin,new Vector3(x,0,z));
            var badge=Box(pin,"Location",Center,0,-drop,width,15);
            Paint(badge,Glyph.Round,new Color32(15,27,34,224));
            var label=Caption(badge,text,Center,0,0,width-4,15,12,color);
            label.fontSizeMin=9;
            return pin;
        }

        void AddCampLabels()
        {
            var pin=SiteLabel("OUTPOST",24,257,34,68,Amber);
            if(stationPlayer)Place(Instantiate(pin,stationPlayer.parent,false),new Vector3(24,0,257));
        }

        void AddLandmarks()
        {
            // Stagger nearby labels vertically, keeping each centred on its own site.
            void Label(string code,string text,float x,float z,float drop,float width)
            {
                var site=System.Array.Find(save.campaign.jobs,j=>j && j.Code==code);
                if(!site)return;
                var pin=SiteLabel(text,x,z,drop,width,Color.white);
                pin.gameObject.SetActive(false);
                var copy=stationPlayer?Instantiate(pin,stationPlayer.parent,false):null;
                landmarks.Add((site,pin.gameObject,copy?copy.gameObject:null));
            }
            Label("A8","Parliament",-42,89,15,66);
            Label("B2","Court",-53,19,13,39);
            Label("B3","School",-71,-37,24,46);
            Label("C1","Church",19,92,34,48);
            Label("D6","Station",25,38,13,48);
            Label("C2","Playground",48,19,17,65);
            Label("C3","Bike parking",29,16,32,70);
            Label("C5","Plaza",12,12,46,38);
            if(machineMarker)machineMarker.SetAsLastSibling();
            if(truckMarker)truckMarker.SetAsLastSibling();
            playerMarker.SetAsLastSibling();
        }

        void UpdateDiscoveries()
        {
            if(!save.campaign || !save.campaign.Ready || Time.unscaledTime<nextDiscovery)return;
            nextDiscovery=Time.unscaledTime+.5f;
            if(landmarks.Count==0)AddLandmarks();
            var player=vacuum.original.player.transform.position;
            foreach(var (site,label,wallLabel) in landmarks)
            {
                if(!site.discovered)
                    site.discovered=site.credited || site.complete || site.Contains(player,3) ||
                        (site.baseline>0 && site.Cleared>.01f);
                if(label.activeSelf!=site.discovered)label.SetActive(site.discovered);
                if(wallLabel && wallLabel.activeSelf!=site.discovered)wallLabel.SetActive(site.discovered);
            }
        }

        void BuildStation()
        {
            var house=GameObject.Find("Countainer_House");
            if(!house)return;
            if(!stationPrefab)return;
            var mount=house.transform.Find("Base_Container/Survey mount") ?? house.transform.Find("Survey mount");
            var display=Instantiate(stationPrefab,mount?mount:house.transform,false);
            station=(RectTransform)display.transform;
            display.name="Outpost | Digital survey";
            // Face the entrance from the recess between the cabinets above the ground-floor desk.
            station.localPosition=mount?Vector3.zero:new Vector3(-174.12f,3.13f,72.85f);
            station.localRotation=mount?Quaternion.identity:Quaternion.Euler(0,90,0);
            // Fit the 16:9 artwork to the existing 3.6 m wide recess without distortion.
            station.localScale=Vector3.one*(3.6f/station.rect.width);
            display.coverage.texture=mapTexture;
            stationPlayer=display.player;
            stationPlayerTag=display.playerTag;
            stationTruck=display.truck;
            stationMachine=display.machine;
            stationTruck.gameObject.SetActive(vacuum.truck);
            stationMachine.gameObject.SetActive(vacuum.truck && vacuum.truck.machine);
            cleared=display.progress;
            station.gameObject.SetActive(false);
        }

        void UpdateStation()
        {
            if(!station || Time.unscaledTime<nextStationCheck)return;
            nextStationCheck=Time.unscaledTime+.25f;
            var player=vacuum.original.player.transform.position;
            Vector3 local=station.InverseTransformPoint(player);
            bool near=local.z<0 && local.z>-4400 && Mathf.Abs(local.x)<2250 && local.y<360 && local.y>-620;
            if(station.gameObject.activeSelf!=near)station.gameObject.SetActive(near);
            if(!near)return;
            Place(stationPlayer,player);
            PositionTag(stationPlayerTag,stationPlayer,-38);
            stationPlayer.localRotation=Quaternion.Euler(0,0,25-vacuum.original.player.view.transform.eulerAngles.y);
            if(vacuum.truck && vacuum.truck.machine)
                Place(stationMachine,vacuum.truck.machine.transform.position);
            if(stationRevision==save.burial.SurveyRevision)return;
            stationRevision=save.burial.SurveyRevision;
            double total=save.burial.InitialMass;
            cleared.text=$"{(total>0?save.burial.RemovedMass/total:0):P2} CLEARED";
        }

        public void BuildLayout(RectTransform safe,VacuumGun gun,Button scan,GameObject hud)
        {
            vacuum=gun;scanKey=scan;controls=hud;
            scanTimer=Icon(scan.transform,Glyph.Timer,Center,0,0,84,Amber);
            scanTimer.type=Image.Type.Filled;
            scanTimer.fillMethod=Image.FillMethod.Radial360;
            scanTimer.enabled=false;
            mapPanel=Rect("Sand coverage map",safe,Vector2.zero,Vector2.one).gameObject;
            mapPanel.AddComponent<Image>().color=new Color(.015f,.055f,.07f,.75f);
            var card=Plate(mapPanel.transform,"Survey",Center,0,0,812,628);
            Icon(card,Glyph.Map,TL,55,-53,44,Amber);
            Caption(card,"SAND MAP",TL,211,-53,238,45,30,Cream,TextAlignmentOptions.Left);
            mapRect=Box(card,"Coverage",TL,279,-346,495,495);
            var image=mapRect.gameObject.AddComponent<RawImage>();image.raycastTarget=false;
            playerMarker=Marker("YOU",mapRect,new Color(.25f,.85f,1),16);
            binMarkers=vacuum.truck ? System.Array.Empty<RectTransform>() : new RectTransform[vacuum.bins.Length];
            for(int i=0;i<binMarkers.Length;i++)binMarkers[i]=Marker("DROP-OFF",mapRect,Color.white,9);
            if(vacuum.truck)
            {
                machineMarker=Marker("MACHINE",mapRect,Color.white,9);
                truckMarker=Marker("TRUCK",mapRect,new Color(1,.65f,.1f),12);
            }
            playerMarker.SetAsLastSibling();
            Caption(card,"NORTH ↑",TL,458,-55,140,32,18,Amber);
            Caption(card,"COVERAGE",TL,658,-128,186,32,19,Amber,TextAlignmentOptions.Left);
            Legend(card,"Sand",-180,new Color32(213,162,91,255));
            Legend(card,"Partly cleared",-227,new Color32(242,198,108,255));
            Legend(card,"Cleared",-274,new Color32(53,170,151,255));
            Caption(card,"LOCATIONS",TL,658,-363,186,32,19,Amber,TextAlignmentOptions.Left);
            Legend(card,"You",-416,new Color(.25f,.85f,1));
            Legend(card,vacuum.truck?"Machine":"Drop-off",-463,Color.white);
            if(vacuum.truck)Legend(card,"Truck",-510,new Color(1,.65f,.1f));
            Key(card,"Close map",Glyph.Close,TR,-55,-54,69,CloseMap);
            mapPanel.SetActive(false);
        }
        public void Highlight()
        {
            if(save.Tutorial)save.Tutorial.PlayScanTone();
            highlightUntil=Time.time+Mathf.Max(.5f,highlightDuration);
            scanTimer.enabled=true;
            SandHudArt.SetKey(scanKey,Glyph.Scan,true);
            if(terrain&&highlightTerrain)save.burial.SetPreviewDistance(10000);
            highlighting=true;
            Shader.SetGlobalFloat(Floor,save.burial?save.burial.excavationFloor:0);
        }
        public void ToggleMap(){if(save.player.Ladder && save.player.Ladder.IsClimbing)return;if(mapPanel.activeSelf)CloseMap();else OpenMap();}
        void OpenMap()
        {
            if(save.Tutorial)save.Tutorial.PlayScanTone();
            wasBlocked=vacuum.original.player.input.Blocked;
            vacuum.original.player.input.Blocked=true;
            controls.SetActive(false);
            RefreshCityProgress();
            mapPanel.SetActive(true);mapPanel.transform.SetAsLastSibling();nextMapRefresh=0;
            FitMap();
        }
        void FitMap()
        {
            var card=(RectTransform)mapRect.parent;
            var area=((RectTransform)mapPanel.transform).rect;
            float scale=Mathf.Min(area.width/(card.rect.width+32),area.height/(card.rect.height+32));
            if(!Mathf.Approximately(scale,card.localScale.x))card.localScale=Vector3.one*scale;
        }
        void PositionTag(RectTransform tag,RectTransform marker,float lift)
        {
            if(!tag || !marker)return;
            Vector2 point=Vector2.Scale(marker.anchorMin-Center,mapRect.rect.size);
            float limit=(mapRect.rect.height-tag.rect.height)*.5f-32;
            float offset=tag==truckTag?106:tag==machineTag?-106:-67;
            var target=new Vector2(point.x+offset,Mathf.Clamp(point.y+lift,-limit,limit));
            // Keep the HUD labels inside the canyon even at the east and west edges.
            if(tag.parent==mapRect)
            {
                float edge=mapRect.rect.width*.5f+84-tag.rect.width*.5f;
                if(Mathf.Abs(target.x)>edge)target.x=point.x-offset;
            }
            if(tag==playerTag && machineTag && Mathf.Abs(target.y-machineTag.anchoredPosition.y)<36)
                target.y=machineTag.anchoredPosition.y+(machineTag.anchoredPosition.y>0?-36:36);
            tag.anchoredPosition=target;
            var line=(RectTransform)tag.GetChild(0);
            var delta=point-target;
            line.sizeDelta=new Vector2(delta.magnitude,line.sizeDelta.y);
            line.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            // Keep the leader endpoint at the exact survey coordinate when vehicles are parked together.
            if(marker!=playerMarker && marker!=stationPlayer)
            {
                float separation=Vector2.Distance(marker.anchorMin,playerMarker.anchorMin)*mapRect.rect.width;
                if(marker==truckMarker && machineMarker)
                    separation=Mathf.Min(separation,Vector2.Distance(marker.anchorMin,machineMarker.anchorMin)*mapRect.rect.width);
                marker.anchoredPosition=-delta.normalized*(separation<34?38:0);
            }
        }
        public void CloseMap()
        {
            if(!mapPanel||!mapPanel.activeSelf)return;
            mapPanel.SetActive(false);
            if(controls)controls.SetActive(true);
            if(vacuum&&vacuum.original&&vacuum.original.player)vacuum.original.player.input.Blocked=wasBlocked;
        }
        void LateUpdate()
        {
            if(!save || !vacuum || !vacuum.truck)return;
            bool wall=station && station.gameObject.activeInHierarchy;
            bool hud=truckMarker && mapPanel && mapPanel.activeInHierarchy;
            if(!wall && !hud)return;
            var uv=UV(vacuum.truck.transform.position);
            if(wall && stationTruck.anchorMin!=uv)stationTruck.anchorMin=stationTruck.anchorMax=uv;
            if(hud)Place(truckMarker,vacuum.truck.transform.position);
            if(hud)PositionTag(truckTag,truckMarker,-16);
        }

        void Update()
        {
            if(!save)return;
            if(!highlighting && terrain && highlightTerrain &&
               (previewLevel!=vacuum.upgrades.levels[0] || previewTier!=vacuum.upgrades.VacuumTier))
            {
                previewLevel=vacuum.upgrades.levels[0];
                previewTier=vacuum.upgrades.VacuumTier;
                save.burial.SetPreviewDistance(vacuum.Range+vacuum.Radius+8);
            }
            if(highlighting)
            {
                if(save.burial)save.burial.ShowScanDepth();
                float left=highlightUntil-Time.time;
                scanTimer.fillAmount=Mathf.Clamp01(left/Mathf.Max(.5f,highlightDuration));
                if(left<=0)EndHighlight();
                else {Shader.SetGlobalFloat(Reveal,Mathf.Min(1,left*2)*(.7f+.12f*Mathf.Sin(Time.unscaledTime*5)));}
            }
            UpdateStation();
            UpdateDiscoveries();
            if(save.Tutorial)
            {
                if(!jobPin)
                {
                    jobPin=JobMarker(mapRect);
                    if(machineMarker)machineMarker.SetAsLastSibling();
                    if(truckMarker)truckMarker.SetAsLastSibling();
                    playerMarker.SetAsLastSibling();
                }
                if(stationPlayer && !wallPin)wallPin=JobMarker(stationPlayer.parent);
                var missions=save.campaign;
                bool active=missions?missions.HasPin:save.Tutorial.JobActive;
                if(missions && active)
                {
                    Place(jobPin,missions.Target);
                    if(wallPin)Place(wallPin,missions.Target);
                    if(pinned!=missions.PinLabel)
                    {
                        pinned=missions.PinLabel;
                        jobPin.GetComponentInChildren<TMP_Text>(true).text=pinned;
                        if(wallPin)wallPin.GetComponentInChildren<TMP_Text>(true).text=pinned;
                    }
                }
                if(jobPin.gameObject.activeSelf!=active)jobPin.gameObject.SetActive(active);
                if(wallPin && wallPin.gameObject.activeSelf!=active)wallPin.gameObject.SetActive(active);
            }
            if(!mapPanel.activeSelf && !(station && station.gameObject.activeSelf))return;
            if(mapPanel.activeSelf)
            {
                FitMap();
                Place(playerMarker,vacuum.original.player.transform.position);
                if(machineMarker)Place(machineMarker,vacuum.truck.machine.transform.position);
                if(playerTag)
                {
                    playerMarker.localRotation=Quaternion.Euler(0,0,25-vacuum.original.player.view.transform.eulerAngles.y);
                    PositionTag(machineTag,machineMarker,-8);
                    PositionTag(playerTag,playerMarker,-38);
                }
                for(int i=0;i<binMarkers.Length;i++)if(vacuum.bins[i])Place(binMarkers[i],vacuum.bins[i].transform.position);
            }
            if(!save.burial)return;
            if(row<0&&Time.unscaledTime>=nextMapRefresh&&renderedRevision!=save.burial.SurveyRevision)
            {row=0;buildingRevision=save.burial.SurveyRevision;}
            if(row<0)return;
            // Spread 65k samples over 16 frames; upload only the completed map.
            int end=Mathf.Min(row+16,Resolution);
            for(int z=row;z<end;z++)for(int x=0;x<Resolution;x++)pixels[z*side+margin+x]=save.burial.SurveyColor(x/(float)(Resolution-1),z/(float)(Resolution-1));
            row=end;
            if(row==Resolution)
            {
                DrawStructures();
                mapTexture.SetPixels32(pixels);mapTexture.Apply(false,false);
                row=-1;renderedRevision=buildingRevision;nextMapRefresh=Time.unscaledTime+1;
            }
        }
        Vector2 UV(Vector3 p)=>new Vector2(Mathf.Clamp01((p.x-world.min.x)/world.size.x),Mathf.Clamp01((p.z-world.min.z)/world.size.z));
        RectTransform JobMarker(Transform parent)
        {
            var pin=Marker("First Return",parent,Amber,18);
            Place(pin,save.Tutorial.Goal);
            Caption(pin,"A1",Center,0,17,45,22,17,Amber);
            return pin;
        }
        Rect viewUV=new Rect(0,0,1,1);
        void Place(RectTransform marker,Vector3 p)
        {
            var uv=UV(p);
            if(marker.parent==mapRect)
            {
                uv=UnityEngine.Rect.PointToNormalized(viewUV,uv);
                uv.x=Mathf.Clamp(uv.x,.05f,.95f);
                uv.y=Mathf.Clamp(uv.y,.05f,.95f);
            }
            marker.anchorMin=marker.anchorMax=uv;
            marker.anchoredPosition=Vector2.zero;
        }
        void DrawStructures()
        {
            var features=save.burial.surveyFeatures;
            if(features!=null&&features.Length==Resolution*Resolution)
            {
                // Merged FBX groups span whole districts. Draw the actual streets and roofs.
                for(int i=0;i<features.Length;i++)
                {
                    int dst=(i/Resolution)*side+margin+i%Resolution;
                    if(features[i]==1)
                    {
                        var road=new Color32(33,31,27,210);
                        pixels[dst]=Color32.Lerp(pixels[dst],road,.83f);
                    }
                    else if(features[i]==2)
                    {
                        bool edge=i<Resolution || i>=features.Length-Resolution || i%Resolution==0 ||
                            i%Resolution==Resolution-1 || features[i-1]!=2 || features[i+1]!=2 ||
                            features[i-Resolution]!=2 || features[i+Resolution]!=2;
                        bool lit=!edge && (features[i-2]!=2 || i+2*Resolution<features.Length && features[i+2*Resolution]!=2);
                        var roof=lit?new Color32(150,141,113,255):new Color32(62,65,60,255);
                        pixels[dst]=Color32.Lerp(pixels[dst],edge?new Color32(7,8,9,255):roof,edge?.96f:.82f);
                    }
                }
                if(margin>0)DrawCamp();
                return;
            }
            foreach(var bounds in structures)
            {
                var min=UV(bounds.min)*(side-1);var max=UV(bounds.max)*(side-1);
                int x0=(int)min.x,x1=(int)max.x,z0=(int)min.y,z1=(int)max.y;
                for(int x=x0;x<=x1;x++){OutlinePixel(x,z0);OutlinePixel(x,z1);}
                for(int z=z0+1;z<z1;z++){OutlinePixel(x0,z);OutlinePixel(x1,z);}
            }
        }
        // The baked city mask stops at z=256. Project the northern site in the same
        // coordinates as the moving markers, including the apron beyond the terrain.
        void DrawCamp()
        {
            void Area(float x0,float z0,float x1,float z1,Color32 fill,bool outline=false)
            {
                var lo=Vector2Int.RoundToInt(UV(new Vector3(x0,0,z0))*(side-1));
                var hi=Vector2Int.RoundToInt(UV(new Vector3(x1,0,z1))*(side-1));
                for(int z=lo.y;z<=hi.y;z++)
                    for(int x=lo.x;x<=hi.x;x++)
                        pixels[z*side+x]=outline && (z==lo.y || z==hi.y || x==lo.x || x==hi.x)
                            ? new Color32(6,10,12,255):fill;
            }
            var road=new Color32(64,56,41,255);
            Area(MinerCamp.Left,MinerCamp.StartZ,MinerCamp.Right,291,new Color32(40,34,24,94));
            Area(-60,260,8,269,road);
            Area(1,226,10,278,road);
            Area(8,250,26,255,road);
            Area(-69,259,-46,270,new Color32(118,122,120,255),true);
            Area(12,249,34,264,new Color32(74,142,149,255),true);
            Area(1,271,10,283,new Color32(229,139,28,255),true);
        }
        void OutlinePixel(int x,int z){int i=z*side+x;pixels[i]=Color32.Lerp(pixels[i],new Color32(30,49,48,255),.45f);}
        void EndHighlight()
        {
            Shader.SetGlobalFloat(Reveal,0);highlighting=false;
            previewLevel=-1;
            if(terrain&&highlightTerrain&&save&&save.burial)save.burial.SetPreviewDistance(0);
            if(scanKey)SandHudArt.SetKey(scanKey,Glyph.Scan);
            if(scanTimer)scanTimer.enabled=false;
        }
        void OnDisable(){CloseMap();if(highlighting)EndHighlight();}
        void OnDestroy()
        {
            Shader.SetGlobalVector("_MinerCampBounds",Vector4.zero);
            Shader.SetGlobalVector("_MinerApproachBounds",Vector4.zero);
            if(terrain&&terrain.materialTemplate==highlightTerrain)terrain.materialTemplate=originalTerrain;
            if(station)Destroy(station.gameObject);
            if(mapTexture)Destroy(mapTexture);
            if(highlightTerrain)Destroy(highlightTerrain);
        }
        static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static void Legend(Transform parent,string text,float y,Color color)
        {
            Icon(parent,Glyph.Round,TL,576,y,20,color);
            Caption(parent,text,TL,687,y,170,31,19,Cream,TextAlignmentOptions.Left);
        }
        static RectTransform Marker(string name,Transform parent,Color color,float size)
        {var r=Rect(name,parent,Vector2.one*.5f,Vector2.one*.5f);r.sizeDelta=Vector2.one*size;r.gameObject.AddComponent<Image>().color=color;r.GetComponent<Image>().raycastTarget=false;return r;}
    }
}
