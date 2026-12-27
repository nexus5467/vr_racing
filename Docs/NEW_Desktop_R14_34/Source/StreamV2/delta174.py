from pathlib import Path
import hashlib,json
d=Path(__file__).resolve().parents[1]
f=Path('Assets/_Game/Environment/OceanTunnel/Scripts/OceanTunnelStreamer.cs')
base=(d.parent/'Stream'/f).read_bytes()
assert hashlib.sha256(base).hexdigest()=='7d7a403b02bf62a85fc56ef180169ffad44f22f5aa0ecee68202deba2dd65f5b'
source=base.decode().replace('\r\n','\n')
def edit(x,y):
    global source
    assert source.count(x)==1,x
    source=source.replace(x,y)
edit('''            int step=0,n=0;''','''            int step=0,n=0,rearSubmitted=0;
            Camera mirror=null;
            var fleet=VRRacing.Desktop.R10Fleet.Instance;''')
edit('''                            ++n;
                            yield return null;''','''                            // The existing desktop mirror uses a different
                            // shadow path. Cover that pass on the grid only.
                            // Never create, schedule or force an extra camera.
                            if(!view.XrActive && fleet && view.DesktopCockpit){
                                if(!mirror){
                                    var anchor=fleet.transform.Find("R10 rear camera");
                                    if(anchor)mirror=anchor.GetComponent<Camera>();
                                }
                                if(mirror && mirror.targetTexture){
                                    var rear=mirror.transform;
                                    Graphics.DrawMesh(mesh,Matrix4x4.TRS(rear.position+rear.forward*2,rear.rotation,Vector3.one),m,0,mirror,0,null,
                                        UnityEngine.Rendering.ShadowCastingMode.Off,true,null,UnityEngine.Rendering.LightProbeUsage.Off);
                                    ++rearSubmitted;
                                }
                            }
                            ++n;
                            yield return null;''')
edit('''                VRRacing.Desktop.R161Trace.End("ocean.primed",VRRacing.Desktop.R161Trace.Now,n);''','''                VRRacing.Desktop.R161Trace.End("ocean.primed",VRRacing.Desktop.R161Trace.Now,n);
                VRRacing.Desktop.R161Trace.End("ocean.rearSubmitted",VRRacing.Desktop.R161Trace.Now,rearSubmitted);''')
edit('''            int at=0,frames=0;
            double rootPeak=0;''','''            int at=0,frames=0,early=0;
            double rootPeak=0;''')
i=source.index('                // R14.34. Spread the first rocks')
j=source.index('                rootPeak=System.Math.Max',i)
source=source[:i]+'''                // A sleeping front entry can belong to the last (living)
                // root. Look only among the first 48 entries of the static
                // groups. Do not advance the original cursor or anybody's
                // normal activation deadline. Cleared slots cost no extra work.
                if(i>0 && i<4){
                    int limit=Mathf.Min(48,_pending.Count),taken=0;
                    var parent=root.transform;
                    for(int k=0;k<limit && taken<3;k++){
                        if(System.Diagnostics.Stopwatch.GetTimestamp()-begin>=System.Diagnostics.Stopwatch.Frequency/4000)break;
                        var g=_pending[k].go;
                        if(!g || g.transform.parent!=parent || !parent.gameObject.activeInHierarchy)continue;
                        _pending[k]=default;
                        g.SetActive(true);taken++;early++;
                    }
                }
'''+source[j:]
edit('''            int early=at;
''','')
assert source.count('{')==source.count('}')
out=d/f;out.parent.mkdir(parents=True,exist_ok=True)
payload=source.replace('\n','\r\n' if b'\r\n' in base else '\n').encode()
out.write_bytes(payload)
print(out,hashlib.sha256(payload).hexdigest())
