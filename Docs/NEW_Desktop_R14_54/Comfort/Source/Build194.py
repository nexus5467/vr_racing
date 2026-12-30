"""Build the static replay from paired source traces. Python 3.9+, stdlib only."""
from pathlib import Path
from collections import defaultdict
import base64
import csv
import json
import struct
import sys

here = Path(__file__).resolve().parent
source = Path(sys.argv[1]) if len(sys.argv) > 1 else here / "Traces194.csv"
target = Path(sys.argv[2]) if len(sys.argv) > 2 else here.parent / "Comfort194.html"
pairs = defaultdict(list)
with source.open(encoding="utf-8", newline="") as f:
    for r in list(csv.reader(f))[1:]:
        pairs[r[1], int(r[0])].append(tuple(map(float, r[2:])))
assert len(pairs) == 60
data = {}

def clear(rows, idx):
    last = max((i for i,r in enumerate(rows) if r[idx] > 0), default=-1)
    return rows[last+1][0] if last >= 0 else 0

with (source.parent / "Summary194.csv").open("w", encoding="utf-8", newline="") as f:
    summary = csv.writer(f)
    summary.writerow(["scenario", "hz", "samples", "edge_min193", "edge_min194", "load_min193",
                      "load_min194", "bank_6deg_max193", "bank_6deg_max194", "edge_off_sec193",
                      "edge_off_sec194", "extra_exit_ms"])
    for (kind, hz), rows in pairs.items():
        window = [r for r in rows if .5 <= r[0] < 3.4]
        stats = [min(r[i] for r in window) for i in range(5,9)]
        stats += [6*max(r[i] for r in window) for i in (9,10)]
        stats += [clear(rows, i) for i in (5,6)]
        stats.append(1000*(stats[-1] - stats[-2]))
        assert abs(stats[-1]) <= 55, (kind,hz,stats)
        if kind=="chain":
            assert stats[1] > stats[0]+.09 and stats[3] > stats[2]+.1 and stats[5] < stats[4]
            assert all(a[5:]==b[5:] for a,b in zip(rows, pairs["mirror", hz]))
        if kind in ("grip", "brake", "straight", "low"):
            assert all(r[5:11:2]==r[6:11:2] for r in rows)
        summary.writerow([kind,hz,len(rows)]+[round(x,7) for x in stats])
        # Compact offline plot. The full-precision trace remains in the CSV.
        packed = bytearray()
        for r in rows:
            t,dt,yaw,slip,on,*signal = r
            packed.extend(struct.pack("<HHhhB6H", round(1e4*t), round(100*dt), round(1e3*yaw),
                                      round(1e3*slip), int(on), *(round(v*6e4) for v in signal[:4]),
                                      *(round(v*6e5) for v in signal[4:])))
        data[f"{kind}-{hz}"] = {"samples": base64.b64encode(packed).decode("ascii"),
                                 "stats": [round(v,7) for v in stats]}
template = here.joinpath("View194.html").read_text(encoding="utf-8")
assert template.count("__DATA__") == 1
target.write_text(template.replace("__DATA__",json.dumps(data,separators=(",",":"))),encoding="utf-8")
print(f"{len(data)} cases / {sum(map(len,pairs.values()))} frames / {target.name}")
