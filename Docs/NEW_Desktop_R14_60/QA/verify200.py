"""Recompute the published R14.60 acceptance tables. Python 3.10+, no network."""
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
cases = table("Journey200.csv")
assert len(cases) == len({c["case"] for c in cases}) == 31
total = 0
for c in cases:
    t = read(r / (c["case"] + ".txt"))
    n = int(c["checks"])
    assert "JOURNEY check=False" not in t and t.count("JOURNEY check=True ") == n
    assert f"JOURNEY complete=True assertions={n} failed=0" in t
    total += n
seasons = table("Season200.csv")
page = json.loads(read(d / "Results.js").split("=", 1)[-1].strip().rstrip(";"))
assert len(seasons) == len(page["rounds"]) == 6
assert len(set(page["drivers"])) == 8
rewards = (0,25,18,15,12,10,8,6,4,0)
totals, history = [0]*8, []
for number, race in enumerate(seasons, 1):
    assert int(race["round"]) == number
    places = [int(race[f"place{i}"]) for i in range(8)]
    assert sorted(p for p in places if p != 9) == list(range(1,9-places.count(9)))
    history.append(places)
    totals = [p + rewards[k] for p,k in zip(totals,places)]
    def key(i):
        return [-totals[i]] + [-sum(r[i]==p for r in history) for p in range(1,9)] + [r[i] for r in history[::-1]] + [i]
    order = sorted(range(8), key=key)
    assert totals == [int(race[f"score{i}"]) for i in range(8)]
    assert order == [int(race[f"order{i}"]) for i in range(8)]
    assert page["rounds"][number-1] == [number,race["event"],float(race["seconds"]),*places,*totals,*order]
assert "champion="+str(order[0])+" " in read(r / "SeriesAll200B.txt")
assert "new season preserves titles + profile" in read(r / "SeriesAll200BCold.txt")
assert "legacy unfinished season retains scores" in read(r/"SeriesLegacy200B.txt")
assert "new season switches to mixed calendar" in read(r/"SeriesLegacy200B.txt")
saved = table("Continue200.csv")
assert [int(line["kind"]) for line in saved]==[1,2,3,4]
for row in saved:
    assert float(row["savedClock"])==float(row["loadedClock"])<float(row["finish"])
    assert abs(float(row["savedMetres"])-float(row["loadedMetres"])) < 7
    assert abs(abs(float(row["savedMetres"])-float(row["loadedMetres"]))-float(row["difference"])) < .005
for n in (2,3):
    group=[row for row in table("Laps200.csv") if int(row["laps"])==n]
    assert len(group)==n and int(group[-1]["resets"])==int(n==2)
    t=0
    for k,item in enumerate(group,1):
        t+=float(item["split"])
        assert int(item["index"])==k and abs(t-float(item["elapsed"]))<.002
tests=table("Duels200.csv")
assert len(tests)==6
for mode in [2,3]:
    byMode=[d for d in tests if int(d["kind"])==mode]
    assert sorted(int(row["field"]) for row in byMode)==[4,6,8]
    for row in byMode:
        assert 1<=int(row["rank"])<=int(row["field"])
        if mode==2:
            assert int(row["gates"])==int(row["field"])-2
            assert (row["eliminated"]=="True")== (int(row["rank"])>2)
        if mode==3 and row["won"]=="True":
            assert row["caught"]=="True"
times=table("Clock200.csv")
assert len(times)==5 and len(page["timed"])==5
for k,item in enumerate(times):
    assert int(item["gate"])==k+1 and int(item["deadline"])==[36,76,129,165,189][k]
    assert abs(float(item["elapsed"])+float(item["spare"])-float(item["deadline"]))<.002
    assert 0<=float(item["spare"])<int(item["deadline"])
    assert page["timed"][k]==[float(x) for x in item.values()]
assert "timeout before next gate" in read(r/"TimedLate200B.txt")
assert "history restored clock rule" in read(r/"Timed200B.txt")
ghost=table("SandGhost200.csv")[0]
assert int(ghost["leg"])==7 and int(ghost["bytes"])==32+36*int(ghost["samples"])
assert len(ghost["sha256"])==64
matrix=table("Grid200.csv")
assert len(matrix)==720 and all(int(row["overlaps"])==0 for row in matrix)
assert "PASS 8063" in read(r/"SeasonRules200.txt")
assert "PASS 63615" in read(r/"LapRules200.txt")
assert "PASS 75 deadline trials" in read(r/"LapRules200.txt")
races = table("Race.csv")
assert len(races)==11 and set(int(i["field"]) for i in races)=={4,6,8}
for row in races:
    assert row["finished"] == row["field"] and row["slides"] == row["recovered"]
assert len(table("Duels194.csv")) == 11
for i in (0, 9, 11):
    raw = read(r / f"Seat195_{i}.txt")
    assert "XRTEST DONE errors=0" in raw and raw.count("XRTEST 200 ") == 16
for x in ["Launch200", "VerifyExtract200"]:
    raw=read(r / (x+".txt"))
    assert "exhibits=12" in raw and "R195 menu ready" in raw and "R173 RT ready Vulkan" in raw
frames = table("City200.csv")
ms = [float(f["ms"]) for f in frames]
assert len(ms)==900 and min(ms)>0
fps=1000/statistics.mean(ms)
print(f"{total} checks, six-round season, four suspensions, four new events, 11 races, 3 simulated XR sessions, desktop {fps:.2f} fps, p95 {sorted(ms)[854]:.2f} ms")
