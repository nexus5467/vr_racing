"""Build the NEW R14.47 actor overlay from original R14.46 text assets."""
from pathlib import Path
import sys
base,dst=map(Path,sys.argv[1:3])
assert base.resolve()!=dst.resolve()
def load(k):
    global key,t
    key='NEW_R10/'+k
    t=(base/key).read_text('utf-8-sig')
def change(a,b):
    global t
    assert t.count(a)==1,a
    t=t.replace(a,b)
def save():
    p=dst/key
    p.parent.mkdir(exist_ok=True,parents=True)
    p.write_bytes(('\n'.join(x.rstrip() for x in t.splitlines()).rstrip()+'\n').encode())
load('Runtime/R145Abyss.cs')
change('public int eyes;', '''public int eyes,heads;
            public float jaw;
            public int JawBones=>hinges[6].bone?1:0;
            public int BodyBones=>(hinges[7].bone?1:0)+(hinges[8].bone?1:0);''')
change('"tail3","tail5"','"tail3","tail5","jaw_top","chest","hips"')
change('                    if(child.childCount==0)continue;\n','')
change('                    // Reconstruct the hinge', '''                    // NEW R14.47. jaw_top is terminal. Use the actor basis
                    // from the original patrol, transformed into each local rest frame.
                    if(index>=6){
                        Vector3 direction=index==6?-owner.right:owner.up;
                        hinges[index]=new Hinge{bone=child,axis=child.InverseTransformDirection(direction).normalized};
                        continue;
                    }
                    if(child.childCount==0)continue;
                    // Reconstruct the hinge''')
change('waved=false;fin=0;', 'waved=false;fin=jaw=0;')
change('                hinges[5].Set(.43f*pull*Mathf.Sin(beat-1.63f));','''                hinges[5].Set(.43f*pull*Mathf.Sin(beat-1.63f));
                // The existing animation owns the broad motion. A smaller
                // phase offset travels through the chest, pelvis and tail.
                float breathe=.5f+.5f*Mathf.Sin(beat*.78f+.35f);
                jaw=hinges[6].bone?pull*(.16f+1.62f*breathe*breathe):0;
                hinges[6].Set(jaw);
                hinges[7].Set(eco?0:.23f*pull*Mathf.Sin(beat+.29f));
                hinges[8].Set(eco?0:.34f*pull*Mathf.Sin(beat-.48f));''')
change('            public int Hinges=>hingeCount;', '''            readonly Dictionary<Material,Material> masks=new Dictionary<Material,Material>();
            public int Hinges=>hingeCount;''')
change('var library=eye?lenses:films;', '''bool head=skin.sharedMesh&&skin.sharedMesh.name.StartsWith("Head_");
                    var library=eye?lenses:head?masks:films;''')
change('film.SetFloat("_Lens186",eye?1f:0f);','''film.SetFloat("_Lens186",eye?1f:0f);
                            film.SetFloat("_Head187",head?1f:0f);''')
change('if(eye)eyes++;','''if(eye)eyes++;
                    if(head)heads++;''')
change('                foreach(var film in lenses.Values){','''                foreach(var film in masks.Values){
                    film.SetVector(Water,water);film.SetVector(Body,body);
                    film.SetVector(Axis,axis);film.SetVector(Fog,fog);
                }
                foreach(var film in lenses.Values){''')
change('lenses.Clear();eyes=hingeCount=0;','''foreach(var film in masks.Values)if(film)Object.Destroy(film);
                masks.Clear();lenses.Clear();heads=eyes=hingeCount=0;''')
change('        public float EscortFinDegrees=>escort.fin;', '''        public float EscortJawDegrees=>escort.jaw;
        public float PrimaryJawDegrees=>hero.jaw;
        public float EscortFinDegrees=>escort.fin;''')
change('            var plume=Resources.Load<Shader>("R145Motes");','''            Debug.Log($"R187 anatomy jaw={escort.JawBones}/{hero.JawBones} body={escort.BodyBones}/{hero.BodyBones} head={escort.heads}/{hero.heads}");
            var plume=Resources.Load<Shader>("R145Motes");''')
save()
load('Runtime/R11Companion.cs')
change('        public float EscortFinDegrees=>abyss.EscortFinDegrees;', '''        public float EscortJawDegrees=>abyss.EscortJawDegrees;
        public float PrimaryJawDegrees=>abyss.PrimaryJawDegrees;
        public float EscortFinDegrees=>abyss.EscortFinDegrees;''')
save()
load('Resources/R145Abyss.shader')
change('  [HideInInspector] _Lens186', '''  [HideInInspector] _Head187("Head and jaw",Float)=0
  [HideInInspector] _Lens186''')
change('_BumpScale,_Smoothness,_Lens186;', '_BumpScale,_Smoothness,_Lens186,_Head187;')
change('     normal=SafeNormalize(lerp(normal,facing185,_Lens186*.82*detail185));','''     // The near field uses the authored pore and ridge directions. Fade
     // the narrow wet lip before a pixel covers multiple atlas ridges.
     float footprint=max(length(ddx(i.uv)),length(ddy(i.uv)));
     float detail187=scute186*(1-smoothstep(.0015,.0075,footprint));
     float overlap=detail187*saturate((-fine.y+.42*fine.x)*2.35);
     float fold=overlap*overlap*(.48+.52*(1-finish.a));
     pigment*=1-fold*float3(.32,.26,.22)*(1+.32*_Head187);
     gloss=saturate(gloss+.17*detail187*lip186*(1-finish.a)-.11*fold);
     normal=SafeNormalize(lerp(normal,facing185,_Lens186*.82*detail185));''')
change('    // NEW R14.46. Only the two authored eye meshes receive a transparent','''    // Keep the mouth interior recessed on downward facing jaw plates.
    // The ventral teeth remain pale in the original atlas.
    float jaw187=_Head187*close*saturate(.48-.69*facing185.y);
    float enamel187=smoothstep(.22,.66,dot(pigment,float3(.21,.68,.11)));
    plate*=1-.24*jaw187*(1-enamel187);
    plate+=float3(.095,.154,.161)*enamel187*jaw187*(.42+reflected);
    // NEW R14.46. Only the two authored eye meshes receive a transparent''')
change('     glow=glow*(1-.19*iris186*eye186)+warm*(.11*iris186*eye186);','''     // Copper iris under a waterline reflected by the rounded cornea.
     // A second highlight is deliberately broad to avoid binocular sparkle.
     float sky187=smoothstep(.15,.83,reflect(-view,facing185).y);
     float limbus187=skinEdge185*skinEdge185;
     float pupil187=saturate(1-iris186*2.8);
     float aperture187=(.125+.035*i.bands.y)*(1-limbus187);
     plate*=1-eye186*(.26*pupil187+.31*limbus187);
     plate+=eye186*(float3(.052,.177,.205)*sky187*(.37+limbus187)+float3(.23,.44,.46)*glint186*glint186);
     glow=glow*(1-.27*iris186*eye186)+warm*(aperture187*iris186*eye186);''')
save()
