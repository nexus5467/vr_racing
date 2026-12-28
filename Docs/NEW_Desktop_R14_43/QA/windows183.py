from pathlib import Path
import re,hashlib
d=Path('../../VR_Art/R14_43_NEW')
b=Path('Build183.log').read_text('utf-8',errors='ignore')
l=Path('Launch183.log').read_text('utf-8',errors='ignore')
dll=Path('../../Windows/VRRacing_Data/Managed/Assembly-CSharp.dll').read_bytes()
assert 'result=Succeeded, scenes=4' in b and 'errors=0' in b
assert 'R147 showroom ready exhibits=12' in l and 'resolution=400x320' in l and 'R14 fitted front liners' in l and 'R150 incompatible' not in l and 'R159 fitted inner floor' in l
assert l.count("R175 Coach PG86_")==5 and "R175 fit skipped" not in l
assert "R175 Crystal covers=True source=330/329 windscreen=True" in l
assert 'R176 Hide 512x512 linear shared' in l
assert l.count("R176 Coach slot=")==3 and "R176 Studio active" not in l and "R176 Coach anchor mismatch" not in l
gallery=Path("Gallery183LiveNew.log").read_text("utf8",errors="replace")
assert "R176 Studio active 192x192x6 batches=7 bay=0" in gallery and "R176 REFRACT active=True bay=0" in gallery
assert "R176 MATERIAL hide=512x512" in gallery and "ROUND BENCH done=True gallery" in gallery
assert 'R177 REFLECTION mask=FFE' in gallery and 'R177 SURVEY all=FFF' in gallery
assert not re.search('Shader error|error CS|Exception:|R155 missing|R155 wheel attachment unavailable|R155 retaining original|R155 using original',b+l)
assert len(re.findall(r'^R155 stand \d+ paint=[1-9]\d* wheels=True',l,re.M))==12
assert 'R156 812 retired four donor pipes' in l and 'R155 812 aero fitted' in l and 'R155 rally guards fitted' in l
r=[next(x for x in b.splitlines() if x.startswith('[BuildTools] result=')).split(', path=')[0]]
assert 'R162 reef export total=493 replacements=493' in b
r+=[l for l in b.splitlines() if l.startswith('R162 reef export')]
assert 'R163 shared ocean textures 110' in b
r += [ln for ln in b.splitlines() if ln.startswith('R163 shared ocean textures')]
for name in ['R177Rear','R177Parked','R177Fair','R177Dial','R176Coach','R176Studio','R175Coach','R175Crystal','R174Body','R174Detail','R173Gallery','R173Wake','R172Quality','R172Reflections','R172Optics','R172City','R171Event','R171Night','R171ABS','R171Wipers','R170Transit','R170Glass','R170Weather','R170Rain','R169Thermal','R169Effects','R168Drift','R168Polish','R167Grip','R167BodyDamage','R166Impact','R165StartGate','R164Race','R164RaceHud','R164RaceCues','R164Span','R164Finish','R164Navigator','R163ReefPages','R163Models','R162Rivals','R162Sprint','R161Flight','R161FlightAudio','R161Harbor','R161Isles','R161Trace','R160Quality','R160Scatter','R159RoadLight','R12Coach','R158Samples','R13Cockpit','R157Synth','R157Powertrain','R157Ride','R146Motor','R148Door','R156Profiles','R155Garage','R10Fleet','R155Aero','R155Wheels','R155Paint']:
 assert name.encode()+b'\x00' in dll,name
 r.append(name+' present in player assembly')
for name in ['R183Keys','R183Transfer','R181Tape','ProbeRearMs','ProbeRearFrame','R174StudioCheck','R173HallTest','LatestRaw','R162Runner','R162Builder','R162Check','R162Probe','R162Timings','R161Runner','R161Builder','R161Check','R161Probe','R160Runner','R160Probe','R160Check','R160Builder','R159Runner','R159Check','R158Runner','R158Check','R157Runner','R157Check','R156Runner','R147Runner','R156Check','R147Check']:assert name.encode()+b'\x00' not in dll
assert 'R165 bridge templates=164 repeated=448 total=612' in b
r.append("R164 buffered span visuals 612")
for s in ["get_RackWeight","get_RivalPuffs","get_CounterDegrees","get_DriftEntries","get_SteeringFromKeys","get_ComfortLimited","get_WeightShift","get_PeakTyreC","get_PeakDiscC","get_PeakSqueal","get_ParallelRuns","get_SweepCorrections","get_RepeatContacts","get_DraftPassCount","get_PlayerDents","get_CounterInput","RivalStrike","CheckContact","Unsettle","get_ContactLevel","get_SideHitCount","get_RearCount","get_PeakSlip","SetGridTorque","ResolveDuel","get_StartSignal","get_Finishers","get_FieldSize","get_ArrivalBays"]:
 assert s.encode()+b'\x00' in dll,s
 r.append(s+' present in player assembly')
r += [l for l in b.splitlines() if l.startswith('R165 shared reef materials')]
r.append('QA runner names absent from player assembly')
for name in ['R177Outlet.bytes','R177Ruby.bytes','R177ParkedData.bytes','R177Parked.shader','R177Dial.bytes','R177Fair.bytes','R177DialFinish.shader','R176Hide.bytes','R176CoachData.bytes','R176CoachTrim.shader','R175CoachData.bytes','R175Mould.bytes','R175Crystal.shader','R175CrystalData.bytes','R174Studio.bytes','R174Driver.bytes','R174Rims.bytes','R174Horizon0.bytes','R174Horizon4.bytes','R173Wake.shader','R172Ridge.shader','R171Wiper.shader','R171Glow.shader','R170Mist.shader','R11Rain.shader','R11Cloud.shader','R169Rubber.shader','R169Smoke.shader','R168Polish.bytes','R166PG86.bytes','R166S34.bytes','R166Impact.shader','R164FinishPier.bytes','R164Finish.shader','R164Line.bytes','R163Rally.bytes','R163Fastback.bytes','R163HarborMist.shader','R163HarborVeil.bytes','R162Rival.shader','R162Pack.bytes','R161Waymark.bytes','R161Cliffs.bytes','R161Waymark.shader','R161Harbor.shader','R160Highlands.bytes','R160Mist.shader','R160Solid.shader','Highland.shader','R146Facade.shader','R10Street.shader','TrackSurface.shader','NEW_R08/Shaders/Surface.shader','R152Front.shader','R152Tail.shader','R152FrontOptics.bytes','R152TailFit.bytes','R147Hall.shader','R11Lens.shader','R12Finish.shader','R12Cabins.bytes','R155Rim.shader','R10Kit.bytes','R156Glass.shader','R13Screen.shader','R10Mirror.shader','R13Mirror.shader','R151Mirror.shader','R08Windscreen.shader','R155Aero.shader','R155AeroData.bytes','R147Finish.shader','R10Enamel.shader']+[f'R158Voice{i:02}.bytes' for i in range(12)]:
 assert '/'+name in b,name
 r.append(name+' included')
for name in ['VRRacing_Data/Plugins/x86_64/GalleryRT173.dll','nvngx_dlss.dll','NVTuanjiePlugin.dll','VRRacing_Data/Managed/UnityEngine.NVIDIAModule.dll']:
 p=Path('../../Windows')/name
 assert p.is_file() and p.stat().st_size>8192
 r.append(name+' SHA256 '+hashlib.sha256(p.read_bytes()).hexdigest())
assert not list(Path('../../Windows').rglob("Clock173.dll"))
assert Path('../../Windows/VRRacing_Data/Plugins/x86_64/GalleryRT173.dll').read_bytes()==Path('../../../R14_39/Lab/GalleryRT173.dll').read_bytes()
r.append('Entry smoke: room capture idle outside 6.63 m (start distance 7.77 m); localized RT active.')
r.append('Near gallery check in instrumented game: environment survey active at display 0; glass active; shared grain 512x512.')
r.append('Assembly-CSharp.dll SHA256 '+hashlib.sha256(dll).hexdigest())
r += [x for x in l.splitlines() if x.startswith(('R179 ','R178 ','R177 ','R176 ','R175 ','R155 ','R156 ','R158 ','R159 ','R150 display ready','R147 showroom ready'))]
if 'xrCreateInstance: XR_ERROR_RUNTIME_UNAVAILABLE' in l:r.append('xrCreateInstance: XR_ERROR_RUNTIME_UNAVAILABLE')
from datetime import datetime,timezone
r.insert(1,'Build log time UTC '+datetime.fromtimestamp(Path('Build183.log').stat().st_mtime,tz=timezone.utc).isoformat())
print(r[0],r[1])
(d/'Reports/Windows.txt').write_bytes(('\n'.join(r)+'\n').encode())
