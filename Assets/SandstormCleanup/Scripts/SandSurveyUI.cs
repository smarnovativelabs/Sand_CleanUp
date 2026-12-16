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
        const int Resolution=256, CampRows=16;
        int side, margin;
        static readonly int Reveal=Shader.PropertyToID("_SandRevealAmount");
        static readonly int Floor=Shader.PropertyToID("_SandRevealFloor");
        SaveSystem save;
        VacuumGun vacuum;
        [SerializeField] GameObject mapPanel;
        [SerializeField] RectTransform mapRect,playerMarker,truckMarker,machineMarker;
        [SerializeField] RectTransform[] binMarkers;
        Bounds[] structures;
        Bounds world;
        Texture2D mapTexture;
        RectTransform station,stationTruck,stationPlayer;
        TMP_Text cleared;
        float nextStationCheck;
        int stationRevision=-1;
        Color32[] pixels;
        [SerializeField] Button scanKey;
        [SerializeField] GameObject controls;
        [SerializeField] Image scanTimer;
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
            mapPanel.SetActive(false);
            Shader.SetGlobalVector("_MinerCampBounds",MinerCamp.Active(save)?
                new Vector4(MinerCamp.Left,MinerCamp.Right,MinerCamp.StartZ,1):Vector4.zero);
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
                var shader=Resources.Load<Shader>("SandTerrainHighlight");
                if(shader&&originalTerrain)
                {
                    highlightTerrain=new Material(originalTerrain);
                    highlightTerrain.shader=shader;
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
            mapTexture.name="Live sand coverage map";mapTexture.filterMode=FilterMode.Point;mapTexture.wrapMode=TextureWrapMode.Clamp;
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(36,59,64,255);
            mapTexture.SetPixels32(pixels);mapTexture.Apply(false,false);
            mapRect.GetComponent<RawImage>().texture=mapTexture;
            if(save.burial && MinerCamp.Active(save))BuildStation();
        }

        void BuildStation()
        {
            var house=GameObject.Find("Countainer_House");
            if(!house)return;
            var wall=new GameObject("Outpost | Digital survey",typeof(RectTransform),typeof(Canvas));
            station=(RectTransform)wall.transform;
            var mount=house.transform.Find("Base_Container/Survey mount") ?? house.transform.Find("Survey mount");
            station.SetParent(mount?mount:house.transform,false);
            // Face the entrance from the recess between the cabinets above the ground-floor desk.
            station.localPosition=mount?Vector3.zero:new Vector3(-174.12f,3.13f,72.85f);
            station.localRotation=mount?Quaternion.identity:Quaternion.Euler(0,90,0);
            station.localScale=Vector3.one*.004f;
            station.sizeDelta=new Vector2(900,510);
            wall.GetComponent<Canvas>().renderMode=RenderMode.WorldSpace;
            Paint(station,Glyph.Panel,Color.white);
            var screen=Box(station,"City scan",Center,-196,0,442,442);
            var surface=screen.gameObject.AddComponent<RawImage>();
            surface.texture=mapTexture;surface.raycastTarget=false;
            stationTruck=Marker("Truck",screen,Amber,13);
            stationPlayer=Marker("Player",screen,Color.cyan,12);
            Caption(station,"RIDGE  /  07     +     LIVE",Center,225,194,350,36,23,Mint);
            Caption(station,"CITY SURVEY",Center,225,145,356,58,46,Cream);
            cleared=Caption(station,"SCANNING",Center,225,89,350,44,32,Amber);
            void KeyRow(string label,int y,Color color)
            {
                Marker(label,station,color,18).anchoredPosition=new Vector2(122,y);
                Caption(station,label,Center,281,y,258,36,26,Cream,TextAlignmentOptions.Left);
            }
            // The survey texture stores linear RGB, while UI vertex colors are sRGB.
            KeyRow("Sand",32,((Color)new Color32(179,120,55,255)).gamma);
            KeyRow("Partly cleared",-8,((Color)new Color32(242,198,108,255)).gamma);
            KeyRow("Cleared",-48,((Color)new Color32(53,170,151,255)).gamma);
            KeyRow("You",-88,Color.cyan);
            Marker("Truck key",station,Amber,18).anchoredPosition=new Vector2(257,-88);
            Caption(station,"Truck",Center,340,-88,116,36,26,Cream,TextAlignmentOptions.Left);
            wall.SetActive(false);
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
            highlightUntil=Time.time+5;
            scanTimer.enabled=true;
            SandHudArt.SetKey(scanKey,Glyph.Scan,true);
            if(terrain&&highlightTerrain)save.burial.SetPreviewDistance(10000);
            highlighting=true;
            Shader.SetGlobalFloat(Floor,save.burial?save.burial.excavationFloor:0);
        }
        public void ToggleMap(){if(save.player.Ladder && save.player.Ladder.IsClimbing)return;if(mapPanel.activeSelf)CloseMap();else OpenMap();}
        void OpenMap()
        {
            wasBlocked=vacuum.original.player.input.Blocked;
            vacuum.original.player.input.Blocked=true;
            controls.SetActive(false);
            mapPanel.SetActive(true);mapPanel.transform.SetAsLastSibling();nextMapRefresh=0;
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
            if(hud && truckMarker.anchorMin!=uv)truckMarker.anchorMin=truckMarker.anchorMax=uv;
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
                float left=highlightUntil-Time.time;
                scanTimer.fillAmount=left*.2f;
                if(left<=0)EndHighlight();
                else {Shader.SetGlobalFloat(Reveal,Mathf.Min(1,left*2)*(.7f+.12f*Mathf.Sin(Time.unscaledTime*5)));}
            }
            UpdateStation();
            if(!mapPanel.activeSelf && !(station && station.gameObject.activeSelf))return;
            if(mapPanel.activeSelf)
            {
                Place(playerMarker,vacuum.original.player.transform.position);
                if(machineMarker)Place(machineMarker,vacuum.truck.machine.transform.position);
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
                DrawStructures();mapTexture.SetPixels32(pixels);mapTexture.Apply(false,false);
                row=-1;renderedRevision=buildingRevision;nextMapRefresh=Time.unscaledTime+1;
            }
        }
        Vector2 UV(Vector3 p)=>new Vector2(Mathf.Clamp01((p.x-world.min.x)/world.size.x),Mathf.Clamp01((p.z-world.min.z)/world.size.z));
        void Place(RectTransform marker,Vector3 p){var uv=UV(p);marker.anchorMin=marker.anchorMax=uv;marker.anchoredPosition=Vector2.zero;}
        void DrawStructures()
        {
            var features=save.burial.surveyFeatures;
            if(features!=null&&features.Length==Resolution*Resolution)
            {
                // Merged FBX groups span whole districts. Draw the actual streets and roofs.
                for(int i=0;i<features.Length;i++)
                {
                    int dst=(i/Resolution)*side+margin+i%Resolution;
                    if(features[i]==1)pixels[dst]=Color32.Lerp(pixels[dst],new Color32(250,228,178,255),.48f);
                    else if(features[i]==2)pixels[dst]=Color32.Lerp(pixels[dst],new Color32(30,49,48,255),.43f);
                }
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
