#ifndef VRR_R156_PAINT
#define VRR_R156_PAINT
// The red and alpha channels of the existing linear 512² grain are nearly
// isotropic. Keep the brushed and wood channels out of the clear layer.
// Fade as the surface footprint approaches 4 mm. No camera-space dithering.
float3 R156Peel(float2 grain,float2 dx,float2 dy){
    float footprint=max(dot(dx,dx),dot(dy,dy));
    float amount=1-smoothstep(.000001,.000016,footprint);
    float2 slope=grain*float2(.015,.012)*amount;
    return float3(slope,.72*slope.x-.81*slope.y);
}
// Undercoat receives less sky near the sill. On pearl and silver most of
// the facing reflection is still the environment, not a white additive rim.
float3 R156Base(float3 dye,float3 light,float3 beam,float3 ambient,
                float metal,float clear,float edge,float key,float scatter,
                float flake,float height,float ny){
    float pearl=smoothstep(.25,.67,min(dye.r,min(dye.g,dye.b)));
    float grazing=edge*edge*edge*edge*edge;
    float exposure=smoothstep(.18,.94,height+.22*ny);
    float shelter=lerp(.70,1.025,exposure);
    float transmission=1-clear*(.081+.178*pearl+(.71-.095*pearl)*grazing);
    float3 layer=dye*light*(1-.34*metal)*transmission;
    layer*=lerp(1,.75+.25*key*key,clear*(1-.76*pearl));
    float3 broad=beam*scatter;
    float3 mica=ambient*(.047+.063*metal)+broad*(.13+.22*metal);
    layer+=clear*dye*((.15+.33*metal)*broad+.017*(1-pearl)*(1-key)*ambient+flake*mica);
    return max(0,layer)*shelter;
}
float3 R156Reflection(float3 env,float3 dye,float metal,float coat,float clear,float edge){
    float e2=edge*edge;
    float f=.041+.914*e2*e2*edge;
    // Slightly broader coloured return beneath a neutral dielectric film.
    // R14.28. Tinted particles sit below a neutral varnish. Reduce the
    // second return as the top interface becomes reflective.
    float travel=1-f;
    float3 tinted=(.021+.118*metal)*dye*travel*travel;
    return env*(.26*coat+.85*clear)*(f+tinted);
}
// NEW R14.32. Two interfaces, a clean 1.51 IOR dielectric on top
// of the pigment. Both traversals of the lacquer attenuate the lower layer.
float3 R172Clear(float3 env,float3 dye,float metal,float clear,float edge,float footprint){
    // NEW R14.40. Unpolarised specular power at the air/varnish
    // interface (IOR 1.51). Preserve a neutral shoulder as the view
    // crosses a compound curve. Only the buried reflector takes dye.
    float cosine=saturate(1-edge);
    float g=sqrt(1.2801+cosine*cosine);
    float2 incident=cosine*float2(1,2.2801);
    float2 r=(incident-g)/(incident+g);
    float F=.5*dot(r,r);
    float transmission=1-F;
    // Two transits through the film, with a longer coloured path on
    // the shoulders. No additional probe tap on either camera path.
    // NEW R14.51. A resolved red or blue base can tint the buried flake
    // response. Keep the air interface neutral, including grazing ribbons.
    float3 pigment=saturate(dye);
    float saturation=max(pigment.r,max(pigment.g,pigment.b))-min(pigment.r,min(pigment.g,pigment.b));
    float3 under=(.016+.126*metal)*pigment*transmission*transmission;
    under*=1-(1-cosine*cosine)*(.17+.15*saturation)*(1-pigment);
    float aa=rsqrt(1+min(5.6,268*footprint));
    float3 varnish=env*(F*(.37+.63*aa)+under*(.92+.08*aa));
    return lerp(env*.026,varnish,clear);
}
// Colourless top film and a sparse pigment layer. Reuse the filtered,
 // body-locked grain, with no screen-space jitter or extra texture read.
float3 R174Coat(float3 reflection,float3 paint,float grain,float grazing,float nearWeight,float footprint){
    float weight=nearWeight*(1-smoothstep(.00009,.005,footprint));
    float mica=max(0,grain-.035);
    float sparkle=saturate(mica*7.5)*weight;
    float3 substrate=lerp(paint,float3(.88,.86,.79),.31);
    float edge2=grazing*grazing;
    // Dielectric interface. The buried mica crosses the tinted film
    // twice. The broad substrate lobe fades before the clear reflection.
    float f=.0413+.9587*edge2*edge2*grazing;
    float pass2=(1-f)*(1-f);
    // Compress only the peaks of reflected emitters. Hue is preserved,
    // and a pixel-wide glint on a crown receives a wider shoulder in VR.
    float microRough=weight*abs(grain);
    float peak=max(reflection.r,max(reflection.g,reflection.b));
    float shoulder=max(0,peak-.39)*(.096+.13*saturate(footprint*620));
    float gain=(1-.052*microRough)/(1+shoulder);
    float strength=saturate(dot(reflection,float3(.20,.65,.15))*3.0);
    float flakes=sparkle*mica*(.034+.223*strength)*pass2;
    return reflection*gain+substrate*flakes;
}
// NEW R14.38. Resolved aluminium chips in the tinted basecoat. A broad
// response survives minification, individual flashes disappear when the
// 512 texel grain no longer resolves. No random time or eye-dependent seed.
float3 R178Mica(float3 pigment,float2 flakes,float resolve,float alignment,
                 float edge,float metal,float3 radiance){
 float g=flakes.x+.53*flakes.y;
 float face=saturate(1-edge);
 float film=face*(2-face);
 float angular=saturate(.47+alignment*.53+flakes.y*1.27);
 float small=resolve*smoothstep(.027,.154,g);
 float colour=saturate(.22+.72*metal);
 float3 tint=lerp(sqrt(saturate(pigment)),float3(1,.953,.893),colour);
 return radiance*tint*(film*film)*(.0037*colour+.146*small*angular*angular);
}
// NEW R14.42. Short buffing trails in the top film, in closed mesh metres.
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
float3 R156Shoulder(float3 spec){
    // NEW R14.46. Shared race/gallery highlight response. Retain colour
    // below the knee, compress the core by the same factor on all channels.
    float hot=max(0,max(spec.x,max(spec.y,spec.z)));
    return spec/(1+.315*hot+.282*max(0,hot-.44));
}
// A finite light source lobe. Roughness changes width continuously,
// and subpixel normal variation broadens the lobe without adding energy.
float3 R168Varnish(float3 light,float3 dye,float facing,float key,float coat,
                   float metal,float clear,float variance,float coach){
    float off=max(0,1-facing);
    float blur=1-coat;
    float alpha2=.0051+.0024*(1-coach)+blur*blur*.085+min(.135,variance);
    float q=alpha2+2*off;
    float gloss=.0118*alpha2/(q*q);
    float broad=.075/(.075+2*off);
    // Keep a single continuous highlight over adjoining panels. A broad
    // base and a narrower film share the energy of the original lobe.
    if(coach>.5){
        float a2=.00436+blur*blur*.080+min(.11,variance);
        float q2=a2+2*off;
        float body=.038+min(.12,variance);
        float w=body+2*off;
        gloss=.00630*a2/(q2*q2)+.00550*body/(w*w);
    }
    float3 flake=lerp(float3(.084,.084,.084),dye*.38,saturate(metal));
    return light*(clear*key)*(gloss+(.085+flake)*broad*broad);
}
// The underside of the 812 side outlet sees the lower door and the
// wheel shroud. Its open-road probe cannot see these local occluders.
float R168Return(float3 q,float ny){
    float z=smoothstep(.27,.36,q.z)*(1-smoothstep(.75,.91,q.z));
    float y=smoothstep(.31,.42,q.y)*(1-smoothstep(.65,.731,q.y));
    // Six rays through the outlet lip on the 41 degree arch camera
    // hit adjacent return faces with Y normals from -0.425 to -0.488.
    // NEW R14.29. The rocker curls back over a dark, projecting blade.
    // Its downward-facing lip cannot see the road-centre stripe sampled
    // by the panorama. Reuse the outlet response to broaden only the
    // return, avoiding an extra probe fetch or a camera-specific mask.
    float wing=z*y*smoothstep(.835,.922,abs(q.x))*smoothstep(.173,.458,-ny);
    float zone=min((1.105-abs(q.z)) * 6.25,(.393-q.y)*13.9);
    zone=min(zone,(abs(q.x)-.805)*13.34);
    float rocker=smoothstep(0,1,zone)*smoothstep(.104,.37,-ny);
    return max(wing,.925*rocker);
}
#endif
