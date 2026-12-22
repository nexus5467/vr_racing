using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using System;
using System.Linq;
using System.Collections.Generic;
using VRRacing.Finale;

public static class NEW_R08_Setup
{
    const string Root="Assets/NEW_R08/";
    const string Menu="Tools/VR Racing/NEW R08/";
    static Dictionary<string,Material> cache=new Dictionary<string,Material>();
    static GameObject Find(string n)=>SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(o=>o.name==n&&o.activeSelf);
    static Material Get(string id)
    {
        if(!cache.TryGetValue(id,out var m)||!m)
        {
            m=AssetDatabase.LoadAssetAtPath<Material>(Root+"Surfaces/"+id+".mat");
            if(!m)throw new InvalidOperationException("Missing material "+id);
            cache[id]=m;
        }
        return m;
    }
    static string Palette(string n,int j)
    {
        if(n=="Road")return "NightAsphalt";
        if(n=="Kawagebo_Inspired_Range")return "SnowLine";
        if(n.StartsWith("Scree")||n=="FirHeadland")return "BlueCliff";
        if(n=="FirTreeLine")return j==4?"FirCap":"Spruce";
        if(n=="Canopy"||j==6)return "CanopyGlass";
        if(n=="Markings")return j==3?"Carbon":"IcePaint";
        if(n=="Barriers")return j==4?"FrozenRail":j==1?"RoadWall":"RailBase";
        if(n=="Ribs_Pylons")return j==4?"IceBeacon":j==1?"RailBase":"BlueIron";
        if(n=="FinishFins")return j==4?"ApronLight":j==3?"Carbon":"Copper";
        if(n=="WindSculptedCloudSea")return "SilverSea";
        if(n.StartsWith("Spillway"))return "Fall";
        if(n.StartsWith("Massif")||n=="Crags")return "HangingRock";
        if(n.StartsWith("Plinth"))return j==2?"Copper":j==1?"CutStone":"PortLime";
        if(n.StartsWith("Viaduct"))return j==0?"BridgeIce":"CutStone";
        if(n.StartsWith("Packet"))return j==3?"CabinLights":j==2?"AirshipBrass":j==1?"AirshipBlue":"Canvas";
        if(n.StartsWith("CloudTram"))return j==4?"Lamp":j==3?"CabinLights":j==2?"AirshipBrass":"Carriage";
        if(n.StartsWith("LampPair")||n=="Dispatch"||n=="Dispatch_L")return j==4?"Lamp":j==3?"Clock":j==2?"Copper":"PortLime";
        if(n.StartsWith("House"))return j==3?"LitWindows":j==2?"TiledRoof":j==1?"Stucco":"WindowTrim";
        if(n.StartsWith("Booth"))return j==4?"Lamp":j==3?"Sign":j==2?"Vermilion":j==1?"Cedar":"Sail";
        if(n.StartsWith("Pergola"))return j==4?"Lamp":j==3?"Copper":j==2?"Cedar":j==1?"AquaSail":"Sail";
        if(n.StartsWith("Platform"))return j==2?"BlueIron":j==1?"Floor":"Cedar";
        if(n.StartsWith("Courtyard"))return j==2?"Spruce":"Cedar";
        if(n.StartsWith("Luggage")||n=="Freight")return j==2?"Copper":"Cedar";
        if(n.StartsWith("Lift_")||n=="Departures")return j==4?"Lamp":j==3?"Sign":j==2?"BlueIron":"WindowTrim";
        if(n=="Overlook"||n.StartsWith("AirPier"))return j==2?"BlueIron":j==0?"ApronCanopy":"Copper";
        if(n.StartsWith("Balcony"))return j==2?"TiledRoof":j==1?"CutStone":"BridgeIce";
        if(n.StartsWith("MountainPagoda"))return j==2?"DeepTeal":j==1?"Vermilion":"TempleGold";
        if(n.StartsWith("Windport"))return j==3?"LitWindows":j==2?"DeepTeal":j==1?"WindowTrim":"ApronCanopy";
        if(n.StartsWith("Meridian"))return j==5?"Sign":j==3?"LitWindows":j==2?"DeepTeal":j==1?"Copper":"PortLime";
        if(n.StartsWith("CloudTheatre"))return j==2?"TempleGold":j==1?"CutStone":"PortLime";
        if(n.StartsWith("Orchard"))return j==2?"Spruce":j==1?"Lamp":"PortLime";
        return j==4?"Lamp":j==3?"LitWindows":j==2?"DeepTeal":j==1?"CutStone":"PortLime";
    }
    static void Change(Renderer r,Material[] materials)
    {
        Undo.RecordObject(r,"R08 finish");
        r.sharedMaterials=materials;
        r.shadowCastingMode=ShadowCastingMode.Off;
        r.lightProbeUsage=LightProbeUsage.Off;
        r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
    }
    static int Index(Material m)
    {
        if(!m || !m.name.StartsWith("Clay") || !int.TryParse(m.name.Substring(4),out int v))
            throw new InvalidOperationException("Expected R06/R07 Clay material. Install on a fresh scene copy.");
        return v;
    }
    static void Step(Action task)
    {
        if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Use Edit Mode.");
        Undo.IncrementCurrentGroup();int id=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("NEW R08 - Moonlit finale");
        try{task();Undo.CollapseUndoOperations(id);}
        catch{Undo.RevertAllDownToGroup(id);throw;}
    }
    [MenuItem(Menu+"1 - Apply night look to active finale")]
    public static void Install()=>Step(()=>{
        var instance=Find("NEW_R06_Finale")??Find("NEW_R04_Finale");
        if(!instance||!instance.transform.Find("NEW_R07_Harbour"))throw new InvalidOperationException("First install the R06 finale and R07 harbour.");
        var parent=instance.transform;
        if(parent.Find("NEW_R08_Night"))throw new InvalidOperationException("Already installed.");
        int count=0;
        foreach(var r in instance.GetComponentsInChildren<MeshRenderer>(true))
        {
            var f=r.GetComponent<MeshFilter>();if(!f||!f.sharedMesh)continue;
            string path=AssetDatabase.GetAssetPath(f.sharedMesh);
            if(!path.StartsWith("Assets/NEW_R04/")&&!path.StartsWith("Assets/NEW_R06/")&&!path.StartsWith("Assets/NEW_R07/"))continue;
            string n=f.sharedMesh.name;
            if(n=="StarPoints"||n=="Crescent"){
                Undo.RecordObject(r,"R08 sky");r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r);continue;
            }
            Change(r,r.sharedMaterials.Select(m=>Get(Palette(n,Index(m)))).ToArray());count++;
        }
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"NEW_R08_Night.prefab");
        if(!prefab)throw new InvalidOperationException("Missing night rig");
        var rig=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
        Undo.RegisterCreatedObjectUndo(rig,"R08 night rig");
        rig.transform.localPosition=Vector3.zero;rig.transform.localRotation=Quaternion.identity;rig.transform.localScale=Vector3.one;
        var field=rig.GetComponent<R08LightField>();
        var water=parent.Find("WindSculptedCloudSea");
        var source=water?water.GetComponent<MeshFilter>():null;
        if(!source)source=instance.GetComponentsInChildren<MeshFilter>(true).First(m=>m.sharedMesh&&m.sharedMesh.name=="WindSculptedCloudSea");
        var mist=field.mist.GetComponent<MeshFilter>();
        Undo.RecordObject(mist,"Add mist");mist.sharedMesh=source.sharedMesh;
        PrefabUtility.RecordPrefabInstancePropertyModifications(mist);
        field.Apply();Debug.Log("R08 APPLIED renderers="+count);
    });

    // Only the existing whitebox cabin add-ons are recoloured. Preserve the project's production body and cabin materials.
    [MenuItem(Menu+"2 - Optional night trim for selected R06 812 add-ons")]
    public static void Cabin()=>Step(()=>{
        var p=Selection.activeTransform;
        if(!p||EditorUtility.IsPersistent(p)||!p.gameObject.scene.isLoaded)throw new InvalidOperationException("Select the player car in Hierarchy.");
        while(p&&p.name!="Fer_Visual"&&!p.Find("Fer_Visual"))p=p.parent;
        if(p&&p.name!="Fer_Visual")p=p.Find("Fer_Visual");
        if(!p)throw new InvalidOperationException("Select the player 812.");
        var names=new[]{"Pearl","Nickel","Leather","Grip","Dial","Black"};
        foreach(var name in new[]{"NEW_R06_812_Fixed","Fer_SteerWheel/NEW_R06_812_Rotating"}){
            var t=p.Find(name);if(!t)throw new InvalidOperationException("Missing "+name);
            foreach(var r in t.GetComponentsInChildren<MeshRenderer>(true)){
                string n=r.GetComponent<MeshFilter>().sharedMesh.name;
                Change(r,r.sharedMaterials.Select(m=>{
                    int k=Index(m);
                    if(k==4 && n=="Wheel_Lacing")return Get("Shift");
                    if(k==4 && n=="Instrument_Recess")return Get("Shift");
                    if(n=="Wheel_Rim")return Get(k==3?"Grip":"Black");
                    return Get(names[k]);
                }).ToArray());
            }
        }
    });
}
