#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRRacing;
using System;
using System.IO;
using System.Linq;

public static class R08Trial{
 const string scene="Assets/Scenes/RaceTest_NewTrack_2500.unity";
 static void Start(string key){
    if(!Application.isBatchMode)throw new InvalidOperationException("For a fresh batch mode editor only.");
    Directory.CreateDirectory("R08_QA");
    Directory.CreateDirectory("R08_QA/live");
    Directory.CreateDirectory("R08_QA/rightfilm");
    EditorSceneManager.OpenScene(scene);
    Go(key);
 }
 static void Go(string key){
    var car=GameObject.Find("Player Car");
    if(!car||!car.GetComponent<PG.CarController>())throw new Exception("Player");
    Debug.Log("STUDY load "+key+" drift="+(bool)car.GetComponent<ArcadeDriftController>()+" wheels="+car.GetComponentsInChildren<WheelCollider>().Length);
    SessionState.SetString("R08study",key);
    EditorApplication.EnterPlaymode();
 }
 public static void Before(){Start("before");}
 public static void Garage(){Start("garage");} public static void After(){Start("after");}
 public static void Drive(){Start("drive");}
}
#endif
