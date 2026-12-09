var lines=new System.Collections.Generic.List<string>();
foreach(var n in new[]{"Orange","Blue","Pink","Red","Creepy"}) {
 var p=UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/_Can Em All/Prefabs/Can Em All/"+n+"Creature.prefab");
 var c=p.GetComponent<CanEmAll.FactoryCreature>();
 lines.Add(n+" scale "+c.visual.lossyScale+" bones "+string.Join(",",p.GetComponentsInChildren<UnityEngine.Transform>().Where(t=>t.name.Contains("Eye")||t.name=="Head").Select(t=>t.name+":"+t.position))+" collider "+p.GetComponent<UnityEngine.CapsuleCollider>().center.ToString());
}
return string.Join("\n",lines);

