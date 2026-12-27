from pathlib import Path
import sys
base=Path(__file__).resolve().parents[1]
pr=Path(sys.argv[1])/'Assets/NEW_R10'
def change(folder,name,edits):
 dst=base/folder/'Assets/NEW_R10'/name
 src=base/'Lab'/('A_'+Path(name).name+'.txt')
 if not src.exists():src.write_bytes((dst if dst.exists() else pr/name).read_bytes())
 v=src.read_text('utf-8-sig')
 for a,b in edits:
  assert v.count(a)==1,(name,a,v.count(a))
  v=v.replace(a,b)
 assert v.count('{')==v.count('}'),name
 dst.write_bytes(v.encode())
 print(name)
# Opaque depth before the long road, windows, opposing paint and sky.
# No new prepass, no change to alpha sorting or projection.
change("Cabin","Resources/R12Finish.shader",[('"Queue"="Geometry"','"Queue"="Geometry-20"')])
change("Stage","Resources/R10Enamel.shader",[('"Queue"="Geometry"','"Queue"="Geometry-10"')])
change("Stage","Resources/R162Rival.shader",[('"Queue"="Geometry"','"Queue"="Geometry-5"')])
change('Stage','Shaders/R170Glass.hlsl',[
('float rest,float gauge,','float rest,float gauge,float2 dir,'),
('''float swing=1-abs(phase*2-1);
    float slow=min(swing,1-swing);
    float a=rest+span*(swing<.5?2*slow*slow:1-2*slow*slow);
    float2 dir=float2(-cos(a),sin(a));''','''// R178. Uniform blade directions arrive from the pane vertices.'''),
('float trace=saturate(.28*residue);','''// All coverage below is alpha composite. Skip the no-op divisions in
    // a completely dry part of a sweep, after the derivative instructions.
    [branch] if(residue==0 && opacity==0 && blade==0)return;
    float trace=saturate(.28*residue);''')])
change('Stage','Resources/R13Screen.shader',[
('float3 body:TEXCOORD3;','float3 body:TEXCOORD3; nointerpolation float4 blades:TEXCOORD4;'),
('o.body=v.p.xyz;','''o.body=v.p.xyz;
    // Motor position is shared by the whole pane. Only the optical
    // refraction and blade coverage vary per fragment or eye.
    float swing=1-abs(_R170Wipe.x*2-1);
    float slow=min(swing,1-swing);
    float rotation=swing<.5?2*slow*slow:1-2*slow*slow;
    float rise=.08+.05*step(1.04,_Layout.y);
    float2 angle=_Layout.z==19?float2(.118,.118)+1.20*rotation:
      float2(.086,.096)+(float2(1.49,1.27)+rise)*rotation;
    float2 sn,cs;sincos(angle,sn,cs);
    o.blades=float4(-cs.x,sn.x,-cs.y,sn.y);'''),
('.118,1,water,blade','.118,1,i.blades.xy,water,blade'),
('.086,heavy,water,blade','.086,heavy,i.blades.xy,water,blade'),
('.096,heavy,water,blade','.096,heavy,i.blades.zw,water,blade')])
change('Stage','Resources/R10Street.shader',[
('if(k==26){','[branch] if(k==26){'),
('if(p.x>1100 && d<128 && abs(n.y)<.25){','''// At night R172Room supplies the furnishings in the front
     // glazing. Fade out its daylight duplicate as the shop lights rise.
     bool furnished=i.uv.y>.5 && _R171Night.x>.998 && abs(n.y)<.24;
     [branch] if(p.x>1100 && d<128 && abs(n.y)<.25 && !furnished){'''),
('c0=R160Pane(sky,n,v,q,eye,tone,1-high,d,c0);','''float3 dayPane=R160Pane(sky,n,v,q,eye,tone,1-high,d,c0);
      float daylight=(i.uv.y>.5&&abs(n.y)<.24)?1-smoothstep(.68,.998,_R171Night.x):1;
      c0=lerp(c0,dayPane,daylight);'''),
('focus*reveal*cut*(.56-.22*edge)','daylight*focus*reveal*cut*(.56-.22*edge)'),
('c0*=1-.43*focus','c0*=1-.43*daylight*focus')])
