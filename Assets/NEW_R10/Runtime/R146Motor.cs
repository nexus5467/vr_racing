using System;
using System.Collections.Generic;
using UnityEngine;
using PG;
using Part=VRRacing.Desktop.R146Band.Part;

namespace VRRacing.Desktop
{
    // Installed on the desktop fleet. The car package continues to drive all
    // source volumes, RPM pitch, turbo load and one-shot transients.
    [DefaultExecutionOrder(1930),DisallowMultipleComponent]
    public sealed class R146Motor : MonoBehaviour
    {
        readonly List<R146Band> bands=new List<R146Band>(6);
        CarController driver;
        R09Soundscape mix;
        bool pending,high;
        int attempts;
        public int Sources=>bands.Count;

        void OnEnable(){
            PlayerVehicleSwitcher.PlayerVehicleChanged+=Select;
            AudioSettings.OnAudioConfigurationChanged+=Rebind;
            var sw=FindObjectOfType<PlayerVehicleSwitcher>();
            if(sw)Select(sw.CurrentCar);
        }

        void OnDisable(){
            PlayerVehicleSwitcher.PlayerVehicleChanged-=Select;
            AudioSettings.OnAudioConfigurationChanged-=Rebind;
            Detach();
        }

        void Rebind(bool changed){Select(driver);}
        void Select(CarController next){
            driver=next;pending=true;high=false;attempts=0;
        }

        void Detach(){
            foreach(var b in bands)if(b){b.enabled=false;Destroy(b);}
            bands.Clear();
        }

        void Attach(AudioSource s,Part part){
            if(!s||!s.loop||!s.clip||!s.enabled||s.bypassEffects)return;
            // Audio filters affect every source on the same object.
            if(s.GetComponents<AudioSource>().Length!=1||s.GetComponent<AudioListener>())return;
            var b=s.GetComponent<R146Band>();
            if(!b)b=s.gameObject.AddComponent<R146Band>();
            b.Bind(s,part);
            b.enabled=true;
            bands.Add(b);
        }

        bool Fit(){
            if(!mix)mix=FindObjectOfType<R09Soundscape>();
            var sfx=driver.GetComponentInChildren<CarSFX>();
            // Vehicle changes may fire after Start on the previous car. MuscleCarSFX
            // clones three engine loops from an empty source on the following Start.
            if(++attempts<3)return false;
            if((!sfx||!mix||!mix.Tone||!mix.Tone.clip)&&attempts<12)return false;
            var sources=sfx?sfx.GetComponentsInChildren<AudioSource>():Array.Empty<AudioSource>();
            if(attempts<12){
                bool ready=false;
                foreach(var s in sources)if(s.clip&&s.loop&&(s.name=="EngineSource"||
                    s.name.StartsWith("Engine source (",StringComparison.Ordinal))){ready=true;break;}
                if(!ready)return false;
            }
            // Detach only obsolete objects. The persistent R09 tone must not
            // be destroyed and reattached during a switch in the same frame.
            AudioSource layer=mix?mix.Tone:null;
            foreach(var b in bands)if(b&&b.Source!=layer&&(!sfx||!b.transform.IsChildOf(sfx.transform))){
                b.enabled=false;Destroy(b);
            }
            bands.Clear();
            if(sfx){
                foreach(var s in sources){
                    if(!s.clip)continue;
                    string label=s.name;
                    if(label=="EngineSource"||label.StartsWith("Engine source (",StringComparison.Ordinal))
                        Attach(s,Part.Combustion);
                    else if(label=="TurboSource")Attach(s,Part.Turbo);
                }
            }
            if(layer&&layer.clip){
                string key=layer.clip.name;
                Attach(layer,key=="ArcMotor"?Part.Electric:key=="Velvet12"?Part.Harmonic:Part.Other);
            }
            #if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log(Describe());
            #endif
            return true;
        }

        public string Describe(){
            string detail="R146 motor "+(driver?driver.name:"none")+" count="+bands.Count;
            foreach(var b in bands)if(b&&b.Source&&b.Source.clip)
                detail+=$" {b.Role}/{b.Source.clip.name} pitch={b.Source.pitch:F3} vol={b.Source.volume:F3} blocks={b.Blocks}";
            return detail;
        }

        void LateUpdate(){
            if(!driver){if(pending){Detach();pending=false;}return;}
            if(pending){
                if(!Fit())return;
                pending=false;
            }
            float load=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.26f,.90f,driver.EngineRPM/Mathf.Max(1,driver.MaxRPM)));
            float cabin=mix&&mix.Cabin?1:.73f;
            foreach(var b in bands){
                if(!b||!b.Source)continue;
                float strength=b.Role==Part.Turbo?.83f+.17f*load:
                    b.Role==Part.Combustion?.42f+.56f*load:
                    b.Role==Part.Electric?.46f+.47f*load:
                    b.Role==Part.Harmonic?.32f+.55f*load:.12f+.34f*load;
                b.Control(cabin*strength);
            }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(!high&&load>.76f){
                high=true;
                Debug.Log($"R146 high rpm={driver.EngineRPM:F0} load={load:F3} cabin={cabin:F2} "+Describe());
            }
#endif
        }
    }
}
