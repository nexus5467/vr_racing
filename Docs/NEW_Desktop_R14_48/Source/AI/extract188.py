"""Extract the runtime methods without invoking Unity or writing to its project."""
from pathlib import Path
import sys
r=Path(sys.argv[2])/"Runtime"
source=Path(__file__).parent
def get(file):
 return (r/(file+".cs")).read_text(encoding="utf-8-sig")
def part(txt,start,end):
 i=txt.index(start)
 return txt[i:txt.index(end,i+len(start))]
def grab(file,start,end):
 return part(get(file),start,end)
convoy=Path(sys.argv[1]).read_text(encoding="utf-8-sig")
if len(sys.argv)>3 and sys.argv[3]=='early':
    # Recreate just the superseded method file in memory for comparison.
    import re,hashlib
    lines=convoy.splitlines(keepends=True)
    patch=(source/"Changes188.txt").read_text(encoding="utf8").splitlines(keepends=True)
    groups=[]
    for line in patch[2:]:
        if line.startswith("@@"):
            pos=int(re.search(r'\+(\d+)',line).group(1))-1
            groups.append((pos,[],[]))
        else:
            if line[0] in ' -':groups[-1][1].append(line[1:])
            if line[0] in ' +':groups[-1][2].append(line[1:])
    for pos,old,new in reversed(groups):
        assert lines[pos:pos+len(new)]==new,"Use the reviewed alternative as the comparison file"
        lines[pos:pos+len(new)]=old
    convoy=''.join(lines)
    assert hashlib.sha256(convoy.replace('\n','\r\n').encode('utf8')).hexdigest()=='b2d38817715585d9962e951f1d3a42c8386730650e4e49fa76c4619e9c197453'
fixture=(source/"Offline188.cs.txt").read_text(encoding="utf8").split("// METHODS")
print(fixture[0])
print(grab("R164Navigator","const int N=","static Vector3 last;"))
print(grab("R164Navigator","public static float Start(","internal static void Clear()"))
print('static public void Load(string path){ using(var b=new BinaryReader(File.OpenRead(path))){ b.ReadInt32();')
print(grab("R164Navigator","points=new Vector3[N];","Ready=true;"))
print('}} static class R146Motor {')
print(grab("R146Motor","static float Tube(","void LateUpdate("))
print('} static class R170Weather { public static int AiChecks,AiYields; public static float film;')
print(grab("R170Weather","static float Ramp(","static void Publish("))
print(grab("R170Weather","static float Pool(","public static float WaterAt("))
print(grab("R170Weather","internal static bool HasFilm","    }\n}"))
print('} public sealed class R162Rivals {')
print(grab("R162Rivals","sealed class Pace {","Mesh shadow;").replace('Transform root;','Transform root=new Transform();').replace('public MeshRenderer contact;',''))
print(grab("R162Rivals","static float Ramp(","Vector3 Route("))
print(grab("R162Rivals","void GiveSpace(","// Decisions run"))
print(grab("R165Duel","static bool ApproachPair(","bool SafeRub("))
print(grab("R165Duel","void Follow(","void ResolveDuel("))
print(grab("R166Traffic","static bool RightInside(","void ClearImpacts()"))
print(grab("R166Traffic","bool Contested(","void RivalStrike("))
print(grab("R168Pack","static int PairKey(","void StartPack("))
print(grab("R168Pack","void ReserveCorners(","static float AxisGap("))
print(grab("R167Draft","sealed class Slipstream","    }\n}"))
print(part(convoy,"const float Gate=","static float Stall("))
print(part(convoy,"float lastCourse;","public int CoursePlace"))
print(part(convoy,"static readonly float[,] Trim=","public float DriftDegrees"))
print(part(convoy,"static float CornerBend(","void SetGrid("))
print(part(convoy,"static Vector3 Axis(","var up=Vector3.Cross(f,x)"))
checks=(source/"Check188.cs.txt").read_text(encoding="utf8")
if "bool FreshCorner(" not in convoy:
    checks=checks.replace(checks[checks.index("// Begin pair check"):checks.index("// End pair check")],"")
print(fixture[1].replace("// TESTS",checks))
