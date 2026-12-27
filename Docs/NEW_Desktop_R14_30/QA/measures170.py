"""R14.30 | python -B measures170.py [--collect DIR] [--check]"""
import argparse
import collections
import csv
import io
import math
import re
import statistics
from pathlib import Path

HERE = Path(__file__).resolve().parent
RAW = HERE / "WeatherRaw"
REPORTS = HERE.parent / "Reports"
CARS = ("812 GTS", "V8 FASTBACK", "ELECTRIC GT", "HYPERCAR", "POCKET ROCKET", "RALLY HATCH",
        "TARGA", "TRACK DAY", "WIDEBODY", "PG86", "S34", "GMS 4×4")
MODES = ("干地", "微雨", "大雨", "动态")
BENCH = {(i, k): f"BenchStop{tag}CalmFour" + (f"{i:02d}" if i else "")
         for i in range(12) for k, tag in enumerate(("Dry", "Light", "Heavy"))}
RACES = ("Race170DryPark", "Race170FourEasyCalmLightPark", "Race170SixHeavyParkRight",
         "Race170EightCycleProWildParkLeft")
NAMES = [*BENCH.values(), "Switch170", *RACES]
EVENTS = ("R167 CAR ", "R170 SET ", "R170 STOP ", "R170 DATA ", "ROUND BENCH ",
          "R164 RESULT ", "R164 DOCK time=", "R165 DATA ", "R165 TABLE ", "R164 SPLIT ",
          "R166 HIT ", "R161 TRIP ")
FIELDS = ("tick,stage,m,kph,side,time,mode,rain,wet,pool,lat,long,drain,water,wiper,phase,"
          "sweeps,checks,yields,rainCount,tail,aiTail,live,draws,hiss")

def require(ok, reason):
    if not ok:
        raise ValueError(reason)

def write(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(text.encode("utf-8"))

def collect(folder):
    """Copy selected events and complete telemetry without platform or user paths."""
    logs, samples = [], ["run," + FIELDS]
    for name in NAMES:
        ll = (folder / (name + ".log")).read_text(encoding="utf-8-sig", errors="replace")
        require(not re.search(r"^(?:FAIL\b|\w*Exception\b|Error:)", ll, re.M), name + " error")
        bench = next(line for line in ll.splitlines() if line.startswith("R160 BENCH "))
        require("name=" + name + " " in bench and "xr=False" in bench, name + " identity")
        events = [line for line in ll.splitlines() if line.startswith(EVENTS)]
        require(all(":\\" not in e and ":/" not in e for e in events), name + " unsafe log")
        logs.extend([name + "\t" + e for e in events])
        rows = (folder / (name + "_weather.csv")).read_text(encoding="utf-8-sig").splitlines()
        require(rows[0] == FIELDS, name + " schema")
        require(all(re.fullmatch(r"[-+.,0-9]+", row) for row in rows[1:]), name + " bad sample")
        samples.extend(name + "," + row for row in rows[1:])
    probe = (folder / "R162Probe.cs").read_text(encoding="utf-8-sig")
    snippets = ("Time.captureDeltaTime=", "foreach(var row in File.ReadLines(Path.Combine(folder,alt?",
                "var p=rb.position;", "float v=rb.velocity.magnitude;", "int stage=stages[index]",
                "if(j<440||", "var f=R170Weather.GripAt(0)","met.WriteLine(System.FormattableString", "if(m>=16&&stopAt<0)",
                "brakeOrigin=brakePrevious", "rb.velocity=rb.velocity.normalized", "BrakeReverse=1;HandBrake=false;",
                "dist+=Vector3.Distance", "if((v<.55f||", "if(j==136)", "if(j==296)", "if(j==500){bool good=hud.")
    extract = [f"{i:4d}  {s.strip()}" for i, s in enumerate(probe.splitlines(), 1) if any(p in s for p in snippets)]
    require(all(any(p in line for line in extract) for p in snippets), "Probe source mismatch")
    write(RAW / "events.txt", "\n".join(logs) + "\n")
    write(RAW / "weather.csv", "\n".join(samples) + "\n")
    write(RAW / "probe.txt", "\n".join(extract) + "\n")

def pairs(line):
    return dict(re.findall(r"(\w+)=([^\s]+)", line))

def load():
    logs = collections.defaultdict(list)
    samples = collections.defaultdict(list)
    for raw in (RAW / "events.txt").read_text(encoding="utf-8").splitlines():
        name, line = raw.split("\t", 1)
        logs[name].append(line)
    with (RAW / "weather.csv").open(encoding="utf-8", newline="") as stream:
        reader = csv.DictReader(stream)
        require(reader.fieldnames == ["run", *FIELDS.split(",")], "bad CSV header")
        for row in reader:
            name = row.pop("run")
            sample = {k: float(v) for k, v in row.items()}
            require(all(map(math.isfinite, sample.values())), name + " non-finite sample")
            samples[name].append(sample)
    require(set(logs) == set(samples) == set(NAMES), "missing or unexpected run")
    return logs, samples

def analyse(logs, samples):
    def match(tag):
        return [s for s in logs[name] if s.startswith(tag)]
    def event(tag):
        lines = match(tag)
        require(len(lines) == 1, name + " " + tag)
        return pairs(lines[0])
    stops, races = {}, []
    ids = {n: k for k, n in BENCH.items()}
    for name in NAMES:
        trace = samples[name]
        ticks = [r["tick"] for r in trace]
        require(ticks == [i for i in range(3, int(ticks[-1])+1) if i<440 or i%8==0], name+" cadence")
        require(event("ROUND BENCH")["done"] == "True", name + " did not pass")
        data = event("R170 DATA ")
        slot = int(data["slot"])
        require(match("R167 CAR ")[0].startswith(f"R167 CAR {slot} expected={slot} "), name+" car")
        if name == "Switch170":
            by = {int(s["tick"]): s for s in trace}
            require(data["practice"]=="True" and int(data["mode"])==0, "switch did not isolate record")
            require(all(r["mode"] == (2 if 136 < r["tick"] <= 296 else 0) for r in trace), "switch order")
            require(by[296]["rain"]==1 and trace[-1]["rain"]==0 and trace[-1]["wet"]>0, "wet tail")
            clear = next(r for r in trace if r["tick"]>296 and r["rain"]==0)
            require(clear["rainCount"]==0 and clear["wet"]>trace[-1]["wet"], "drying")
            switch = (clear, trace[-1])
            continue
        expected = ids.get(name, (0, RACES.index(name) if name in RACES else -1))
        mode = int(data["mode"])
        require((slot, mode) == expected and {s["mode"] for s in trace} == {mode}, name+" mode")
        require(data["practice"]=="False", name+" practice")
        if name in ids:
            start, end = event("R170 SET "), event("R170 STOP ")
            a = next(i for i, r in enumerate(trace) if r["m"] >= 16)
            run = trace[a:]
            initial = float(start["speed"])
            require(run[0]["m"]==int(start["m"])==16 and initial==float(end["start"])==80, name+" start")
            require(int(end["slot"])==slot and int(end["mode"])==mode, name+" id")
            require(all(r["stage"]==0 and r["wet"]==r["rain"]==(0,.35,1)[mode] for r in run), name+" surface")
            require(abs((len(run)-1)*.05-float(end["seconds"]))<.001 and len(run)<=151, name+" time")
            require(0<=run[-1]["kph"]<.55*3.6 and abs(run[-1]["kph"]-float(end["end"]))<.006, name+" stop")
            require(all(r["kph"]>=1.98 for r in run[1:-1]), name+" early crossing")
            for field,key,fn in (("long","long",min),("drain","drain",max),("pool","water",max)):
                require(abs(fn(r[field] for r in trace)-float(end[key]))<.00061, name+" "+field)
            # CSV row at the trigger precedes injection, so use R170 SET at t=0.
            v = [initial] + [r["kph"] for r in run[1:]]
            approx = .05/3.6*(sum(v)-.5*(v[0]+v[-1]))
            dist = float(end["metres"])
            error = abs(approx-dist)
            require(error<.15 and dist>1, name+" distance cross-check")
            stops[slot,mode] = (dist, initial, run[-1]["kph"], error, float(start["x"]), float(start["z"]))
            continue
        res, grid = event("R164 RESULT "), event("R165 DATA ")
        park, trip = event("R164 DOCK time="), event("R161 TRIP ")
        size = int(grid["field"])
        require(res["stageMask"]=="127" and res["splits"]=="7" and
                all(res[k]=="True" for k in ("valid","isolated","park","finished")), name+" result")
        require(len(match("R164 SPLIT "))==7 and {s["stage"] for s in trace}==set(range(7)), name+" stages")
        splits = [float(pairs(s)["time"]) for s in match("R164 SPLIT ")]
        require(abs(sum(splits)-float(res["elapsed"]))<.002, name+" split sum")
        require(size==int(grid["end"]) and grid["parked"]==park["parked"]=="True", name+" dock")
        board = [pairs(s) for s in match("R165 TABLE ")]
        require([int(s["place"]) for s in board]==list(range(1,size+1)), name+" table")
        require(board[int(res["P"])-1]["id"]=="-1", name+" player")
        require(all(not(r["rain"] or r["rainCount"] or r["wet"]) for r in trace
                    if r["stage"]==6 or r["stage"]==5 and r["m"]>=544), name+" cover")
        for key,field in (("checks","checks"),("yields","yields"),("wipes","sweeps"),("sprays","tail"),("ai","aiTail")):
            require(trace[-1][field]==int(data[key]), name+" "+key)
        require(max(s["rain"] for s in trace)==(0,.35,1,1)[mode], name+" rain")
        if mode:
            require(all(int(data[k])>0 for k in ("checks","wipes","sprays","ai")), name+" effects")
        else:
            require(all(int(data[k])==0 for k in ("checks","wipes","sprays","ai")), name+" dry")
        races.append((mode,res,grid,trip,data))
    require(all(stops[i,0][0]<stops[i,1][0]<stops[i,2][0] for i in range(12)), "unexpected stopping order")
    return stops, races, switch

def build(stops, races, switch, samples, logs):
    rows = io.StringIO()
    writer = csv.writer(rows, lineterminator="\n")
    writer.writerow(("车型编号","车型","注入起速_kmh","干地_m","微雨_m","大雨_m","微雨较干地_pct","大雨较干地_pct"))
    distances, gains, body = [], [], []
    for i, car in enumerate(CARS):
        d, l, h = [stops[i,j][0] for j in range(3)]
        ls, hs = (l/d-1)*100, (h/d-1)*100
        distances.append((d,l,h))
        gains.append((ls,hs))
        writer.writerow([i,car,f"{stops[i,0][1]:.4f}",f"{d:.3f}",f"{l:.3f}",f"{h:.3f}",f"{ls:.2f}",f"{hs:.2f}"])
        body.append(f"| {car} | {d:.3f} | {l:.3f} | {h:.3f} | +{ls:.2f}% | +{hs:.2f}% |")
    means = list(map(statistics.mean, zip(*distances)))
    growth = list(map(statistics.mean, zip(*gains)))
    spread = max(math.dist(stops[i,j][-2:],stops[i,k][-2:]) for i in range(12)
                 for j in range(3) for k in range(3))
    ends = [s[2] for s in stops.values()]
    integration = max(s[3] for s in stops.values())
    high = max(range(12),key=lambda i:gains[i][1])
    low = min(range(12),key=lambda i:gains[i][1])
    lines = [
        "# NEW R14.30｜雨天制动与全程竞速测试",
        "",
        f"12 款车的 36 次制动测试中，每款车都是干地距离最短、微雨次之、大雨最长。"
        f"逐车计算相对干地的增幅后取算术平均，微雨增加 **{growth[0]:.2f}%**，大雨增加 **{growth[1]:.2f}%**。"
        "另有 4 场七段比赛全部有效完赛并全员入库。比赛中切换天气的单独测试被标为练习。",
        "",
        "## 80 km/h 制动至低于 2 km/h",
        "",
        "| 车型 | 干地（米） | 微雨（米） | 大雨（米） | 微雨增幅 | 大雨增幅 |",
        "| --- | ---: | ---: | ---: | ---: | ---: |",
        *body,
        f"| **逐车平均** | **{means[0]:.3f}** | **{means[1]:.3f}** | **{means[2]:.3f}** | "
        f"**+{growth[0]:.2f}%** | **+{growth[1]:.2f}%** |",
        "",
        f"812 GTS 大雨时比干地多用 {distances[0][2]-distances[0][0]:.3f} 米。"
        f"本次大雨相对增幅最大的是 {CARS[high]}，最小的是 {CARS[low]}。"
        "每车每档只跑了一次，不能据此确定稳定的车型排名或真实车辆制动能力。",
        "",
        "### 如何测量",
        "",
        "1. 桌面探针沿同一条 routeL 城市路线，标准难度、四车、休闲对抗。"
        "当赛段最近采样点首次达到 16 米时，沿刚体当前速度方向将车速设为 80.0000 km/h，清空油门和转向，踩满脚刹，不拉手刹。"
        "这种速度注入没有同步重置车轮角速度、温度和悬挂状态，结果用于同车三档对照。",
        f"2. 每 50 毫秒模拟时间累加一次刚体位置的三维距离。停止条件包括低于 0.55 m/s（1.98 km/h）、反向运动或超时。"
        f"36 次末速均在 {min(ends):.3f}–{max(ends):.3f} km/h，全部满足低速条件。"
        f"同车三档触发点在水平面最大相差 {spread:.3f} 米。结果保留日志的三位小数，采样精度并未达到毫米级。",
        "3. 距离取 R170 STOP 的 metres，起速取 R170 SET 的 speed。"
        "触发帧的 CSV 在注入前就已写出，复核时以 80 km/h 替换该帧的速度，再用后续逐帧速度做梯形积分。"
        f"两种计算的最大绝对差为 {integration:.3f} 米。这个差值反映两种采样计算的一致性，不能当作真实制动误差。",
        "",
        "## 从城市到终点车库",
        "",
        "玩家车辆均为 812 GTS。场次的参赛车数、难度、对抗强度和浮岛路线有变化，只用于验证各天气下的流程和反馈，不能用完赛时间单独衡量降雨影响。",
        "",
        "| 天气 | 车数 · 难度 · 对抗 | 浮岛 | 玩家名次 | 完赛秒数 | 雨刮计数 | AI 湿地判断 | AI 暂缓进攻 | 入库 |",
        "| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |"
    ]
    for mode,res,grid,trip,data in races:
        size = int(grid["field"])
        level = ("轻松","标准","挑战")[int(res["level"])]
        contact = ("休闲","标准","激烈")[int(pairs(next(v for v in logs[RACES[mode]] if v.startswith("R166 HIT ")))["mode"])]
        lane = {-1:"左",0:"中",1:"右"}[int(trip["lane"])]
        lines.append(f'| {MODES[mode]} | {size} · {level} · {contact} | {lane} | {res["P"]}/{size} | '
                     f'{res["elapsed"]} | {data["wipes"]} | {int(data["checks"]):,} | {data["yields"]} | {grid["end"]}/{size} |')
    heavy = samples[RACES[2]]
    cover = [r for r in heavy if r["stage"]==5 and 490<=r["m"]<=540]
    fade = "、".join(f'{int(r["m"])} 米处 {r["rain"]:.4f}' for r in cover)
    dynamic = samples[RACES[3]]
    tail = next(r for r in dynamic if r["time"]>131 and r["rain"]==0)
    dry = next(r for r in dynamic if r["time"]>tail["time"] and r["wet"]==0)
    clear, last = switch
    peak = max(r["live"] for k in RACES for r in samples[k])
    draws = max(r["draws"] for k in RACES for r in samples[k])
    lines.extend([
        "",
        "每场核对七段累计计时、完赛有效标记、玩家排名、参赛车辆总数和全员停车状态。"
        "AI 湿地判断按每车每次评估累计，暂缓进攻只统计雨况触发的延后超车或退出尾流。"
        "两个计数受参赛车数和驾驶风格影响，不能直接比较 AI 强弱。",
        "",
        f"- **桥头到海底**　大雨场的海底段包含一段露天引道，按该段起点重新计里程。沿途采样的降雨强度分别为 {fade}。"
        "四场在海底段 544 米之后及终章的采样均未记录降雨、湿地或雨丝。",
        f'- **雨停后干燥**　动态场第 {tail["time"]:.2f} 秒降雨读数为零，路面湿度仍有 {tail["wet"]:.4f}，到第 {dry["time"]:.2f} 秒车位湿度首次采样为零。沿途隧道也会降低该值，不能将这段时间等同于露天路面干透所需的时间。',
        f'- **中途切换**　Switch170 在第 136 步将干地切为大雨，第 296 步切回干地。第 {int(clear["tick"])} 步雨丝数量归零，湿度仍有 {clear["wet"]:.4f}，第 {int(last["tick"])} 步降至 {last["wet"]:.4f}。'
        "第 500 步探针确认练习状态并通过检查。该用例直接调用模式接口，未验证实际键盘和手柄输入。",
        f"- **水雾负载**　四场保存样本中的同时存活水雾粒子最高 {int(peak)} 个，降雨与水雾子系统的绘制计数最高 {int(draws)}。"
        "这是脚本记录的局部计数。50 毫秒为模拟捕获间隔，不代表引擎固定物理步长、实时帧率或 VR 头显性能。",
        "",
        "## 复查数据",
        "",
        f"[逐车制动表](Stopping.csv) 可直接用于表格软件。"
        f"[日志摘录](../QA/WeatherRaw/events.txt) 和 [天气采样](../QA/WeatherRaw/weather.csv) "
        f"覆盖 {len(samples)} 次测试、{sum(map(len,samples.values())):,} 条记录。首列为测试名称。"
        "制动测试全程逐步记录，其余测试从第 440 步起每八步抽样，连续事件总数以日志收尾计数为准。",
        "",
        "采样字段中 m 为当前赛段的近似里程，lat、long、drain 为左前轮的侧向倍率、纵向倍率和排水强度，"
        "pool 为车位局部积水，water 为玻璃水膜。详见 [探针摘录](../QA/WeatherRaw/probe.txt)。",
        "",
        "在 QA 目录运行下列命令可脱离游戏和引擎复核原始摘录及两份报告。去掉 --check 会重新生成报告。",
        "",
        "~~~powershell",
        "python -B measures170.py --check",
        "~~~"
    ])
    return {"Stopping.csv":rows.getvalue(), "Weather.md":"\n".join(lines)+"\n"}

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--collect", type=Path, help="Import original logs, CSVs and R162Probe.cs")
    parser.add_argument("--check", action="store_true", help="Verify both saved reports")
    args = parser.parse_args()
    if args.collect:
        collect(args.collect)
    logs, samples = load()
    stops, races, switch = analyse(logs, samples)
    for name, text in build(stops, races, switch, samples, logs).items():
        path = REPORTS / name
        if args.check:
            require(path.read_text(encoding="utf-8")==text, name+" differs from raw evidence")
        else:
            write(path, text)
    print("PASS |", len(stops), "stops,", len(races), "races, 1 switch,", sum(map(len,samples.values())), "samples")
