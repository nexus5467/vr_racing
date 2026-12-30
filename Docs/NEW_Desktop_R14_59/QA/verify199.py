"""Recompute the published R14.59 acceptance tables. Python 3.10+, no network."""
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
cases = table("Journey199.csv")
assert len(cases) == len({c["case"] for c in cases}) == 22
total = 0
for c in cases:
    t = read(r / (c["case"] + ".txt"))
    n = int(c["checks"])
    assert "JOURNEY check=False" not in t and t.count("JOURNEY check=True ") == n
    assert f"JOURNEY complete=True assertions={n} failed=0" in t
    total += n
seasons = table("Season199.csv")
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
assert "champion="+str(order[0])+" " in read(r / "SeasonAll199B.txt")
assert "new season preserves titles + profile" in read(r / "SeasonAll199BCold.txt")
saved = table("Continue199.csv")
assert len(saved)==3 and {int(l["field"]) for l in saved}=={1,8}
for row in saved:
    assert float(row["loadedClock"])==float(row["savedClock"])<float(row["finish"])
    assert abs(float(row["loadedMetres"])-float(row["savedMetres"]))<7
allcars = table("SandResults199.csv")
heats = table("Sand199.csv")
assert [int(k["field"]) for k in heats]==[4,6,8]
for h in heats:
    n=int(h["field"])
    cars=[row for row in allcars if row["field"]==str(n)]
    assert len(set(x['driver'] for x in cars))==n
    assert [int(x["rank"]) for x in cars]==list(range(1,n+1))
    assert int(h["models"])==n-1 and int(h["map"])>0
    clocks=[float(x["seconds"]) for x in cars]
    assert sorted(clocks)==clocks and abs(clocks[int(h["rank"])-1]-float(h["seconds"]))<.002
    assert cars[int(h["rank"])-1]["driver"]==page["drivers"][0]
ghost = table("SandGhost199.csv")[0]
assert int(ghost["leg"])==7 and int(ghost["bytes"])==32+36*int(ghost["samples"])
assert len(ghost["sha256"])==64
for proof in ("restore includes name scores and rollback","restore previous data","third slot independent"):
    assert proof in read(r / "Profiles199B.txt")
matrix = table("Grid199.csv")
assert len(matrix) == 144 and all(int(row["overlaps"])==0 for row in matrix)
assert "PASS 7399 season assertions" in read(r / "SeasonRules199.txt")
races = table("Race.csv")
assert len(races)==11 and set(int(i["field"]) for i in races)=={4,6,8}
for row in races:
    assert row["finished"] == row["field"] and row["slides"] == row["recovered"]
assert len(table("Duels194.csv")) == 11
for i in (0, 9, 11):
    raw = read(r / f"Seat195_{i}.txt")
    assert "XRTEST DONE errors=0" in raw and raw.count("XRTEST 199 ") == 10
for x in ["Launch199", "VerifyExtract199"]:
    raw=read(r / (x+".txt"))
    assert "exhibits=12" in raw and "R195 menu ready" in raw and "R173 RT ready Vulkan" in raw
frames = table("City199.csv")
ms = [float(f["ms"]) for f in frames]
assert len(ms)==900 and min(ms)>0
fps=1000/statistics.mean(ms)
print(f"{total} checks, six-round season, three suspensions, three desert races, 11 races, 3 simulated XR sessions, desktop {fps:.2f} fps, p95 {sorted(ms)[854]:.2f} ms")
