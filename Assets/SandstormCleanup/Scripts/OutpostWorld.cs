using UnityEngine;
using UnityEngine.Rendering;

namespace SandstormCleanup
{
    public sealed partial class OutpostTutorial
    {
        [System.Serializable] class Find
        {
            public string code,label,hint,memory,credit;
            [System.NonSerialized] public float depth;
            [System.NonSerialized] public Material display;
            public Transform field;
            [System.NonSerialized] public Vector3 site;
            public MeshRenderer slot;
        }
        [SerializeField] Find[] items;
        internal MeshRenderer BicycleBell=>System.Array.Find(items,item=>item.code=="CL07").field.GetComponent<MeshRenderer>();
        [SerializeField] Transform world,projection,city,ramp,route,emblem,exhibits;
        [SerializeField] Material ink;
        [SerializeField] float hoverHeight=.055f,hoverSpeed=1.9f,spin=14f;
        [SerializeField] Mesh cube;
        bool Found(int i)=>(Mask & (1<<i))!=0;
        Transform Part(string title,Transform parent,Vector3 pos,Vector3 size,Material mat=null,Mesh mesh=null)
        {
            var obj=new GameObject(title);
            var tr=obj.transform;
            tr.SetParent(parent,false);
            tr.localPosition=pos;tr.localScale=size;
            if(mat)
            {
                obj.AddComponent<MeshFilter>().sharedMesh=mesh?mesh:cube;
                var r=obj.AddComponent<MeshRenderer>();
                r.sharedMaterial=mat;
                r.shadowCastingMode=ShadowCastingMode.Off;
                r.receiveShadows=false;
            }
            return tr;
        }
        static Material SlotMaterial(Find item)
        {
            if(item.display)return item.display;
            if(item.slot && item.slot.sharedMaterial)return item.display=item.slot.sharedMaterial;
            if(item.field && item.field.TryGetComponent<MeshRenderer>(out var fieldRenderer) && fieldRenderer.sharedMaterial)
                return item.display=fieldRenderer.sharedMaterial;
            return null;
        }
        void RefreshShelves(int previewIndex=-1)
        {
            if(items==null)return;
            for(int i=0;i<items.Length;i++)
            {
                var slot=items[i].slot;
                if(!slot)continue;
                var mat=SlotMaterial(items[i]);
                if(mat)slot.sharedMaterial=mat;
                slot.gameObject.SetActive(Found(i) && i!=previewIndex);
            }
        }
        void Project()
        {
            city.gameObject.SetActive(!JobActive);
            route.gameObject.SetActive(stage==Stage.Ramp || stage==Stage.Accept);
            ramp.gameObject.SetActive(JobActive && !save.campaign);
            if(ShowAssignment && save.campaign)
            {
                turnTime=0;
                projection.localRotation=mapNorth;
                scanner.gameObject.SetActive(false);
                if(save.campaign.Ready)save.campaign.ShowTracked();
            }
        }
        void LateUpdate()
        {
            if(!projection || !save)return;
            PresentationFrame();
            if(world.gameObject.activeSelf==(bool)save.Opening)world.gameObject.SetActive(!save.Opening);
            if(!exhibits.gameObject.activeSelf)return;
            if(save.campaign && ShowAssignment)
            {
                projection.position=Table;
                save.campaign.Hover();
                if(!save.Opening && Time.timeScale>0 && save.campaign.focus.gameObject.activeInHierarchy)
                {
                    float speed=save.campaign.reducedMotion?0:spin;
                    float turn=InspectingSite ? siteView.SiteTurn(speed) : speed*Time.deltaTime;
                    if(turn!=0)save.campaign.focus.transform.Rotate(Vector3.up,turn,Space.Self);
                }
                return;
            }
            if(save.campaign && save.campaign.reducedMotion){projection.position=Table;return;}
            projection.position=Table+Vector3.up*(hoverHeight*Mathf.Sin(Time.time*hoverSpeed));
            if(JobActive)ramp.Rotate(Vector3.up,Time.deltaTime*spin,Space.World);
        }
        void UpdateWorld(Vector3 p)
        {
            bool near=Planar(p,Table)<16;
            if(exhibits.gameObject.activeSelf!=near)
            {
                exhibits.gameObject.SetActive(near);
                if(near && ShowAssignment && save.campaign && save.campaign.Ready)save.campaign.ShowTracked();
            }
            float cover=save.burial.SurfaceHeight(Goal)-Goal.y;
            if(!save.campaign && JobActive && cover<=.045f)
            {
                save.upgrades.ChangeCoins(reward);
                Advance();
                Notify($"First Return complete   /   +{reward:N0} coins");
            }
        }
        bool TryRecoverFind(Vector3 player)
        {
            if(!issued)return false;
            float range=Mathf.Max(25f,save.vacuum.Range+save.vacuum.Radius);
            for(int i=0;i<items.Length;i++)
            {
                if(Found(i))continue;
                var item=items[i];
                if(Planar(player,item.site)>range)continue;
                // Compare against the original cover cached before loading terrain progress.
                float remaining=save.burial.SurfaceHeight(item.site)-item.site.y;
                if(item.depth<=0 || remaining>=item.depth*.3f)continue;
                Mask|=1<<i;
                item.field.gameObject.SetActive(false);
                RefreshShelves();
                Reveal(i);
                save.SaveInBackground();
                nextTick=0;
                return true; // One review at a time when a stroke exposes multiple finds.
            }
            return false;
        }
        Vector3 last;
        int steps;
        void Trail()
        {
            var p=save.player.player.transform.position;
            if(steps>=8 || Planar(p,last)<.55f)return;
            last=p;
            var spot=p+eye.right*(steps%2==0?.15f:-.15f);
            if(!Physics.Raycast(spot,Vector3.down,out var hit,2.5f,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore))return;
            var mark=Part("Footprint",world,hit.point+hit.normal*.015f,new(.13f,.015f,.28f),ink);
            mark.rotation=Quaternion.Euler(0,eye.eulerAngles.y,0);
            steps++;Destroy(mark.gameObject,6);
        }
    }
}
