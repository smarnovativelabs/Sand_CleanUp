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
        internal MeshRenderer BicycleBell=>System.Array.Find(items,item=>item.code=="CL07").slot;
        [SerializeField] Transform world,projection,city,ramp,route,emblem,glint,exhibits;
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
        void RefreshShelves()
        {
            for(int i=0;i<items.Length;i++)items[i].slot.sharedMaterial=Found(i)?items[i].display:ink;
        }
        void Project()
        {
            city.gameObject.SetActive(!JobActive);
            route.gameObject.SetActive(stage==Stage.Ramp || stage==Stage.Accept);
            ramp.gameObject.SetActive(JobActive);
        }
        void LateUpdate()
        {
            if(!projection || !save)return;
            PresentationFrame();
            if(world.gameObject.activeSelf==(bool)save.Opening)world.gameObject.SetActive(!save.Opening);
            if(!exhibits.gameObject.activeSelf)return;
            if(save.campaign && FirstFinished)
            {
                projection.position=Table;
                save.campaign.Hover();
                return;
            }
            if(save.campaign && save.campaign.reducedMotion){projection.position=Table;return;}
            projection.position=Table+Vector3.up*(hoverHeight*Mathf.Sin(Time.time*hoverSpeed));
            if(JobActive)ramp.Rotate(Vector3.up,Time.deltaTime*spin,Space.World);
        }
        void UpdateWorld(Vector3 p)
        {
            bool near=Planar(p,Table)<16;
            if(exhibits.gameObject.activeSelf!=near)exhibits.gameObject.SetActive(near);
            float cover=save.burial.SurfaceHeight(Goal)-Goal.y;
            if(!save.campaign && JobActive && cover<=.045f)
            {
                save.upgrades.ChangeCoins(reward);
                Advance();
                Notify($"First Return complete   /   +{reward:N0} coins");
            }
            pickup=-1;
            float nearest=3.15f,shine=15;
            for(int i=0;i<items.Length;i++)
            {
                var item=items[i];
                float d=Planar(p,item.site);
                bool show=false;
                if(!Found(i) && d<25)
                {
                    float surface=save.burial.SurfaceHeight(item.site);
                    float depth=surface-item.site.y;
                    show=depth<=.07f;
                    if(show)
                    {
                        // The baked sand floor can sit below a kerb, road or platform collider.
                        // Settle on the first exposed support instead of sinking through it.
                        var pos=item.site;
                        var origin=pos+Vector3.up*(item.depth+.15f);
                        if(Physics.Raycast(origin,Vector3.down,out var support,origin.y-surface+.2f,
                            save.vacuum.QueryMask,QueryTriggerInteraction.Ignore))
                            surface=Mathf.Max(surface,support.point.y);
                        pos.y=surface+.24f;
                        item.field.position=pos;
                        float distance=Vector3.Distance(p,pos);
                        if(distance<nearest && !Physics.Linecast(p,pos,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore))
                        {pickup=i;nearest=distance;}
                    }
                    if(d<shine && depth<.46f)
                    {
                        glint.position=new Vector3(item.site.x,surface+(show?.6f:.09f),item.site.z);
                        glint.rotation=Quaternion.Euler(45,Time.time*125,45);
                        shine=d;
                    }
                }
                if(item.field.gameObject.activeSelf!=show)item.field.gameObject.SetActive(show);
            }
            if(glint.gameObject.activeSelf!=(shine<15))glint.gameObject.SetActive(shine<15);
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
