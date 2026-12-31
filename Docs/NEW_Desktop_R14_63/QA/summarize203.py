# NEW RC1. python summarize203.py <Grid203.txt> <Balance203.csv>
import csv
import sys
from collections import defaultdict
from decimal import Decimal, ROUND_HALF_UP
from pathlib import Path

def summarize(log, output):
    pilots = defaultdict(list)
    cases = {}
    with Path(log).open(encoding="utf-8-sig") as source:
        for row in csv.DictReader(source, delimiter=" "):
            if int(row["playerOverlaps"]) or int(row["overlaps"]):
                raise ValueError("Clearance")
            if (row["XR"] == "True" or row["level"] == "0") and int(row["playerHits"]):
                raise ValueError("Player impulse")
            version = row["version"]
            pace, cars, difficulty, rank = (int(row[k]) for k in ("pace", "cars", "difficulty", "rank"))
            case = tuple(row[key] for key in "pace cars difficulty kind laps wet XR step weave".split())
            if (version,case) in cases or not 1 <= rank <= cars or (rank == 1) != (row["winner"] == "-1"):
                raise ValueError(case)
            cases[version,case] = rank
            pilots[pace, cars, difficulty, version].append(rank)
    if len(cases) != 2880 or any(("RC1", c) not in cases or ("R14.62", c) not in cases for _, c in cases):
        raise ValueError("Missing paired samples")
    with Path(output).open("w", newline="", encoding="utf-8") as report:
        out = csv.writer(report)
        out.writerow("pacePercent cars difficulty cases oldMeanRank rcMeanRank oldWins rcWins oldPodiums rcPodiums".split())
        for pace, cars, difficulty in sorted(set(k[:3] for k in pilots)):
            old, new = (pilots[pace, cars, difficulty, v] for v in ("R14.62", "RC1"))
            mean = lambda r: (Decimal(sum(r)) / len(r)).quantize(Decimal("0.000"), rounding=ROUND_HALF_UP)
            out.writerow([pace, cars, difficulty, len(old), mean(old), mean(new), old.count(1), new.count(1),
                          sum(x <= 3 for x in old), sum(x <= 3 for x in new)])
    print("PASS 1440 paired sand and circuit races. No recorded body overlaps or protected player impulses.")

if __name__ == "__main__":
    summarize(*sys.argv[1:])
