"""Compare full 120 Hz driver traces, including the frame of countersteer."""
from pathlib import Path
import argparse
import csv
import gzip
import math
import statistics
import sys

FAST = tuple(x + "Fast187Safe120" for x in ("Hold", "Flick", "Base", "Early"))
DESKTOP = ("EarlyKeys120", "HoldKeys120")
KEYS = ("age", "speed", "steer", "angle", "grip", "actualYaw")


def trace(root, label, case):
    name = f"Keys{label}_{case}_0.csv"
    path = root / name
    if not path.is_file():
        path = root / (name + ".gz")
    opener = gzip.open if path.suffix == ".gz" else open
    with opener(path, "rt", encoding="utf-8-sig", newline="") as f:
        rows = [x for x in csv.DictReader(f) if int(x["age"]) >= 0]
    if [int(x["age"]) for x in rows] != list(range(127)):
        raise ValueError(f"{name}: need all 127 samples aged 0 to 126")
    clock = [float(x["fixed"]) for x in rows]
    if any(abs(120 * (y - x) - 1) > .01 for x, y in zip(clock, clock[1:])):
        raise ValueError(f"{name}: expected exactly one 120 Hz physics step per row")
    if not all(math.isfinite(float(x[k])) for x in rows for k in KEYS):
        raise ValueError(f"{name}: invalid measurement")
    return rows


def metrics(rows):
    yaw = [float(x["actualYaw"]) for x in rows]
    acceleration = [abs((y - x) * 120) for x, y in zip(yaw, yaw[1:])]
    start = next(i for i, x in enumerate(rows) if float(x["req"]) < -.5)
    if yaw[start] <= 0:
        raise ValueError("No positive yaw before the request")
    cross = next(i for i in range(start + 1, len(rows)) if yaw[i] <= 0)
    if not all(v <= 0 for v in yaw[cross:cross + 3]) or cross + 2 >= len(rows):
        raise ValueError("No persistent zero crossing")
    return {
        "zeroSteps": cross - start,
        "zeroMs": round(1000 * (cross - start) / 120, 2),
        "peakDps2": round(max(acceleration), 2),
        "p95Dps2": round(statistics.quantiles(acceleration, n=20)[-1], 2),
        "reversePeakDps2": round(max(acceleration[start:]), 2),
        "maxSlipDeg": max(abs(float(x["angle"])) for x in rows),
        "peakYawDps": max(map(abs, yaw)),
        "startKmh": float(rows[0]["speed"]),
        "endKmh": float(rows[-1]["speed"]),
        **{key: int(rows[-1][key]) for key in ("entry", "catch", "trans", "impact")},
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prior", type=Path)
    parser.add_argument("current", type=Path, nargs="?")
    parser.add_argument("--before", default="188Final")
    parser.add_argument("--after", default="189Final")
    parser.add_argument("--strict", action="store_true",
                        help="Require faster reversal and lower peak on all four high-speed tests")
    args = parser.parse_args()
    if args.strict and args.current is None:
        parser.error("--strict needs both versions")
    writer = None
    errors = []
    for case in FAST + DESKTOP:
        old = trace(args.prior, args.before, case)
        variants = [(args.before, old)]
        if args.current is not None:
            new = trace(args.current, args.after, case)
            variants.append((args.after, new))
            if any(x[k] != y[k] for x, y in zip(old, new) for k in ("req", "held", "hb", "gas")):
                errors.append(f"{case}: changed inputs")
            if case in DESKTOP and any(x[k] != y[k] for x, y in zip(old, new) for k in KEYS):
                errors.append(f"{case}: desktop trajectory changed")
            if case in FAST:
                a, b = metrics(old), metrics(new)
                if abs(a["startKmh"] - b["startKmh"]) > .01 or any(
                        b[k] != a[k] for k in ("entry", "trans", "impact")) or b["catch"] < a["catch"]:
                    errors.append(f"{case}: changed start, entry, transfer, impact or lost catch")
                if args.strict and not (b["zeroSteps"] < a["zeroSteps"] and b["peakDps2"] < a["peakDps2"]):
                    errors.append(f"{case}: zero delay and peak did not both decrease")
        for version, rows in variants:
            data = dict(case=case, version=version, **metrics(rows))
            if writer is None:
                writer = csv.DictWriter(sys.stdout, fieldnames=list(data), lineterminator="\n")
                writer.writeheader()
            writer.writerow(data)
    if errors:
        raise SystemExit("\n".join(errors))


if __name__ == "__main__":
    main()
