using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using VRRacing.Desktop;

public static class R09Bake
{
    const string Root="Assets/NEW_R09/";
    const string Paint="Assets/NEW_R08_Garage/Finishes/";
    static T Get<T>(string name) where T:UnityEngine.Object
    {
        var item=AssetDatabase.LoadAssetAtPath<T>(name);
        if(!item)throw new InvalidOperationException("Missing "+name);
        return item;
    }
    static AudioClip[] Group(string names) => names.Split(' ').Select(n=>Get<AudioClip>(Root+"Audio/"+n+".wav")).ToArray();
    [MenuItem("VR Racing/NEW R09/Rebuild desktop mix")]
    public static void Build()
    {
        const string asset=Root+"Resources/R09Mix.asset";
        AssetDatabase.StartAssetEditing();
        try{
            foreach(var id in AssetDatabase.FindAssets("t:AudioClip",new[]{Root+"Audio"})){
                var path=AssetDatabase.GUIDToAssetPath(id);
                var clip=Get<AudioClip>(path);
                var importer=(AudioImporter)AssetImporter.GetAtPath(path);
                var settings=importer.defaultSampleSettings;
                var load=clip.length>10?AudioClipLoadType.CompressedInMemory:AudioClipLoadType.DecompressOnLoad;
                float quality=clip.length>30?.76f:clip.length>10?.66f:.83f;
                if(settings.loadType==load&&settings.compressionFormat==AudioCompressionFormat.Vorbis&&Mathf.Abs(settings.quality-quality)<.001f)continue;
                settings.quality=quality;
                settings.loadType=load;
                settings.compressionFormat=AudioCompressionFormat.Vorbis;
                importer.defaultSampleSettings=settings;
                importer.SaveAndReimport();
            }
        }finally{AssetDatabase.StopAssetEditing();}
        var bank=AssetDatabase.LoadAssetAtPath<R09AudioBank>(asset);
        if(!bank){bank=ScriptableObject.CreateInstance<R09AudioBank>();AssetDatabase.CreateAsset(bank,asset);}
        bank.score=Group("GlassArcs Switchbacks Lighthouse");
        bank.ambient=Group("Boulevard Canopy Narrows Suspension Thermocline Plateau Concourse");
        bank.accents=Group("Relay Rift CableWhip Slab Apex Rival Drop Boost");
        bank.engines=Group("Velvet12 Hammer8 Sprint4 ArcMotor Tour6");
        if(bank.score.Any(c=>c.samples!=bank.score[0].samples||c.frequency!=bank.score[0].frequency))
            throw new InvalidOperationException("Stem lengths or rates differ");
        var shader=Shader.Find("VRRacing/NewR09/Contact");
        if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Contact shader unavailable");
        const string mat=Root+"Shaders/Contact.mat";
        var contact=AssetDatabase.LoadAssetAtPath<Material>(mat);
        if(!contact){contact=new Material(shader);AssetDatabase.CreateAsset(contact,mat);}
        bank.contact=contact;
        bank.brakes=Get<Material>(Paint+"Tail.mat");
        bank.liveries=new[]{"Racing_Blue","Track_Orange","Silver"}.Select(n=>Get<Material>(Paint+"Paint_"+n+".mat")).ToArray();
        EditorUtility.SetDirty(bank);AssetDatabase.SaveAssets();
        Debug.Log("R09 mix bank ready, master length "+bank.score[0].length);
    }
}
