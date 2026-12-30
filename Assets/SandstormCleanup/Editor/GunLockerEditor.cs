using UnityEngine;
using UnityEditor;
using SandstormCleanup;
using TMPro;

[CustomEditor(typeof(GunLocker))]
public class GunLockerEditor : Editor
{
    [MenuItem("Tools/Sand Miner/Select vacuum guns")]
    public static void SelectLocker()
    {
        var c=Object.FindFirstObjectByType<GunLocker>();
        if(c)Selection.activeGameObject=c.gameObject;
        else Debug.LogWarning("Open Sand_Miner to inspect the vacuum guns.");
    }
    int slot,power,range,tank;
    static void Visible(GameObject obj,bool on)
    {
        if(!obj || obj.activeSelf==on)return;
        Undo.RecordObject(obj,"Preview equipment");obj.SetActive(on);
    }
    static void Text(TMP_Text label,string value)
    {
        Undo.RecordObject(label,"Preview equipment");label.text=value;
    }
    public override void OnInspectorGUI()
    {
        var c=(GunLocker)target;
        if(!c.save || c.models.Length!=3){DrawDefaultInspector();return;}
        EditorGUILayout.LabelField("Outpost • Vacuum cupboard",EditorStyles.boldLabel);
        slot=GUILayout.Toolbar(slot,new[]{c.models[0].label,c.models[1].label,c.models[2].label});
        var model=c.models[slot];
        if(Application.isPlaying)
        {
            EditorGUILayout.LabelField(c.Owned(slot)?slot==c.Equipped?"Equipped":"Owned":c.Unlocked(slot)?"Available":"Locked");
            EditorGUILayout.LabelField($"{c.Power(slot):N0} kg/s   /   {c.Reach(slot):0.#} m   /   {c.Tank(slot):N1} kg");
        }
        else
        {
            power=EditorGUILayout.IntSlider("Power",power,0,8);
            range=EditorGUILayout.IntSlider("Range and width",range,0,8);
            tank=EditorGUILayout.IntSlider("Tank",tank,0,8);
            float f=Mathf.Pow(c.growth,range);
            string stats=$"{c.basePower*Mathf.Pow(c.growth,power):N0} kg/s   •   {model.reach*f:0.#} m reach   •   {model.tank*Mathf.Pow(c.growth,tank):N1} kg";
            EditorGUILayout.HelpBox(stats+$"\nBrush radius {model.radius*Mathf.Sqrt(f):0.#} m   /   {model.price:N0} coins\n"+Requirement(model),MessageType.Info);
            if(GUILayout.Button("Preview cupboard in Game view"))Show(c,1,stats);
            if(GUILayout.Button("Preview upgrades in Game view"))Show(c,2,stats);
            if(GUILayout.Button("Return to gameplay HUD"))Show(c,0,stats);
            EditorGUILayout.HelpBox("Preview changes use Undo. Edit the models and price tables below. Keep the three slots in order.",MessageType.None);
        }
        DrawDefaultInspector();
    }
    static string Requirement(GunLocker.Model model)=>model.unlockKg>0?$"Clean {model.unlockKg:N0} kg of sand":"Company issue";
    void Show(GunLocker c,int mode,string stats)
    {
        var tutorial=new SerializedObject(Object.FindFirstObjectByType<OutpostTutorial>());
        GameObject Get(string id)=>((Transform)tutorial.FindProperty(id).objectReferenceValue).gameObject;
        Visible(Get("controls"),mode==0);Visible(Get("panel"),mode==1);
        Visible(c.upgradePanel,mode==2);
        if(mode==1)
        {
            foreach(string id in new[]{"artifacts","collectables","map","detail"})Visible(Get(id),false);
            Visible(c.save.campaign.board,false);
            Visible(Get("equipment"),true);
            Text(c.shelfTitle,stats);Text(c.description,Requirement(c.models[slot]));
            Text(c.equippedLabel,slot==0?"Free company issue":$"{c.models[slot].price:N0} coins");
            Visible(c.buyOnly.gameObject,false);Visible(c.action.gameObject,true);
            Text(c.actionText,slot==0?"Claim free":"Track requirement");
        }
        if(mode==2)
        {
            Visible(c.question,false);
            var model=c.models[slot];
            float f=Mathf.Pow(c.growth,range);
            int[] levels={range,power,tank};
            string[] labels={"Range & width","Power","Tank capacity"};
            string[] values={$"{model.reach*f:0.#} m   /   {model.radius*Mathf.Sqrt(f):0.#} m radius",$"{c.basePower*Mathf.Pow(c.growth,power):N0} kg/s",$"{model.tank*Mathf.Pow(c.growth,tank):N0} kg"};
            for(int i=0;i<3;i++)
            {
                Text(c.captions[i],labels[i]+"   /   "+model.label);
                Text(c.values[i],"Lv "+levels[i]+"   •   "+values[i]);
                Text(c.costs[i],levels[i]>=c.prices.Length?"MAX":c.prices[levels[i]].ToString("N0"));
            }
        }
        SceneView.RepaintAll();
    }
}
