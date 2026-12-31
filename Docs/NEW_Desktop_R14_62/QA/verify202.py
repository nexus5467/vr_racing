"""Recompute the published R14.62 acceptance tables. Python 3.10+, no network."""
from pathlib import Path
import csv, json, hashlib, re, statistics
d = Path(__file__).resolve().parent.parent
r = d / "Reports"

def read(path):
    return path.read_text("utf-8-sig")

def table(name):
    return list(csv.DictReader(read(r / name).splitlines()))

manifest = d / "SHA256SUMS.txt"
if manifest.exists():
    files = set()
    for line in read(manifest).splitlines():
        expected, name = line.split("  ", 1)
        p = d / name
        assert p.resolve().is_relative_to(d) and name not in files, name
        assert hashlib.sha256(p.read_bytes()).hexdigest() == expected, name
        files.add(name)
    assert files == {f.relative_to(d).as_posix() for f in d.rglob("*") if f.is_file() and f != manifest}
cases = table("Journey202.csv")
assert len(cases) == len({c["case"] for c in cases}) == 25
total = 0
for c in cases:
    t = read(r / (c["case"] + ".txt"))
    n = int(c["checks"])
    assert "JOURNEY check=False" not in t and t.count("JOURNEY check=True ") == n
    assert f"JOURNEY complete=True assertions={n} failed=0" in t
    total += n
def data(path):
    return json.loads(read(d/path).split("=",1)[1].strip().rstrip(";"))
tracks=data("Track.js")
gallery=data("Gallery.js")
assert sum(len(items) for items in gallery.values())==30
for group in gallery.values():
    for frame,*_ in group:
        assert (d/"Frames"/(frame+".jpg")).stat().st_size>12000
packets=table("Tape202.csv")
assert len(packets)==15
runs={z['test']:z for z in packets if z["type"]=="finish"}
assert set(int(x["field"]) for x in packets)=={1,4,6,8}
for item in packets:
    n=int(item["field"])
    size=int(item["frames"])
    assert item["version"]=="2" and float(item["seconds"])>0
    assert 88+4*n+int(item['marks'])*5+(8+33*n)*size==int(item["bytes"])<=8388608
    assert len(item["samples"].split())==n and all(0<int(x)<=size for x in item["samples"].split())
    assert re.fullmatch(r'[0-9a-f]{64}',item["sha256"])
    assert float(item['maxKmh'])>=0
    if item['type']=='finish':
        assert int(item["finishes"])+int(item["timeouts"])+int(item["cuts"])==1
        if item['course']=='-1':assert all(m=='127' for m in item['stageMasks'].split())
assert len(tracks)==7
for clip in tracks:
    record=runs[clip['id']]
    assert [int(k) for k in record['slots'].split()]==clip['slots']
    assert len(clip['events'])==int(record['marks'])
    grid=clip['samples']
    assert grid[0][0]==0 and abs(grid[-1][0]-float(record['seconds']))<.002
    assert all(x[0]<y[0] for x,y in zip(grid,grid[1:]))
    assert all(len(x)==4+int(record['field']) for x in grid)
assert set(range(6))<=set(v[1] for c in tracks for v in c["events"])
assert runs['Keep200B']['resumes']=='1' and float(runs['Keep200B']['offset'])==0
assert runs['FullDriftSlide08C']['drifts']!='0' and runs['FullJump202C']['flights']!='0'
assert int(runs["DuelChase6B"]["impacts"])>0 and runs["DuelCut8B"]["cuts"]=="1"
assert int(runs['TimedLate200B']['timeouts'])==1
for n in ("Award202C","Lap3FilmC"):
    for tail in ("","Cold"):
        txt=read(r/(n+tail+".txt"))
        assert "view released no duplicate results" in txt and "all seats wrap" in txt and "instruments moving" in txt
        assert "JOURNEY CINEMA " in txt and "all recorded stages " in txt
        if tail:assert "replay exits without new history or earnings" in txt
assert "XR offscreen monitor" in read(r/"Lap3FilmC.txt")
assert "medal and reward survive restart" in read(r/"Award202CCold.txt")
assert "no title blocks finale" in read(r/"Award202C.txt")
pilot=next(x for x in table("Honours202.csv") if x['case']=='Award202C')
assert pilot['champion']=='True' and pilot['medal']=='1' and int(pilot['gifts'])&8 and int(pilot['owned'])&8
assert int(pilot["balance"])==5000+int(pilot["earned"])
assert 'PASS 8064' in read(r/'Tape202.txt') and 'PASS 459' in read(r/'Finale202.txt')
races = table("Race.csv")
assert len(races)==11 and set(int(i["field"]) for i in races)=={4,6,8}
for row in races:
    assert row["finished"] == row["field"] and row["slides"] == row["recovered"]
assert len(table("Duels194.csv")) == 11
for i in (0, 9, 11):
    raw = read(r / f"Seat195_{i}.txt")
    assert "XRTEST DONE errors=0" in raw and raw.count("XRTEST 202 ") == 7
for x in ["Launch202", "VerifyExtract202"]:
    raw=read(r / (x+".txt"))
    assert "exhibits=12" in raw and "R195 menu ready" in raw and "R173 RT ready Vulkan" in raw
frames = table("City202.csv")
ms = [float(f["ms"]) for f in frames]
assert len(ms)==900 and min(ms)>0
fps=1000/statistics.mean(ms)
print(f"{total} checks, championship, five cameras, 15 packets, v2 telemetry, 11 races, 3 simulated XR sessions, desktop {fps:.2f} fps, p95 {sorted(ms)[854]:.2f} ms")
