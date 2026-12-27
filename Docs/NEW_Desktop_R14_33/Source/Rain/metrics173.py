"""R14.33 desktop timings. Run in the directory containing Screen173*.
Requires Pillow. --check-one validates only the preflight and never writes files.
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

SIZES = {'QHD': (2560, 1440), 'UHD': (3840, 2160)}
MODES = {'Native': '原生', 'DQuality': 'DLSS 质量',
         'DBalance': 'DLSS 均衡', 'DSpeed': 'DLSS 性能'}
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


def read_run(size, mode, preflight=False):
    prefix = 'Screen173'+('Check' if preflight else '')+size+'Night'+mode
    text = Path(prefix+'.log').read_text('utf-8-sig', errors='replace')
    bench = re.search(r'^R160 BENCH name=(\S+).*?backend=(\S+) gpu=(.+?) cpu=(.+?) vram=\S+ xr=False camera=True vsync=0',text,re.M)
    require(bench and bench[1] == prefix and bench[2] == 'Direct3D11',prefix+' missing desktop benchmark')
    require('ROUND BENCH done=True D3D11' in text and 'R172 DLSS fallback' not in text,
            prefix+' missing completion or DLSS fallback')
    require('R170 DATA slot=0 mode=4' in text,prefix+' unexpected car or weather')
    stamps = {int(n): dict(re.findall(r'(\w+)=(\S+)', line)) for n,line in
              re.findall(r'^R173 CLOCK (\d+) (.+)$',text,re.M)}
    require(all(t in stamps for t in SAMPLES),prefix+' missing clock marker')
    markers = [stamps[t] for t in SAMPLES]
    actual = '%dx%d' % SIZES[size]
    code = list(MODES).index(mode)
    for item in markers:
        require(item['actual'] == item['camera'] == actual and item['cam'] == 'True' and
                int(item['mode']) == code and item['tier'] == '3' and item['vsync'] == '0',
                f'{prefix} mismatch {item}')
    last = markers[-1]
    require(len({x['display'] for x in markers}) == 1,prefix+' changing desktop size')
    if code:
        source = last['in']
        require(all(x['ngx']=='True' and x['in']==source and x['out']==actual for x in markers),
                prefix+' NGX or dimensions not stable')
        require(int(last['samples'])>0 and
                f'R172 NGX valid=True mode={code} input={source} output={actual} ' in text,
                prefix+' NGX missing execution')
        require(all(0<i<t for i,t in zip(map(int,source.split('x')),SIZES[size])),prefix+' invalid input')
    else:
        # Native mode can cache the original startup geometry before SetWindowPos.
        # Use the measured camera dimensions and both PNGs after the window settles.
        source = actual
        require(all(x['ngx']=='False' for x in markers),prefix+' native still using DLSS')
    stats = dict(name=prefix, resolution=size, mode=mode, input=source, output=actual,
                 ngx=last['ngx'], ngx_samples=int(last['samples']), desktop=last['display'],
                 focus=sum(x['active']=='True' for x in markers), gpu=bench[3], cpu=bench[4])
    for n in (660,1290):
        stats[f'kph_{n}'] = float(stamps[n]['speed'])
        require(stats[f'kph_{n}']>0,prefix+' stopped')
    stats.update(read_clock(prefix))
    for tick in SNAPS:
        sample = snapshot(Path(f'{prefix}_View{tick}.png'),SIZES[size])
        stats.update({f'view{tick}_'+k:v for k,v in sample.items()})
    require(stats['view425_sha256']!=stats['view840_sha256'],prefix+' duplicated frames')
    return stats


def table(rows, heading, keys):
    text = ['| '+' | '.join(heading)+' |','|'+'|'.join(['---']*len(heading))+'|']
    for row in rows:
        vals = []
        for k in keys:
            v=k(row) if callable(k) else row[k]
            vals.append(str(v))
        text.append('| '+' | '.join(vals)+' |')
    return text


def report(rows):
    base = rows[0]
    require(len({(r['gpu'],r['cpu'],r['desktop']) for r in rows})==1,'hardware changed')
    m = lambda key,dp=3: lambda row: f'{row[key]:.{dp}f}'
    label = lambda r: ('1440p' if r['resolution']=='QHD' else '4K')+' '+MODES[r['mode']]
    lines = ['# NEW R14.33 · 1440p 与 4K 窗口渲染实测','',
             f"{base['gpu']}，{base['cpu']}。Windows 64 位，Direct3D 11，极致档，关闭垂直同步，不锁帧。812 驾驶位，城市雨夜，八车发车。每种组合一次，结果适用于本次测试路段。",'',
             '## 游戏循环与 GPU','']
    lines += table(rows, ['输出与模式','输入尺寸','有效帧','GPU 有效','窗口 FPS','较原生','循环 P95 / ms','循环 P99 / ms','GPU 平均 / ms','GPU P95 / ms'],
                   [label,'input','frames','gpu_valid',m('fps',2),
                    lambda r: '基准' if r['mode']=='Native' else f"{r['vs_native_pct']:+.1f}%",
                    m('loop_p95_ms'),m('loop_p99_ms'),m('gpu_mean_ms'),m('gpu_p95_ms')])
    lines += ['', '窗口 FPS 取有效帧总数除以对应的实际经过秒数。GPU 时间来自 D3D11 时间戳，开始与结束事件分别在 Update 和 WaitForEndOfFrame 提交。32 槽异步轮询，未就绪、时钟不连续和非正间隔不计入 GPU 列，游戏循环样本保留。GPU 区间含该段命令流可能的等待，与主线程工作重叠，不能与循环时间相加。','',
              'Time.captureDeltaTime 固定为 1/60 秒，各次回放的游戏时间步长一致。循环耗时使用 Time.realtimeSinceStartupAsDouble 的实时时钟测量。每帧耗时列取本次 Update 相对上次 Update 的间隔，GPU 列按本次事件编号。分位数使用按序样本的线性插值。','',
              f"桌面尺寸为 {base['desktop']}，本机面板标称 240 Hz。4K 由较大窗口实际渲染，并核对相机与两张输出图，超出桌面区域可能被裁剪。PresentMon 未获得 ETW 数据，无法报告物理屏幕最终显示的独立帧数、输入延迟或头显表现。",'',
              '## 两段取样与长帧','',
              'A 为第 460–830 帧，共 371 帧。B 为第 880–1280 帧，共 401 帧。剔除预热和起跑，并避开第 425、840 帧截图与紧随的读回，不再按运行快慢删帧。前台检查取 140、660、1290 三个标记，车速取后两个标记。','']
    lines += table(rows, ['输出与模式','A / FPS','B / FPS','循环 P50 / ms','循环最慢 / ms','GPU P50 / ms','GPU P99 / ms','前台标记','车速 / km/h'],
                   [label,m('a_fps',2),m('b_fps',2),m('loop_p50_ms'),m('loop_max_ms'),m('gpu_p50_ms'),
                    m('gpu_p99_ms'),lambda r:f"{r['focus']}/3",lambda r:f"{r['kph_660']:.2f} / {r['kph_1290']:.2f}"])
    lines+=['','## 相机和图像核对','',
            '原生使用稳定后的相机输出尺寸。DLSS 各档核对三次模式回读、输入输出尺寸及 NVIDIA NGX 有效执行记录。两张 PNG 分别校验文件完整性、实际尺寸，并在固定位置采样 3,600 个像素，检查亮度分布和图像重复。CSV 附有完整 SHA-256 和分段统计。','']
    lines += table(rows,['输出与模式','相机','425 PNG','840 PNG','NGX 回读次数','截图平均亮度 / 255'],
                   [label,'output','view425_size','view840_size',lambda r:r['ngx_samples'] if r['mode']!='Native' else '—',
                    lambda r:f"{r['view425_mean']:.2f} / {r['view840_mean']:.2f}"])
    if any(r['focus']<3 for r in rows):
        lines+=['','部分前台检查标记显示窗口未获得焦点，系统调度可能影响对照。']
    if any(r['gpu_valid']<r['frames'] for r in rows):
        lines+=['','部分 GPU 查询无有效回读。各组分母见上表。']
    lines+=['','复验时在包含各次同名前缀的 .log、_clock.csv、_View425.png 与 _View840.png 的目录运行 python -B metrics173.py。需要 Pillow。','']
    return '\n'.join(lines)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check-one',action='store_true')
    args=parser.parse_args()
    if args.check_one:
        row=read_run('UHD','DQuality',True)
        print('PREFLIGHT ONLY',row)
        return
    rows=[]
    for size in SIZES:
        original=None
        for mode in MODES:
            r=read_run(size,mode)
            if mode=='Native':
                original=r['fps']
            r['vs_native_pct']=round(100*(r['fps']/original-1),5)
            rows.append(r)
    md=report(rows)
    out=io.StringIO(newline='')
    writer=csv.DictWriter(out,fieldnames=list(rows[0]),lineterminator='\n')
    writer.writeheader()
    writer.writerows(rows)
    Path('GPU173.csv').write_bytes(out.getvalue().encode('utf-8'))
    Path('GPU173.md').write_bytes(md.encode('utf-8'))
    print(md)


if __name__=='__main__':
    main()
