from pathlib import Path
import sys
p=Path(sys.argv[1])
s=p.read_text(encoding='utf-8-sig')
def patch(a,b):
 global s
 assert s.count(a)==1
 s=s.replace(a,b)
patch('#pragma vertex R13Vert','#pragma vertex R159Vert')
patch('   half4 frag(R10Data i):SV_Target{','''   #include "R159Stitch.cginc"
   R10Data R159Vert(R10Vertex v,uint vertexID:SV_VertexID){
    int model=(int)round(_R13Selector.x);
    int channel=(int)floor(v.uv.y);
    float3 rest=v.p.xyz;
    // CAB3 vertices 288..549 are the fixed cowl slab, rim, return and
    // accent line on both short-paddle cars. R12Coach keeps source order.
    // Recess only the driver's end. Neither blade nor its axle is offset.
    if((model==10 || model==4) && channel==0 && v.uv.x<32 &&
       vertexID>=288u && vertexID<550u){
     float slope=model==10?.068:.031;
     v.p.z+=((model==10?.560:.502)-rest.x)*slope;
     v.normal.x+=slope*v.normal.z;
    }
    // The 93 and 134 mm shafts are long unsegmented cylinders. Both
    // end rings must follow one rigid transform around their actual pin.
    if(channel==3 && (model==6 || model==7 || model==12)){
     float3 pivot=_R13Pivots[3].xyz;
     float3 q=rest-pivot;
     float2 travel=_R13Motion.xy*_R13Selector.yz;
     float r2=dot(travel,travel);
     float invLen=rsqrt(max(1.e-12,r2));
     float3 axis=float3(travel.y,0,-travel.x)*invLen;
     float angle=r2*invLen*(model==6?8.45:5.64);
     // Only the bellows and their two piped seams flex. The upper
     // socket and cuff seat on the shaft, the bottom bead stays fixed.
     bool flexible=v.uv.x==13 || v.uv.x==25;
     float weight=flexible?smoothstep(.0062,.0496,q.y):1;
     v.p.xyz=pivot+lerp(q,R13Rotate(q,axis,angle),weight);
     v.normal=lerp(v.normal,R13Rotate(v.normal,axis,angle),weight);
     R10Data hinged=R10Vert(v);
     hinged.local=rest;
     return hinged;
    }
    R10Data o=R13Vert(v);
    o.local=rest;
    return o;
   }
   half4 frag(R10Data i):SV_Target{''')
patch('    float ao=frac(i.uv.y);','''    // CAB3 20..26 are reserved for moving contacts. Use the same filtered
    // maps as the rest of the cabin. Thread is physical twisted geometry.
    if(k>=20){
     if(k==20){
      base=lerp(_Accent.rgb,.54.xxx,.19)*(.68+.24*micro.a);
      rough=.66;
     }
     if(k==21||k==24){
      metal=1;
      base=(k==21?float3(.54,.59,.64):float3(.119,.139,.159))*(1+.21*micro.g);
      rough=(k==21?.292:.39)+.08*micro.g;
     }
     if(k==22){base=float3(.014,.016,.019)*(1+.46*micro.r);rough=.76;}
     if(k==23){
      float2 grid=uv*246;
      float spread=min(.55,length(fwidth(grid))*.37);
      grid.x+=.5*step(.5,frac(grid.y*.5));
      float pit=1-smoothstep(.09-spread,.19+spread,length(frac(grid)-.5));
      pit=lerp(.068,pit,1-smoothstep(.106,.48,spread));
      base=lerp(_Trim.rgb,float3(.03,.029,.032),.42)*(.90+.36*micro.r)*(1-.49*pit);
      rough=.54+.11*micro.r+.11*pit;
     }
     if(k==25){base=float3(.011,.012,.015)*(1+.22*micro.r);rough=.58;}
     if(k==26){base=float3(.78,.81,.84);rough=.38;}
    }
    float ao=frac(i.uv.y);''')
patch('    bool leather=k==0 || k==1 || k==6 || k==15;','    bool leather=k==0 || k==1 || k==6 || k==15 || k==23;')
patch('    bool rubber=k==5 || k==13;','    bool rubber=k==5 || k==13 || k==22;')
patch('      float2 pattern=(p+float2(.26,-.21)*i.local.z)*194;', '''      // Use depth to wrap the grain around the visible inner shoulders.
      float2 pattern=(p+float2(.52,-.31)*i.local.z)*207;''')
patch('      base*=1+(sport?.06:.13)*pore-(sport?.18:.72)*holes;', '''      base*=1+(sport?.12:.19)*pore-(sport?.43:.69)*holes;
      // Conditioned palm contact and a satin shoulder, no painted light bands.
      base*=1+.105*thumb+.17*pore;''')
patch('      rough=(sport?.793:.61)-.072*thumb+.14*fleck;', '      rough=(sport?.706:.593)-.087*thumb+.13*fleck+.1*holes;')
patch('      nap=sport?.024:.009;', '      nap=sport?.018:.007;')
patch('    color*=R13Cabin(i.ws,n,view,ao);','''    if(!wheel && response==0 && k<20)
     color=R159Trim(color,i.local,k,n,view,(int)round(_R13Selector.x));
    color*=R13Cabin(i.ws,n,view,ao);''')
patch('    if(response==4)active=_R13Inputs.z;', '''    // The wrapped grip and steel shaft do not emit light.
    // Preserve an amber acknowledgement on the existing accent insert.
    if(response==4 && k==2)active=.42*_R13Inputs.z;''')
Path(sys.argv[2]).write_bytes(s.encode())
