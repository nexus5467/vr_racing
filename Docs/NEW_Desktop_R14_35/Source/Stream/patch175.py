from pathlib import Path
import hashlib,sys,json
root=Path(sys.argv[1])
d=Path(__file__).resolve().parents[1]
p=Path('Assets/NEW_R10/Runtime/R10Fleet.cs')
raw=(root/p).read_bytes()
s=raw.decode('utf8').replace('\r\n','\n')
assert 'ProbeRearMs' not in s
def patch(a,b):
    global s
    assert s.count(a)==1,a
    s=s.replace(a,b)
patch('''        int initialUploadBuffer;''','''        // NEW R14.35. Use actual rear camera submissions during grid setup.
        // The asynchronous ocean primer may otherwise submit between two
        // mirror updates. Never schedule an extra camera render for this.
        readonly List<Material> rearVariants=new List<Material>(32);
        Mesh rearPrimer;
        int submitted;
        R11Companion pair;
        readonly float[] rearDistances=new float[32];
        float lastRearRange;
        bool rearUnder;
        int underwaterViews,reefCuts,guardedViews;
        void ReadRearMaterials(){
            pair=GetComponent<R11Companion>();
            var pages=FindObjectOfType<R163ReefPages>();
            if(!pages||pages.palette==null||!view||view.XrActive||!view.DesktopCockpit)return;
            var unique=new HashSet<string>();
            foreach(var m in pages.palette){
                if(!m||!m.shader||!m.shader.isSupported||m.renderQueue>3000)continue;
                if(unique.Add(m.shader.name+"|"+string.Join(";",m.shaderKeywords)))rearVariants.Add(m);
                if(rearVariants.Count>=32)break;
            }
            if(rearVariants.Count==0)return;
            rearPrimer=new Mesh{name="R175 mirror material primer"};
            rearPrimer.vertices=new[]{Vector3.zero,Vector3.zero,Vector3.zero};
            rearPrimer.normals=new[]{Vector3.up,Vector3.up,Vector3.up};
            var tan=new Vector4(1,0,0,1);
            rearPrimer.tangents=new[]{tan,tan,tan};
            rearPrimer.uv=new[]{Vector2.zero,Vector2.zero,Vector2.zero};
            rearPrimer.triangles=new[]{0,1,2};
            rearPrimer.bounds=new Bounds(Vector3.zero,Vector3.one*.08f);
            rearPrimer.UploadMeshData(true);
        }
        void PrimeRear(){
            if(!rearPrimer)return;
            var race=R164Race.Current;
            if(!race||race.Started||view.XrActive||submitted>=rearVariants.Count){
                R161Trace.End("ocean.mirrorGrid",R161Trace.Now,submitted);
                rearVariants.Clear();Destroy(rearPrimer);rearPrimer=null;
                return;
            }
            var eye=rearCamera.transform;
            var pose=Matrix4x4.TRS(eye.position+eye.forward*2,eye.rotation,Vector3.one);
            int end=Mathf.Min(rearVariants.Count,submitted+6);
            while(submitted<end){
                var m=rearVariants[submitted++];
                if(m)Graphics.DrawMesh(rearPrimer,pose,m,0,rearCamera,0,null,ShadowCastingMode.Off,true,null,LightProbeUsage.Off);
            }
        }

        // Keep full coverage of both encounters. Their animated skins can
        // extend far from the root. The large guard is deliberately conservative.
        static bool WhaleBehind(Transform actor,Vector3 eye,Vector3 aim,float far){
            if(!actor||!actor.gameObject.activeInHierarchy)return false;
            var d=actor.position-eye;
            float z=Vector3.Dot(d,aim);
            return z>=-180f && z<far+220f && d.sqrMagnitude<(far+320f)*(far+320f);
        }
        void RearRange(){
            float far=rearCamera.farClipPlane;
            var eye=rearCamera.transform;
            var pos=eye.position;
            bool ocean=R164Course.PlayerStage==5 && pos.y<1.9f &&
                RenderSettings.fog && RenderSettings.fogMode==FogMode.ExponentialSquared;
            float target=0;
            if(ocean){
                underwaterViews++;
                // Restrict only the layer-zero detail cull. The roadway,
                // camera projection and all other layers keep the full range.
                // Fade the budget in with actual depth and local fog.
                float fog=Mathf.Max(.001f,RenderSettings.fogDensity);
                float depth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.9f,-8.5f,pos.y));
                float budget=Mode==0?92:Mode==1?Mathf.Clamp(1.03f/fog,120,184):
                    Mode==2?Mathf.Clamp(1.31f/fog,162,255):Mathf.Clamp(1.58f/fog,214,315);
                float cap=Mathf.Lerp(far,Mathf.Min(far,budget),depth);
                var aim=eye.forward;
                var race=R162Rivals.Current;
                if(race)for(int i=0;i<race.Count;i++){
                    var other=race.DriverRoot(i);
                    if(!other||!other.gameObject.activeInHierarchy)continue;
                    var delta=other.position-pos;
                    float along=Vector3.Dot(delta,aim);
                    if(along>0 && along<far+6f)
                        cap=Mathf.Max(cap,Mathf.Min(far,along+12f));
                }
                if(!pair || !pair.Primary || !pair.Companion ||
                   WhaleBehind(pair.Primary.transform,pos,aim,far) ||
                   WhaleBehind(pair.Companion.transform,pos,aim,far)){
                    cap=far;guardedViews++;
                }
                if(cap<far-.5f){target=cap;reefCuts++;}
            }
            // Zero restores the camera's normal far plane. Reuse the array
            // and avoid native setter calls when the limits haven't changed.
            if(target!=lastRearRange){
                lastRearRange=target;rearDistances[0]=target;
                rearCamera.layerCullDistances=rearDistances;
            }
            if(rearUnder && !ocean){
                R161Trace.End("ocean.mirrorViews",R161Trace.Now,underwaterViews);
                R161Trace.End("ocean.mirrorCulled",R161Trace.Now,reefCuts);
                R161Trace.End("ocean.mirrorGuard",R161Trace.Now,guardedViews);
                underwaterViews=reefCuts=guardedViews=0;
            }
            rearUnder=ocean;
        }
        int initialUploadBuffer;''')
patch('''            gameObject.AddComponent<R160Quality>().Bind(view);''','''            gameObject.AddComponent<R160Quality>().Bind(view);
            ReadRearMaterials();''')
patch('''                rearCamera.allowMSAA=false;rearCamera.allowHDR=false;rearCamera.allowDynamicResolution=false;''','''                rearCamera.allowMSAA=false;rearCamera.allowHDR=false;rearCamera.allowDynamicResolution=false;
                d.volumeLayerMask=0;rearCamera.depthTextureMode=DepthTextureMode.None;''')
patch('''                // Re-evaluate light direction from the lens origin before the nested URP draw.''','''                RearRange();
                PrimeRear();
                // Re-evaluate light direction from the lens origin before the nested URP draw.''')
patch('''            if(rearCamera)rearCamera.targetTexture=null;''','''            if(rearPrimer)Destroy(rearPrimer);
            if(rearCamera)rearCamera.targetTexture=null;''')
assert s.count('{')==s.count('}')
new=s.replace('\n','\r\n' if b'\r\n' in raw else '\n').encode()
(d/p).parent.mkdir(parents=True,exist_ok=True)
(d/p).write_bytes(new)
info={'file':p.as_posix(),'before':hashlib.sha256(raw).hexdigest(),'after':hashlib.sha256(new).hexdigest()}
(d/'Source'/'InputHashes.json').write_text(json.dumps(info,indent=2)+'\n','utf8')
print(info)
