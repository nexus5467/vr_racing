"""NEW R14.54. Compare fixed underwater windows in real-time drive CSVs."""
import argparse
import csv
import pathlib

def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("runs", nargs="+", type=pathlib.Path)
    args = p.parse_args()
    columns = ("metres", "wall_ms", "gpu_ms", "render_cpu_ms", "camera_mcycles",
               "pre_update_ms", "starts", "stops", "pending", "loading")
    print("run,centre_m,frames,over33_wall,wall_peak_ms,render_peak_at_" + ",".join(columns))
    for run in args.runs:
        windows = {14857: [], 15100: []}
        with run.open(encoding="utf-8-sig", newline="") as handle:
            data = csv.DictReader(handle)
            for row in data:
                m = float(row["metres"])
                if not 14832 <= m <= 15125:
                    continue
                for centre, rows in windows.items():
                    if abs(m - centre) <= 25:
                        rows.append(row)
        for centre, rows in windows.items():
            if not rows:
                raise ValueError(f"Missing station {centre} in {run.name}")
            peak = max(rows, key=lambda r: float(r["render_cpu_ms"]))
            wall = [float(r["wall_ms"]) for r in rows]
            print(run.name, centre, len(rows), sum(ms > 33.33 for ms in wall),
                  max(wall), *(peak.get(c, "") for c in columns), sep=",")

if __name__ == "__main__":
    main()
