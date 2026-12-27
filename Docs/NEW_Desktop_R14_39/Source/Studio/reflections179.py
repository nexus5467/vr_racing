from pathlib import Path
import sys
base=Path(__file__).resolve().parents[1]
pr=Path(sys.argv[1])/'Assets/NEW_R10'
def edit(name,*pairs):
 src=pr/name
 original=base/'Backup/Assets/NEW_R10'/name
 v=(original if original.is_file() else src).read_text('utf-8-sig')
 for a,b in pairs:
  assert v.count(a)==1,(name,a,v.count(a))
  v=v.replace(a,b)
 assert v.count('{')==v.count('}'),name
 dst=base/'Stage/Assets/NEW_R10'/name
 dst.parent.mkdir(exist_ok=True,parents=True)
 dst.write_bytes(v.encode())
 print(name)
edit('Runtime/R172Optics.cs',
('RenderTexture local;', '''// NEW R14.39. Reproject the last complete paint survey for the first
        // few milliseconds after a refresh. Never feed a blended result back.
        static readonly int OldAtlas=Shader.PropertyToID("_R179LastMap");
        static readonly int OldR=Shader.PropertyToID("_R179LastR");
        static readonly int OldU=Shader.PropertyToID("_R179LastU");
        static readonly int OldD=Shader.PropertyToID("_R179LastD");
        static readonly int OldEye=Shader.PropertyToID("_R179LastEye");
        RenderTexture local,history;
        Vector3 basisR,basisU,historyEye;
        bool reuse;
        public int Reprojections{get;private set;}
        public int Cuts{get;private set;}'''),
('if(survey)survey.targetTexture=null;', '''reuse=false;
            Shader.SetGlobalTexture(OldAtlas,null);
            Shader.SetGlobalVector(OldEye,Vector4.zero);
            if(history){history.Release();Destroy(history);history=null;}
            if(survey)survey.targetTexture=null;'''),
('if((transform.position-last).sqrMagnitude>196)valid=false;', '''if((transform.position-last).sqrMagnitude>196)valid=false;
            if(reuse){
                float confidence=Mathf.Clamp01(1f-(Time.unscaledTime-clock)*23f);
                if(!valid || !history || !history.IsCreated())confidence=0;
                Shader.SetGlobalVector(OldEye,new Vector4(historyEye.x,historyEye.y,historyEye.z,.58f*confidence));
                if(confidence<=0)reuse=false;
            }'''),
('if(!local.IsCreated())local.Create();','''if(!local.IsCreated()&&!local.Create())throw new System.InvalidOperationException("paint target unavailable");
            survey.targetTexture=local;'''),
('bool jump=!valid||','bool jump=!LocalReady||'),
('frame=Time.frameCount;clock=Time.unscaledTime;', '''reuse=!jump&&Vector3.Dot(dir,axis)>.978f&&(pos-last).sqrMagnitude<9f&&Time.unscaledTime-clock<.18f;
            frame=Time.frameCount;clock=Time.unscaledTime;'''),
('                Prepare(src);','''                Shader.SetGlobalTexture(OldAtlas,null);
                Shader.SetGlobalVector(OldEye,Vector4.zero);
                if(reuse){
                    historyEye=last;
                    Shader.SetGlobalVector(OldR,basisR);
                    Shader.SetGlobalVector(OldU,basisU);
                    Shader.SetGlobalVector(OldD,axis);
                    var previous=local;local=history;history=previous;
                }else Cuts++;
                Prepare(src);'''),
('Shader.SetGlobalVector(Right,tr.right*(span/survey.aspect));','''basisR=tr.right*(span/survey.aspect);basisU=tr.up*span;
                Shader.SetGlobalVector(Right,basisR);'''),
('Shader.SetGlobalVector(Up,tr.up*span);','Shader.SetGlobalVector(Up,basisU);'),
('last=pos;axis=dir;Captures++;valid=true;', '''if(reuse){
                    Shader.SetGlobalTexture(OldAtlas,history);
                    Shader.SetGlobalVector(OldEye,new Vector4(historyEye.x,historyEye.y,historyEye.z,.58f));
                    Reprojections++;
                }
                last=pos;axis=dir;Captures++;valid=true;'''))
edit('Shaders/R172Coat.hlsl',
('SAMPLER(sampler_R172LocalMap);','''SAMPLER(sampler_R172LocalMap);
TEXTURE2D(_R179LastMap);
float4 _R179LastEye;
float3 _R179LastR,_R179LastU,_R179LastD;'''),
('// Keep the high range of the route map under local LDR details.', '''// Reflect a common finite world point into the previous survey.
            // Reject out-of-frame texels and highlights from moving traffic.
            [branch] if(_R179LastEye.w>0){
                float3 oldRay=ray*17+p-_R179LastEye.xyz;
                float forward=dot(oldRay,_R179LastD);
                float2 oldUV=.5+float2(dot(oldRay,_R179LastR),dot(oldRay,_R179LastU))/max(.2,forward);
                float2 edge=abs(oldUV-.5);
                float gate=smoothstep(1,4,forward)*(1-smoothstep(.39,.485,max(edge.x,edge.y)));
                float3 previousFrame=SAMPLE_TEXTURE2D_LOD(_R179LastMap,sampler_R172LocalMap,
                    saturate(oldUV),clamp(mip+.19,.69,4.75)).rgb;
                float3 diff=abs(previousFrame-scene);
                float residual=max(diff.x,max(diff.y,diff.z));
                float stable=1-smoothstep(.067,.31,residual);
                scene=lerp(scene,previousFrame,gate*stable*_R179LastEye.w);
            }
            // Keep the high range of the route map under local LDR details.'''),
('float k=light.w*saturate(along)*scale/radius;', '''// A point lamp should not switch on at full intensity as its
    // reflected direction crosses the plane of a curved panel.
    float k=light.w*smoothstep(0,1.16,along)*scale/radius;'''))
edit('Runtime/R144CabinLight.cs',
('if(!jump && source.w<dark)blend=1-Mathf.Exp(-Mathf.Min(.1f,Time.unscaledDeltaTime)*6.8f);','''// Adapt gradually across daylight, tunnel shade, the water and the
            // lunar harbour. Preserve abrupt spatial resets at actual portals.
            if(!jump){
                float approach=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.12f,.12f,dark-source.w));
                float rate=Mathf.Lerp(7.9f,5.9f,approach);
                blend=1-Mathf.Exp(-Mathf.Min(.1f,Time.unscaledDeltaTime)*rate);
            }
            if(finale){
                float silver=1f-Mathf.Clamp01(quayBlend);
                fill+=new Vector3(.018f,.012f,.006f)*silver;
                local+=new Vector3(.038f,.019f,.007f)*quayBlend;
            }'''))
edit('Resources/R176Room.cginc',
('texel.rgb=lerp(texel.rgb,tap.rgb,confidence*.86);','''float blurFade=1-smoothstep(2.22,2.74,blur);
        texel.rgb=lerp(texel.rgb,tap.rgb,confidence*.86*blurFade);'''))
