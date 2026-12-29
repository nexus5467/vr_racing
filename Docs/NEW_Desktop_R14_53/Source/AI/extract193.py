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
fixture=(source/"Offline193.cs.txt").read_text(encoding="utf8").split("// METHODS")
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
checks=(source/"Check193.cs.txt").read_text(encoding="utf8")
if "public int ExitReleases193 " not in convoy:
    checks=checks.split("// R14.53-BEGIN")[0]+checks.split("// R14.53-END")[-1] if "// R14.53-BEGIN" in checks else checks
    fixture[1]=fixture[1].replace(" unwind={ExitReleases193} relay={RelayHolds193}","")
if "public int PincerWaits " not in convoy:
    checks=checks.split("// R14.52-BEGIN")[0]+checks.split("// R14.52-END")[1]
    fixture[1]=fixture[1].replace(" syncWait={PincerWaits} exitReads={ExitReads}","")
if "public int PincerStarts " not in convoy:
    checks=checks.split("// R14.51-BEGIN")[0]+checks.split("// R14.51-END")[1]
    fixture[1]=fixture[1].replace("int nw=PincerStarts,mp=PincerOverlaps,nb=PincerBreaks,oldL=wingL,oldR=wingR;","")
    fixture[1]=fixture[1].replace(part(fixture[1],"if(snap.counter", "if(verbose&&(was"),"")
    fixture[1]=fixture[1].replace(" wings={PincerOverlaps}/{PincerStarts}/{PincerBreaks} counter={RepassWins}/{RepassStarts} missedPass={MissRepassWins}/{MissRepassStarts}","")
if "public int PairHolds " not in convoy:
    checks=checks.split("// R14.50-BEGIN")[0]+checks.split("// R14.50-END")[1]
    fixture[1]=fixture[1].replace(" missedDrive={MissedChaseDrives} flank={PairHolds} lift={RecoveryLifts}","")
if "public int ChaseStarts " not in convoy:
    checks=checks.replace("a.passing=true;a.tow.brake=1.4f;craft[1].coast=1.6f;","")
    checks=checks.split("// R14.49")[0]+"""return $"checks={passed} passed, strictLead=5.3, attackWindow=4.4, impactReturns={ImpactReturns}"; }"""
    fixture[1]=fixture[1].replace("/{ChaseStarts}", "").replace(" driven={ChaseDrives} stop={ChaseStops} lost={LostLeadGains}/{LostLeadStarts} linked={LinkedChallenges}", "").replace(" pow={craft[i].powered}", "")
print(fixture[1].replace("// TESTS",checks))
