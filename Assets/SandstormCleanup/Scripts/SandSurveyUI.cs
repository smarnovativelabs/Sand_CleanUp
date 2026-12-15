using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SandstormCleanup
{
    // One small CPU texture; no extra camera, render texture or per-frame scene scans.
    public sealed class SandSurveyUI : MonoBehaviour
    {
        const int Resolution=256;
        static readonly int Reveal=Shader.PropertyToID("_SandRevealAmount");
        static readonly int Floor=Shader.PropertyToID("_SandRevealFloor");
        SaveSystem save;
        VacuumGun vacuum;
        GameObject mapPanel;
        RectTransform mapRect,playerMarker,truckMarker;
        RectTransform[] binMarkers;
        Bounds[] structures;
        Bounds world;
        Texture2D mapTexture;
        readonly Color32[] pixels=new Color32[Resolution*Resolution];
        TMP_Text highlightLabel;
        Terrain terrain;
        Material originalTerrain,highlightTerrain;
        float highlightUntil,nextMapRefresh;
        int previewLevel=-1,previewTier=-1;
        int row=-1,renderedRevision=-1,buildingRevision;
        bool wasBlocked,highlighting;

        public void Initialize(RectTransform safe,SaveSystem saveSystem,VacuumGun gun,TMP_Text label)
        {
            save=saveSystem;vacuum=gun;highlightLabel=label;
            Shader.SetGlobalVector("_MinerCampBounds",MinerCamp.Active(save)?
                new Vector4(MinerCamp.Left,MinerCamp.Right,MinerCamp.StartZ,1):Vector4.zero);
            if(save.burial)
            {
                world=save.burial.SurveyBounds;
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
            mapTexture=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false,true);
            mapTexture.name="Live sand coverage map";mapTexture.filterMode=FilterMode.Point;mapTexture.wrapMode=TextureWrapMode.Clamp;
            for(int i=0;i<pixels.Length;i++)pixels[i]=new Color32(179,120,55,255);
            mapTexture.SetPixels32(pixels);mapTexture.Apply(false,false);
            mapPanel=Rect("Sand coverage map",safe,Vector2.zero,Vector2.one).gameObject;
            mapPanel.AddComponent<Image>().color=new Color(.025f,.065f,.075f,.98f);
            Label(mapPanel.transform,"SAND SURVEY  |  NORTH UP",new Vector2(.15f,.89f),new Vector2(.85f,.97f),26);
            var area=Rect("Map area",mapPanel.transform,new Vector2(.19f,.20f),new Vector2(.81f,.87f));
            mapRect=Rect("Coverage",area,Vector2.zero,Vector2.one);
            var fit=mapRect.gameObject.AddComponent<AspectRatioFitter>();fit.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fit.aspectRatio=1;
            var image=mapRect.gameObject.AddComponent<RawImage>();image.texture=mapTexture;image.raycastTarget=false;
            playerMarker=Marker("YOU",mapRect,new Color(.25f,.85f,1),16);
            binMarkers=new RectTransform[vacuum.bins.Length];
            for(int i=0;i<binMarkers.Length;i++)binMarkers[i]=Marker("DROP-OFF",mapRect,Color.white,9);
            if(vacuum.truck)truckMarker=Marker("TRUCK",mapRect,new Color(1,.65f,.1f),12);
            playerMarker.SetAsLastSibling();
            Label(mapPanel.transform,"<color=#B37837>SAND</color>   <color=#F2C66C>PARTLY CLEANED</color>   <color=#35AA97>CLEARED</color>",new Vector2(.10f,.12f),new Vector2(.90f,.19f),18);
            Label(mapPanel.transform,vacuum.truck?"BLUE: YOU    |    AMBER: TRUCK    |    WHITE: BASE CAMP":"BLUE: YOU   |   WHITE: DROP-OFF   |   OUTLINES: CITY STRUCTURES",new Vector2(.10f,.06f),new Vector2(.90f,.12f),15);
            Label(mapPanel.transform,"Ground sand coverage updates as you clean",new Vector2(.15f,.01f),new Vector2(.85f,.06f),14);
            var close=Rect("Close map",mapPanel.transform,new Vector2(.84f,.89f),new Vector2(.98f,.98f));
            close.gameObject.AddComponent<Image>().color=new Color(.12f,.29f,.31f);
            close.gameObject.AddComponent<Button>().onClick.AddListener(CloseMap);
            Label(close,"CLOSE",Vector2.zero,Vector2.one,20);
            mapPanel.SetActive(false);
        }
        public void Highlight()
        {
            highlightUntil=Time.unscaledTime+5;
            if(terrain&&highlightTerrain)save.burial.SetPreviewDistance(10000);
            highlighting=true;
            Shader.SetGlobalFloat(Floor,save.burial?save.burial.excavationFloor:0);
        }
        public void ToggleMap(){if(save.player.Ladder && save.player.Ladder.IsClimbing)return;if(mapPanel.activeSelf)CloseMap();else OpenMap();}
        void OpenMap()
        {
            wasBlocked=vacuum.original.player.input.Blocked;
            vacuum.original.player.input.Blocked=true;
            mapPanel.SetActive(true);mapPanel.transform.SetAsLastSibling();nextMapRefresh=0;
        }
        public void CloseMap()
        {
            if(!mapPanel||!mapPanel.activeSelf)return;
            mapPanel.SetActive(false);
            if(vacuum&&vacuum.original&&vacuum.original.player)vacuum.original.player.input.Blocked=wasBlocked;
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
                float left=highlightUntil-Time.unscaledTime;
                if(left<=0)EndHighlight();
                else {Shader.SetGlobalFloat(Reveal,Mathf.Min(1,left*2)*(.7f+.12f*Mathf.Sin(Time.unscaledTime*5)));highlightLabel.text="SAND SCAN  "+Mathf.CeilToInt(left)+"s";}
            }
            if(!mapPanel.activeSelf)return;
            Place(playerMarker,vacuum.original.player.transform.position);
            if(truckMarker)Place(truckMarker,vacuum.truck.transform.position);
            for(int i=0;i<binMarkers.Length;i++)if(vacuum.bins[i])Place(binMarkers[i],vacuum.bins[i].transform.position);
            if(!save.burial)return;
            if(row<0&&Time.unscaledTime>=nextMapRefresh&&renderedRevision!=save.burial.SurveyRevision)
            {row=0;buildingRevision=save.burial.SurveyRevision;}
            if(row<0)return;
            // Spread 65k samples over 16 frames; upload only the completed map.
            int end=Mathf.Min(row+16,Resolution);
            for(int z=row;z<end;z++)for(int x=0;x<Resolution;x++)pixels[z*Resolution+x]=save.burial.SurveyColor(x/(float)(Resolution-1),z/(float)(Resolution-1));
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
            if(features!=null&&features.Length==pixels.Length)
            {
                // Merged FBX groups span whole districts. Draw the actual streets and roofs.
                for(int i=0;i<features.Length;i++)
                {
                    if(features[i]==1)pixels[i]=Color32.Lerp(pixels[i],new Color32(250,228,178,255),.48f);
                    else if(features[i]==2)pixels[i]=Color32.Lerp(pixels[i],new Color32(30,49,48,255),.43f);
                }
                return;
            }
            foreach(var bounds in structures)
            {
                var min=UV(bounds.min)*(Resolution-1);var max=UV(bounds.max)*(Resolution-1);
                int x0=(int)min.x,x1=(int)max.x,z0=(int)min.y,z1=(int)max.y;
                for(int x=x0;x<=x1;x++){OutlinePixel(x,z0);OutlinePixel(x,z1);}
                for(int z=z0+1;z<z1;z++){OutlinePixel(x0,z);OutlinePixel(x1,z);}
            }
        }
        void OutlinePixel(int x,int z){int i=z*Resolution+x;pixels[i]=Color32.Lerp(pixels[i],new Color32(30,49,48,255),.45f);}
        void EndHighlight()
        {
            Shader.SetGlobalFloat(Reveal,0);highlighting=false;
            previewLevel=-1;
            if(terrain&&highlightTerrain&&save&&save.burial)save.burial.SetPreviewDistance(0);
            if(highlightLabel)highlightLabel.text="HIGHLIGHT SAND";
        }
        void OnDisable(){CloseMap();if(highlighting)EndHighlight();}
        void OnDestroy()
        {
            Shader.SetGlobalVector("_MinerCampBounds",Vector4.zero);
            if(terrain&&terrain.materialTemplate==highlightTerrain)terrain.materialTemplate=originalTerrain;
            if(mapTexture)Destroy(mapTexture);
            if(highlightTerrain)Destroy(highlightTerrain);
        }
        static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();r.SetParent(parent,false);r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static TMP_Text Label(Transform parent,string text,Vector2 min,Vector2 max,int size)
        {var r=Rect(text,parent,min,max);var t=r.gameObject.AddComponent<TextMeshProUGUI>();t.text=text;t.fontSize=size;t.color=Color.white;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;return t;}
        static RectTransform Marker(string name,Transform parent,Color color,float size)
        {var r=Rect(name,parent,Vector2.one*.5f,Vector2.one*.5f);r.sizeDelta=Vector2.one*size;r.gameObject.AddComponent<Image>().color=color;r.GetComponent<Image>().raycastTarget=false;return r;}
    }
}
