"""Build NEW R14.42 surface sources from the unchanged R14.41 Assets tree."""
from pathlib import Path
import sys
base,out=map(Path,sys.argv[1:3])
assert base.resolve()!=out.resolve()
def read(name):
 global data,rel
 rel=Path('NEW_R10/Resources')/name if '/' not in name else Path(name)
 data=(base/rel).read_text(encoding='utf8')
def replace(a,b):
 global data
 assert data.count(a)==1,(rel,a,data.count(a))
 data=data.replace(a,b)
def save():
 path=out/rel
 path.parent.mkdir(exist_ok=True,parents=True)
 path.write_bytes(data.encode())
 print(rel)
read('R156Paint.cginc')
replace('float3 R156Shoulder(float3 spec){','''// NEW R14.42. Short buffing trails in the top film, in closed mesh metres.
// Jitter the centres and vary arc length within each 84 mm patch. The
// filtered second trace and its ends lie inside the cell even at max width.
// The scratch redistributes the specular return only, never the base colour.
float3 R182Polish(float3 spec,float2 uv,float2 dx,float2 dy,float resolve,
                 float3 incident,float facing,float edge,float angularFootprint){
    float pixelSq=max(dot(dx,dx),dot(dy,dy));
    float fade=resolve*(1-smoothstep(.00000025,.00000256,pixelSq))*
                       (1-smoothstep(.00012,.0025,angularFootprint));
    [branch] if(fade>.002){
        float2 tile=uv*(1/.084);
        float2 cell=floor(tile);
        float3 hash=frac(cell.xyx*float3(.1031,.11369,.13787)+float3(.43,.19,.81));
        hash+=dot(hash,hash.yzx+19.19);
        float3 seed=frac((hash.xxy+hash.yzz)*hash.zyx);
        float2 q=(frac(tile)-.5)*.084+(seed.xy-.5)*.017;
        float r=length(q);
        float path=r-(.018+.009*seed.z);
        float2 axis=seed.yz-.5;
        axis*=rsqrt(max(.0001,dot(axis,axis)));
        float taper=smoothstep(.69+.16*seed.x,.986,dot(q,axis)/max(.001,r));
        float width=.00018+.76*sqrt(pixelSq);
        float2 dist=abs(float2(path,path-.00088-.0019*seed.x));
        float2 trail=saturate(1-dist/width)*(.00018/width);
        float amount=(trail.x+.58*seed.y*trail.y)*fade*taper*(1-edge*edge);
        // Reflect broad off-axis light into the polished track. Remove
        // intensity from a narrow specular core instead of drawing white lines.
        float spread=saturate(.16+.84*facing*facing);
        spec+=amount*(min(incident,1.8)*(.087*spread)-spec*.29);
    }
    return spec;
}
float3 R156Shoulder(float3 spec){''')
save()

read('R147Finish.shader')
replace('     lit+=R156Shoulder(spec);','''     // Protect non-painted hardware on the two shared rally atlases.
     float shell182=(_R155Layer>1.5&&_R155Layer<3.5)?step(410.0/2048.0,frac(i.uv.y)):1;
     spec=R182Polish(spec,uv,dx,dy,fine*clear*shell182,
                      irradiance*.62+min(env,2)*.38,facing,edge,footprint);
     lit+=R156Shoulder(spec);''')
replace('      float3 wall=float3(.23,.44,.71)*sky;', '''      float3 wall=float3(.23,.44,.71)*sky;
      // NEW R14.42. The active bay already has a parallax-correct hall
      // capture. Only its nearby windows resolve the reflected vehicles.
      // Leave the fallback analytical wall available on every other stand.
      float grazing182=1-saturate(abs(dot(geometric,view)));
      float window182=R176Weight(bayData.xz)*closeUp*step(.14,_Tint.a);
      float spread182=length(fwidth(ray));
      [branch] if(window182>.001){
       float3 room182=R176Room(i.p,ray,.67+min(2.45,spread182*75));
       float view182=window182*(.54+.37*grazing182);
       wall=lerp(wall,room182*1.13+wall*.26,view182);
      }''')
replace('      float slope=1-saturate(abs(dot(geometric,view)));','      float slope=grazing182;')
save()

read('R10Enamel.shader')
replace('    lit+=wheel?spec/(1+.42*max(spec.x,max(spec.y,spec.z))):R156Shoulder(spec);','''    [branch] if(!wheel&&fine>0&&_R10Capture.w==0){
       float shell182=(_R155Layer>1.5&&_R155Layer<3.5)?step(410.0/2048.0,frac(i.uv.y)):1;
       spec=R182Polish(spec,uv,dx,dy,fine*clear*(1-lip)*shell182,
                       .62*(fill+direct*key)+.38*min(env,2),facing,edge,footprint);
    }
    lit+=wheel?spec/(1+.42*max(spec.x,max(spec.y,spec.z))):R156Shoulder(spec);''')
save()

read('R13Screen.shader')
replace('    float3 reflected=R10Env(ray,(door?1.19:2.36)+spread);','''    // NEW R14.42. The bonded edge resolves a thin, clearer sky return.
    // Fade the band by its true aperture footprint. Reuse the existing route lookup
    // and leave the centre of the windscreen and the economy path unchanged.
    float reveal182=(economy?0:1)*border*(1-seal);
    float3 reflected=R10Env(ray,(door?1.19:2.36)+spread-reveal182*(door?.26:.71));''')
replace('    float tint=(bike?.23:door?.032:.01)*path+.052*top+.039*border;', '''    float edge182=(.024+.073*pair)*reveal182;
    fres+=edge182*(.58+.42*lamina);
    float tint=(bike?.23:door?.032:.01)*path+.052*top+.039*border;''')
replace('    col+=lamina*float3(.021,.078,.072)*(.44+.56*light);','''    col+=lamina*float3(.021,.078,.072)*(.44+.56*light);
    col+=reflected*(reveal182*polish*.19);''')
save()

read('NEW_R08_Race/Materials/R08Windscreen.shader')
replace('     float3 reflected=R10Env(TransformObjectToWorldDir(ray),glossMip+cabinSide*.86);','''     // NEW R14.42. Catch the environment along the exposed laminate
     // behind the black frit using the existing route lookup.
     float polish182=(1-smoothstep(.048,.109,edge))*step(_R10Capture.w,.001);
     float3 reflected=R10Env(TransformObjectToWorldDir(ray),glossMip+cabinSide*.86-.43*polish182);''')
replace('     float amount=lerp(outer,inner,cabinSide)*saturate(1-seal);','''     float light182=(.021+.074*fres+.041*reveal)*polish182;
     float amount=(lerp(outer,inner,cabinSide)+light182)*saturate(1-seal);''')
save()

read('R175Crystal.shader')
replace('    float band=screen*(1-smoothstep(.007,.031+max(.0006,fwidth(margin)),margin));','''    float edgePixel182=max(.0006,fwidth(margin));
    float band=screen*(1-smoothstep(.007,.031+edgePixel182,margin));
    // NEW R14.42. Thin bevel at the frit edge. Reflected brightness
    // follows the existing bay capture rather than a painted border.
    float width182=.0016+.68*edgePixel182;
    float bevel182=screen*saturate(1-abs(margin-.028)/width182)*(.0016/width182);
    float glint182=(.045+.11*fresnel)*(bevel182+.64*rim*screen)*(1-.71*inside);''')
replace('    // Trace a ray through the finite slab. Project its lateral','''    c+=env*float3(.81,.972,1)*glint182;
    alpha+=glint182*(1-alpha);
    // Trace a ray through the finite slab. Project its lateral''')
save()

read('R156Glass.shader')
replace('    float3 site=R10Env(r,1.04+min(2.07,spread*17));','''    // NEW R14.42. The outside glass uses the angular silhouette because
    // donor UV atlases do not contain the measured R13 aperture distances.
    float bevel182=smoothstep(.42,.86,1-nv)*(1-smoothstep(.026,.125,spread));
    float3 site=R10Env(r,1.04+min(2.07,spread*17)-.29*bevel182);''')
replace('    float ratio=min(.78,pair);','''    float ratio=min(.78,pair+.056*bevel182*(1-pair));''')
save()

read('R155Rim.shader')
replace('      float2 uv=float2(angle*11,(radius+.22*width)*3.8);','''      // NEW R14.42. The tread crosses the crown, so radial projection
      // would stretch one grain row over the full width of a flat block.
      float mould182=type<3.5?(radius+.22*width):i.local.x*.86+radius*.14;
      float2 uv=float2(angle*11,mould182*3.8);''')
replace('      pigment*=1+fineWeight*(.48*grit+.31*nib);','''      float pore182=smoothstep(.12,.34,-grit-.53*nib);
      pigment*=1+fineWeight*(.55*grit+.36*nib-.18*pore182);
      gloss-=.049*pore182*fineWeight;''')
replace('     float3 radialWS=TransformObjectToWorldDir(float3(0,radial));', '''     // Radial relief lies in the sidewall plane. Across the crown use
     // the axle instead, since its radial direction is already the normal.
     float3 radialWS=TransformObjectToWorldDir(type<3.5?float3(0,radial):float3(1,0,0));''')
replace('      pigment*=1+nearby*(.23*bead+.45*marker)-fine*.13*rib;', '''      // A bead tucked below the flange, a low satin shoulder, and
      // 72 small vent witnesses around the mould. Pitch closes at +/- pi.
      float clamped182=1-smoothstep(.001,.008,radius-_R156Rotor.z);
      float satin182=smoothstep(.67,.84,wall)*(1-smoothstep(.91,1.08,wall));
      pigment*=1+nearby*(.23*bead+.45*marker-.39*clamped182+.075*satin182)-fine*.13*rib;
      gloss+=nearby*(.032*satin182-.04*clamped182);
      [branch] if(fineWeight182>.002){
       float2 dot182=float2((frac(phase*72+.5)-.5)*radius*.08726646,radius-.300);
       float vent182=1-smoothstep(.00038,.00097+pixel*.51,length(dot182));
       float pit182=vent182*fineWeight182*(.001/(.001+pixel*.51));
       pigment*=1-.41*pit182;
       distortion+=dot182*(pit182*129);
      }'''.replace('      [branch] if(fineWeight182','      float fineWeight182=fine*detailed*motion;\n      [branch] if(fineWeight182'))
replace('      pigment*=1+nearby*lerp(-.032,.06-.65*cut,motion)-motion*fine*sipe*.28;','''      // Rubber burnishes on the high lands and stays matte down in the
      // three recessed drains. Preserve that separation at high RPM.
      float land182=smoothstep(.320,.3248,radius)*(1-shoulder);
      float scrub182=land182*saturate(.40+.36*_R175Use.y);
      pigment*=1+nearby*lerp(-.032,.06-.65*cut,motion)-motion*fine*sipe*.28
                +detailed*(.13*scrub182-.09*(1-land182));
      gloss+=detailed*.064*scrub182;''')
replace('     float track=saturate((radius/outer-.59)/.395);','''     // R155RimData and both R174Rims LODs all stop 3 mm inside the
     // nominal disc radius. Fit both limits of the actual annular face.
     float sweep182=outer*.41-.003;
     float track=saturate((radius-outer*.59)/sweep182);''')
replace('      float scoring=sin(radius*2698+sin(radius*423)*1.8)*(1-smoothstep(.00046,.00135,pixel));','''      // NEW R14.42. Two grooves on the swept face, each referenced to
      // the actual pad width. Fade before they pass the spatial Nyquist
      // limit. These are rings and stay put even as the drilled holes spin.
      float band182=min(abs(track-.367),abs(track-.752))*sweep182;
      float width182=.00057+pixel*.58;
      float groove182=saturate(1-band182/width182)*(.00057/width182)*fine*(.53+.47*use);
      float scoring=sin(radius*2698+sin(radius*423)*1.8)*(1-smoothstep(.00041,.00113,pixel));''')
replace('      float finePass=sin(radius*5960+scoring*.34)*(1-smoothstep(.00018,.00068,pixel));','      float finePass=sin(radius*5960+scoring*.34)*(1-smoothstep(.00017,.00052,pixel));')
replace('      float trackWear=sin(radius*735+sin(radius*73));','''      float trackWear=sin(radius*735+sin(radius*73))*(1-smoothstep(.0016,.00385,pixel));''')
replace('      satin=pad*specMask*nearby;', '''      // Dark transfer film accumulates unevenly inside the swept track.
      // The two corroded lips meet the brighter metal along a fine ridge.
      float lip182=min(abs(track-.075),abs(track-.942))*sweep182;
      float rim182=saturate(1-lip182/(.0013+pixel*.48))*fine;
      float deposit182=saturate(.46-.48*trackWear+.18*runout)*wear;
      pigment*=1+detailed*(.19*rim182-.30*groove182-.17*deposit182);
      gloss+=detailed*(.057*rim182-.141*groove182-.082*deposit182);
      satin=pad*specMask*nearby*(1-.49*groove182);''')
save()
