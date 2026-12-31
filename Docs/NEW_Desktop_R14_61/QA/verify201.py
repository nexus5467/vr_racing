"""Recompute the published R14.61 acceptance tables. Python 3.10+, no network."""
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
cases = table("Journey201.csv")
assert len(cases) == len({c["case"] for c in cases}) == 30
total = 0
for c in cases:
    t = read(r / (c["case"] + ".txt"))
    n = int(c["checks"])
    assert "JOURNEY check=False" not in t and t.count("JOURNEY check=True ") == n
    assert f"JOURNEY complete=True assertions={n} failed=0" in t
    total += n
data=json.loads(read(d/"Results.js").split("=",1)[1].strip().rstrip(";"))
assert len(data["gallery"])==27
for key,*_ in data["gallery"]:assert (d/"Frames"/(key+".jpg")).is_file()
wallet={t["case"]:t for t in table("Ledger201.csv")}
for t in wallet.values():
    assert 5000+int(t["earned"])-int(t["spent"])==int(t["balance"])
for k in ("Shop201C","Shop201CCold"):
    assert wallet[k]["balance"]=="800" and wallet[k]["spent"]=="4200" and wallet[k]["ownedMask"]=="513"
assert "V8 eligible after relaunch" in read(r/"SeriesPair200CCold.txt")
assert wallet["SeriesPair200CCold"]["spent"]=="6400"
assert wallet["TimedLate200B"]["earned"]==wallet["Lap2B"]["earned"]=="0"
assert wallet["DuelCut8C"]["earned"]=="450"
for k in ("Keep200CCold","KeepDuelCutCCold"):
    assert wallet[k]["receipts"]=="1" and int(wallet[k]["earned"])>0
sums=[0]*8
rows=[]
cash=5000
for i,x in enumerate(table("Season201.csv")):
    a=table("Rewards201.csv")[i]
    assert data["awards"][i]==list(map(int,a.values()))
    assert data["season"][i]==list(map(int,x.values()))
    places=[int(x["place"+str(p)]) for p in range(8)]
    rows.append(places)
    sums=[value+[0,25,18,15,12,10,8,6,4,0][p] for value,p in zip(sums,places)]
    order=sorted(range(8),key=lambda j:[-sums[j]]+[-sum(v[j]==p for v in rows) for p in range(1,9)]+[v[j] for v in rows[::-1]]+[j])
    assert sums==[int(x["score"+str(j)]) for j in range(8)] and order==[int(x["order"+str(j)]) for j in range(8)]
    assert int(a["chapter"])==[0,2000,0,3000,0,4000][i]
    assert int(a["season"])==(0 if i<5 else 10000 if order[0]==0 else 6000 if 0 in order[:3] else 3000)
    cash+=sum(int(a[k]) for k in ("race","level","chapter","season"))
    assert int(a["balance"])==cash
assert len(rows)==6 and int(wallet["SeriesAll200CCold"]["balance"])==cash
assert read(r/"SeriesAll200C.txt").count("no duplicate settlement")==6
assert "PASS 397 " in read(r/"Bank201.txt") and "PASS 20560 " in read(r/"Tune201.txt")
cat=table("Catalogue201.csv")
assert len(cat)==144 and len({v["item"] for v in cat})==36
for i,x in enumerate(cat):
    assert int(x["priceStep"])==int(x["tier"])*([550,400,450][int(x["part"])]+120*(int(x["unlock"])-1))
    assert float(x["gainPercent"])==data["cars"][i][8]
    if i%4:assert float(x["gainPercent"])>float(cat[i-1]["gainPercent"])
grid=table("Grid201.csv")
assert len(grid)==720
for x in grid:
    assert int(x["playerOverlaps"])==int(x["overlaps"])==0
    if x["XR"]=="True" or x["level"]=="0":assert int(x["playerHits"])==0
    assert 0<=float(x["peakPush"])<=[0,.48,.86][int(x["level"])]+.00001
contacts=table("Contact201.csv")
assert set(int(x['field']) for x in contacts)=={4,6,8}
for kind in (1,3):
    assert any(x["kind"]==str(kind) and int(x["playerHits"])>0 and int(x["returns"])>0 for x in contacts)
races = table("Race.csv")
assert len(races)==11 and set(int(i["field"]) for i in races)=={4,6,8}
for row in races:
    assert row["finished"] == row["field"] and row["slides"] == row["recovered"]
assert len(table("Duels194.csv")) == 11
stock = table("Stock201.csv")
assert len(stock)==11
for i,x in enumerate(stock):
    assert x['case']==races[i]['case'] and x['rank61']==races[i]['rank'] and x['seconds61']==races[i]['seconds']
    assert abs(float(x["seconds61"])-float(x["seconds60"])-float(x["deltaSeconds"]))<.0001
for i in (0, 9, 11):
    raw = read(r / f"Seat195_{i}.txt")
    assert "XRTEST DONE errors=0" in raw and raw.count("XRTEST 201 ") == 10
for x in ["Launch201", "VerifyExtract201"]:
    raw=read(r / (x+".txt"))
    assert "exhibits=12" in raw and "R195 menu ready" in raw and "R173 RT ready Vulkan" in raw
frames = table("City201.csv")
ms = [float(f["ms"]) for f in frames]
assert len(ms)==900 and min(ms)>0
fps=1000/statistics.mean(ms)
print(f"{total} checks, 6-round championship, wallets, 768 kits, 720 grids, 11 races, 3 simulated XR sessions, desktop {fps:.2f} fps, p95 {sorted(ms)[854]:.2f} ms")
