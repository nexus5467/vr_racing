"""Recompute the published R14.58 acceptance tables. Python 3.10+, no network."""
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
cases = table("Journey198.csv")
assert len(cases) == len({c["case"] for c in cases}) == 24
total = 0
for c in cases:
    t = read(r / (c["case"] + ".txt"))
    n = int(c["checks"])
    assert "JOURNEY check=False" not in t and t.count("JOURNEY check=True ") == n
    assert f"JOURNEY complete=True assertions={n} failed=0" in t
    total += n
runs = table("Championship198.csv")
assert [int(a["field"]) for a in runs] == [4, 6, 8]
for c in runs:
    parts = sum(float(c[k]) for k in "city ridge rock summit bridge ocean finale".split())
    assert abs(parts - float(c["seconds"])) < .01
    rank = int(c["rank"])
    assert 1 <= rank <= int(c["field"])
    assert int(c["xp"]) == 110 + (40 if rank == 1 else 20 if rank <= 3 else 0)
t = table("Trajectories198.csv")
assert [int(c["leg"]) for c in t] == list(range(-1, 7))
for a in t:
    assert int(a["bytes"]) == 32 + 36 * int(a["samples"])
p = table("Practice198.csv")
assert len(p) == 7
for i, row in enumerate(p):
    first, second = float(row["first"]), float(row["second"])
    assert int(row["leg"]) == i and abs(float(row["delta"]) - second + first) < .002
    assert min(int(row[k]) for k in ["visible", "compared"]) > 20 and int(row["mismatch"]) == 0
    assert abs(float(t[i+1]["seconds"]) - min(first, second)) < .002
legs = json.loads(read(d / "Results.js").split("=", 1)[-1].strip().rstrip(";"))
assert len(legs) == 7
for a, b in zip(legs, p):
    assert a[1:] == [float(b["first"]), float(b["second"]), int(b["visible"])]
assert [(float(x["metres"]), int(x["reset"])) for x in table("Desert198.csv")] == [(5200,0),(5200,1)]
races = table("Race.csv")
assert len(races)==11 and set(int(i["field"]) for i in races)=={4,6,8}
for row in races:
    assert row["finished"] == row["field"] and row["slides"] == row["recovered"]
assert len(table("Duels194.csv")) == 11
for i in (0, 9, 11):
    raw = read(r / f"Seat195_{i}.txt")
    assert "XRTEST DONE errors=0" in raw and raw.count("XRTEST 198 ") >= 20
for x in ["Launch198", "VerifyExtract198"]:
    raw=read(r / (x+".txt"))
    assert "exhibits=12" in raw and "R195 menu ready" in raw and "R173 RT ready Vulkan" in raw
frames = table("City198.csv")
ms = [float(f["ms"]) for f in frames]
assert len(ms)==900 and min(ms)>0
fps=1000/statistics.mean(ms)
print(f"{total} checks, 7 practice replays, 3 championships, 11 races, 3 simulated XR sessions, desktop {fps:.2f} fps, p95 {sorted(ms)[854]:.2f} ms")
