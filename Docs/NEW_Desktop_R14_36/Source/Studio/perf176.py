"""R14.36 paired 1440p checks, run from Screen176* data directory.
Requires Pillow. --old-only reads the baseline and prints it without writes.
"""
import argparse
import csv
import hashlib
import io
import math
from pathlib import Path
import re
from statistics import fmean, pstdev

from PIL import Image

TARGET = (2560, 1440)
VERSIONS = {'Old':'R14.35', 'New':'R14.36'}
WINDOWS = ((460, 830), (880, 1280))
SNAPS = (425, 840)
SAMPLES = (140, 660, 1290)


def require(ok, why):
    if not ok:
        raise ValueError(why)


def summary(values):
    data = sorted(values)
    require(data, 'empty sample set')
    def percentile(q):
        i = (len(data) - 1) * q
        lower = int(i)
        return data[lower] + (data[math.ceil(i)] - data[lower]) * (i - lower)
    return {k: round(v, 6) for k, v in
            zip(('mean', 'p50', 'p95', 'p99', 'max'),
                (fmean(data), percentile(.5), percentile(.95), percentile(.99), data[-1]))}


def read_clock(prefix):
    data = {}
    last = None
    with Path(prefix+'_clock.csv').open(encoding='utf-8-sig', newline='') as f:
        for row in csv.DictReader(f):
            n = int(row['frame'])
            t, ms, gpu = (float(row[k]) for k in ('t0', 'ms', 'gpu_ms'))
            require(n not in data and ms > 0 and math.isfinite(t) and math.isfinite(ms),
                    f'{prefix} frame {n} duplicate/invalid')
            if last and n == last[0]+1:
                require(abs((t-last[1])*1000-ms) < .002, f'{prefix} tick {n} invalid wall time')
            data[n] = (ms, gpu)
            last = n, t
    groups = []
    for lo, hi in WINDOWS:
        keys = list(range(lo, hi+1))
        require(all(n in data for n in keys), f'{prefix} missing frames between {lo} and {hi}')
        groups.append([data[n] for n in keys])
    allrows = groups[0] + groups[1]
    wall = [x for x, _ in allrows]
    gpu = [x for _, x in allrows if math.isfinite(x) and x > 0]
    require(gpu, prefix+' no valid GPU timestamps')
    out = {'frames': len(wall), 'gpu_valid': len(gpu), 'elapsed_s': round(sum(wall)/1000, 7),
           'fps': round(1000 / fmean(wall), 5)}
    for k, v in zip(('a', 'b'), groups):
        out[k+'_frames'] = len(v)
        out[k+'_fps'] = round(1000/fmean(x for x, _ in v), 5)
        g = [x for _, x in v if math.isfinite(x) and x > 0]
        out[k+'_gpu_valid'] = len(g)
        out[k+'_gpu_mean_ms'] = round(fmean(g), 6) if g else ''
    out.update({'loop_'+k+'_ms': v for k, v in summary(wall).items()})
    out.update({'gpu_'+k+'_ms': v for k, v in summary(gpu).items()})
    out['over_16ms67'] = sum(x > 1000/60 for x in wall)
    return out


def snapshot(path, target):
    with Image.open(path) as im:
        require(im.format == 'PNG' and im.size == target, f'{path} got {im.size}, expected {target}')
        im.verify()
    with Image.open(path) as im:
        im.load()
        require(im.mode in ('RGB', 'RGBA'), f'{path} expected RGB(A)')
        # Fixed-position sampling measures picture content without altering the PNG.
        px = im.load()
        luma = []
        for j in range(45):
            for i in range(80):
                r, g, b = px[(2*i+1)*im.width//160, (2*j+1)*im.height//90][:3]
                luma.append(.2126*r + .7152*g + .0722*b)
        require(pstdev(luma) > 2 and 1 < fmean(luma) < 254, f'{path} blank or clipped')
    return {'size': '%dx%d' % target, 'mean': round(fmean(luma), 2),
            'sd': round(pstdev(luma), 2), 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()}


def read_run(which):
    prefix = f'Screen176{which}QHDNightNative'
    path = Path(prefix+'.log')
    if not path.is_file():
        path = path.with_suffix('.txt')
    text = path.read_text('utf-8-sig', errors='replace')
    bench = re.search(r'^R160 BENCH name=(\S+).*?backend=(\S+) gpu=(.+?) cpu=(.+?) vram=\S+ xr=False camera=True vsync=0', text, re.M)
    require(bench and bench[1] == prefix and bench[2]=='Direct3D11', prefix+' missing D3D11 cockpit')
    require('ROUND BENCH done=True D3D11' in text and 'R172 DLSS fallback' not in text,
            prefix+' missing completion or fallback')
    require('R170 DATA slot=0 mode=4' in text, prefix+' unexpected vehicle or weather')
    stamps = {int(n): dict(re.findall(r'(\w+)=(\S+)', line)) for n,line in
              re.findall(r'^R173 CLOCK (\d+) (.+)$',text,re.M)}
    require(all(t in stamps for t in SAMPLES), prefix+' expected three timing markers')
    markers = [stamps[t] for t in SAMPLES]
    size = '%dx%d' % TARGET
    for row in markers:
        require(row['actual']==row['camera']==size and row['cam']=='True' and row['mode']=='0'
                and row['tier']=='3' and row['vsync']=='0' and row['ngx']=='False', f'{prefix}: {row}')
    require(len({x['display'] for x in markers})==1, prefix+' desktop size changed')
    readings = read_clock(prefix)
    data = {'version':VERSIONS[which], 'fps': readings.pop('fps'),
            'gpu_ms':readings.pop('gpu_mean_ms'), 'p99':readings.pop('loop_p99_ms'),
            'name':prefix, 'output':size, 'mode':'Native', 'tier':3, 'ngx': False,
            'desktop':markers[-1]['display'], 'focus':sum(x['active']=='True' for x in markers),
            'gpu':bench[3], 'cpu':bench[4], **readings}
    for t in (660,1290):
        data[f'kph_{t}'] = float(stamps[t]['speed'])
        require(data[f'kph_{t}'] > 0,prefix+' vehicle stopped')
    for t in SNAPS:
        picture = snapshot(Path(f'{prefix}_View{t}.png'),TARGET)
        data.update({f'view{t}_{key}':value for key,value in picture.items()})
    require(data['view425_sha256']!=data['view840_sha256'], prefix+' duplicate screenshot')
    return data


def report(rows):
    base=rows[0]
    require(len({(x['desktop'],x['gpu'],x['cpu']) for x in rows})==1, 'hardware mismatch')
    lines=['# NEW R14.36 · 1440p 原生雨夜对照','',
           f"{base['gpu']}，{base['cpu']}。Windows 64 位，Direct3D 11，812 驾驶位，城市雨夜八车，极致档，2560 × 1440 原生窗口。关闭垂直同步和 DLSS，未锁帧。两版各跑同一路段一次。",'',
           '## 游戏循环与 GPU','',
           '| 版本 | 循环帧数 | GPU 有效帧 | 窗口 FPS | 循环 P50 / ms | 循环 P95 / ms | 循环 P99 / ms | GPU 均值 / ms | GPU P95 / ms | GPU P99 / ms |',
           '|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|']
    for x in rows:
        lines.append('| {version} | {frames} | {gpu_valid} | {fps:.2f} | {loop_p50_ms:.3f} | {loop_p95_ms:.3f} | {p99:.3f} | {gpu_ms:.3f} | {gpu_p95_ms:.3f} | {gpu_p99_ms:.3f} |'.format(**x))
    if len(rows)==2:
        old,new=rows
        def delta(k):return (new[k]/old[k]-1)*100
        lines+=['',f"相对 R14.35，本次 R14.36 窗口 FPS 变化 {delta('fps'):+.2f}%，循环 P99 变化 {delta('p99'):+.2f}%，GPU 平均耗时变化 {delta('gpu_ms'):+.2f}%。FPS 越高越好，耗时越低越好。短程结果包含整个版本的变化，无法单独归因于车漆或座舱材质调整。"]
    lines+=['','## 分段与画面检查','',
            '| 版本 | A 段 FPS | B 段 FPS | 循环最慢 / ms | 前台标记 | 速度 / km/h | 第 425 帧 | 第 840 帧 |',
            '|---|---:|---:|---:|---:|---:|---:|---:|']
    for x in rows:
        lines.append('| {version} | {a_fps:.2f} | {b_fps:.2f} | {loop_max_ms:.3f} | {focus}/3 | {kph_660:.2f} / {kph_1290:.2f} | {view425_size} | {view840_size} |'.format(**x))
    lines+=['','第 140、660、1290 帧核对模式、输出尺寸、相机、活动状态和画质。速度取后两次标记。两张原始 PNG 各检查完整性、尺寸及固定位置 3,600 点的亮度分布，并检查是否重复。GPU176.csv 附有截图校验值。']
    if any(x['focus']<3 for x in rows):
        lines+=['','部分检查标记出现窗口失焦，后台调度可能影响结果。']
    if any(x['gpu_valid']<x['frames'] for x in rows):
        lines+=['','GPU 查询存在缺失，各组仅取有效回读计算 GPU 分位数。']
    if len(rows)==2 and any(abs(rows[0][k]-rows[1][k])>1 for k in ('kph_660','kph_1290')):
        lines+=['','两组车速标记差异超过 1 km/h，行驶轨迹差异可能影响可比性。']
    lines+=['','## 计时口径','',
            '沿用 R14.35 窗口计时方法。A 段取 460–830 帧，共 371 帧。B 段取 880–1280 帧，共 401 帧。固定窗口避开启动、发车前等待、截图和紧随的读回。保留窗口内所有慢帧。按从小到大的样本位置线性插值计算分位数。','',
            'Time.captureDeltaTime 固定为 1/60 秒，使每个循环推进相同的游戏时间。窗口 FPS 取有效循环数除以这些循环对应的实际总秒数，实时时钟为 Time.realtimeSinceStartupAsDouble。字段 p99 指相邻 Update 的实际帧间隔第 99 百分位，单位毫秒。','',
            'GPU 时间使用 32 槽 D3D11 时间戳异步查询，GL.IssuePluginEvent 在 Update 和 WaitForEndOfFrame 各提交一次。只纳入时钟连续、频率有效且为正的回读。字段 gpu_ms 指有效区间平均毫秒数，可能包括 GPU 命令流内的等待，与 CPU 工作有重叠。','',
            f"桌面尺寸为 {base['desktop']}。未取得逐帧显示事件，窗口 FPS 只表示应用渲染循环吞吐量。显示器实际呈现帧率、输入延迟与实体头显未验证。",'',
            '在包含 Screen176OldQHDNightNative 和 Screen176NewQHDNightNative 原始数据的目录执行 python -B perf176.py。每组读取同名前缀的 _clock.csv、_View425.png、_View840.png 和 .log，缺少 .log 时读取脱敏的 .txt。需安装 Pillow。','']
    return '\n'.join(lines)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--old-only', action='store_true')
    args=parser.parse_args()
    baseline=read_run('Old')
    if args.old_only:
        print('R14.35 preflight OK',baseline)
        return
    rows=[baseline,read_run('New')]
    md=report(rows)
    out=io.StringIO(newline='')
    writer=csv.DictWriter(out,fieldnames=list(baseline),lineterminator='\n')
    writer.writeheader()
    writer.writerows(rows)
    Path('GPU176.csv').write_bytes(out.getvalue().encode('utf-8'))
    Path('GPU176.md').write_bytes(md.encode('utf-8'))
    print(md)


if __name__=='__main__':
    main()
