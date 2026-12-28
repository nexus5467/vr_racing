"""NEW R14.42. python -B compare182.py <qa> <doc>
Read Screen182Visual*QHDNightNative Clock173 captures and write Cross182.{md,json,csv}.
No dependencies outside the Python standard library. Inputs are read only.
"""
import csv
import gzip
import json
import math
from pathlib import Path
import re
import statistics as st
import sys

ORDER = 'ABBABAAB'
FRAMES = list(range(460, 831)) + list(range(880, 1281))
TICKS = [140, 660, 1290]
TITLES = {'Old': 'R14.41', 'New': 'R14.42'}
TAGS = {'front': '前台', 'back': '后台', 'mixed': '混合'}
METRICS = [('应用循环 FPS', 'fps', 2), ('GPU 毫秒', 'gpu', 3),
           ('P99 毫秒', 'p99', 3), ('峰值毫秒', 'peak', 3)]


def check(ok, message):
    if not ok:
        raise ValueError(message)


def source(folder, name, suffixes):
    for suffix in suffixes:
        p = folder / (name + suffix)
        if p.is_file():
            return p
    raise FileNotFoundError(folder / (name + suffixes[0]))


def flags(line):
    return dict(re.findall(r'(\w+)=(\S+)', line))


def signature(lines, name):
    def one(prefix):
        items = [s for s in lines if s.startswith(prefix)]
        check(len(items) == 1, name + ' missing or duplicate ' + prefix)
        return items[0]

    check(not any('Exception:' in s or 'Shader error' in s for s in lines),
          name + ' runtime or shader error')
    check(one('ROUND BENCH ').startswith('ROUND BENCH done=True D3D11'), name + ' incomplete')
    line = one('R160 BENCH ')
    bench = flags(line)
    expected = dict(name=name, tier='3', dimensions='2560x1440', backend='Direct3D11',
                    xr='False', camera='True', vsync='0')
    check(expected.items() <= bench.items(), line)
    hardware = re.search(r'backend=(.*?) gpu=(.*?) cpu=(.*?) vram=', line)
    check(hardware, name + ' missing hardware metadata')
    ticks = [s for s in lines if s.startswith('R173 CLOCK ')]
    check([int(s.split()[2]) for s in ticks] == TICKS, name + ' missing focus checks')
    expected = dict(mode='0', ngx='False', tier='3', vsync='0', actual='2560x1440',
                    camera='2560x1440', cam='True', out='2560x1440')
    expected['in'] = '2560x1440'
    focus = []
    for text in ticks:
        f = flags(text)
        check(expected.items() <= f.items() and f.get('active') in ('True', 'False'), text)
        focus.append('1' if f['active'] == 'True' else '0')
    surveys=[flags(s) for s in lines if s.startswith("R179 surveys ")]
    check(len(surveys)==3 and all(int(r["mirror"])>0 and int(r["local"])>0 and int(r["width"])>0 for r in surveys),name+" missing rain reflections")
    # Stripped replay logs can omit the drive telemetry. If retained,
    # reject a mismatched grid, viewpoint or instrumented screen run.
    for line in lines:
        if line.startswith('R174 TIER drive '):
            r = flags(line)
            check(r['slot'] == '0' and r['cabin'] == 'True' and
                  sum(int(r[k]) for k in ('near', 'mid', 'far')) == 7, line)
        check(not line.startswith('R181 targets '), name + ' segmented capture')
    return hardware.groups(), ''.join(focus)


def read_run(folder, number, version):
    stem = f'Screen182Visual{number}{version}QHDNightNative'
    log = source(folder, stem, ('.log', '.txt'))
    hw, marks = signature(log.read_text('utf-8-sig', errors='replace').splitlines(), stem)
    file = source(folder, stem + '_clock', ('.csv', '.csv.gz'))
    op = gzip.open if file.suffix == '.gz' else open
    ids, ms, gpu = [], [], []
    with op(file, 'rt', encoding='utf-8-sig', newline='') as stream:
        for r in csv.DictReader(stream):
            j = int(r['frame'])
            if not (460 <= j <= 830 or 880 <= j <= 1280):
                continue
            ids.append(j)
            t, g = float(r['ms']), float(r['gpu_ms'])
            check(t > 0 and math.isfinite(t) and math.isfinite(g), stem + ' bad sample ' + str(j))
            ms.append(t)
            if g > 0:
                gpu.append(g)
    check(ids == FRAMES, stem + ' clock windows incomplete, duplicated or unsorted')
    check(len(gpu) > 740, stem + ' fewer than 741 valid GPU timings')
    ordered = sorted(ms)
    q = .99 * (len(ordered) - 1)
    j = int(q)
    p99 = ordered[j] + (q - j) * (ordered[j+1] - ordered[j])
    return hw, dict(index=number, version=version, focus=marks.count('1'), frames=len(ms),
                    gpu_n=len(gpu), fps=1000/st.mean(ms), gpu=st.mean(gpu), p99=p99,
                    peak=max(ms), over11=sum(t > 11.11 for t in ms), pair=(number+1)//2,
                    checks=marks, over16=sum(t > 16 for t in ms))


def collect(folder):
    hardware, rows = set(), []
    for i, code in enumerate(ORDER, 1):
        hw, row = read_run(folder, i, 'Old' if code == 'A' else 'New')
        hardware.add(hw)
        rows.append(row)
    check(len(hardware) == 1, 'Hardware differs between runs')
    return hardware.pop(), rows


def render(hw, rows):
    groups = {k: [] for k in TAGS}
    for i in range(0, len(rows), 2):
        p = rows[i:i+2]
        check({r['version'] for r in p} == {'Old', 'New'}, 'Missing version in pair')
        group = ('front' if all(r['focus'] == 3 for r in p) else
                 'back' if all(r['focus'] == 0 for r in p) else 'mixed')
        groups[group].append({r['version']: r for r in p})
        for r in p:
            r['group'] = group
    nf, nb, nm = [len(groups[k]) for k in ('front', 'back', 'mixed')]
    old, new = TITLES['Old'], TITLES['New']
    note = (f'每轮 772 帧，完整前台 {nf} 对，完整后台 {nb} 对，混合 {nm} 对。'
            '前后台分别取各版本场次中位数。混合组仅列原始值。')
    if not nf:
        note += '没有满足前台要求的配对，无法判断前台表现。'
    table = dict(title='交替复测 · 城市雨夜八车', note=note, columns=['项目', old, new], rows=[])
    text = ['# NEW R14.42 · 城市雨夜八车交替复测', '',
            f'{hw[2]}，{hw[1]}，{hw[0]}。桌面驾驶位，2560 × 1440 原生极致档，关闭垂直同步。'
            '有效八场依次为旧、新、新、旧、新、旧、旧、新。相邻两场为一对，各版四次。隐藏窗口的首批测试未激活后视镜与积水渲染，已整批剔除。',
            '', '## 全部配对与焦点记录', '',
            '检查点依次为第 140、660、1290 帧。1 代表检查时在前台，0 代表检查时在后台。'
            '三次检查无法证明整场始终保持相同焦点。', '',
            '| 对 | 场 | 版本 | 焦点 | 归类 | FPS | GPU 有效帧 | GPU 毫秒 | P99 毫秒 | 峰值毫秒 | 超 11.11 毫秒 | 超 16 毫秒 |',
            '|---:|---:|---|---|---|---:|---:|---:|---:|---:|---:|---:|']
    for r in rows:
        text.append(('| {pair} | {index} | {name} | {checks} | {tag} | {fps:.2f} | {gpu_n} | '
                     '{gpu:.3f} | {p99:.3f} | {peak:.3f} | {over11} | {over16} |').format(
                         **r, name=TITLES[r['version']], tag=TAGS[r['group']]))
    text.extend(['', note, '',
                 '每场使用第 460–830 帧及第 880–1280 帧，均含端点。应用循环 FPS 为 1000 除以平均帧间隔毫秒数，'
                 'P99 按排序后 99% 位置线性插值。GPU 平均耗时只使用有限的正值，每场至少 741 个。'
                 '下表的相对变化为新版场次中位数除以旧版场次中位数后减一，另列每对差值的中位数和改善对数。FPS 较高或耗时较低记为改善，持平另计。'])
    for code in ('front', 'back'):
        pairs = groups[code]
        if not pairs and code == 'back':
            continue
        prefix = TAGS[code]
        ordered = '、'.join(str(p['Old']['pair']) for p in pairs)
        text.extend(['', f'## {prefix}完整配对', ''])
        if not pairs:
            text.append('两场都通过三次前台检查的配对为零。')
            table['rows'].append(['前台有效场次', '0', '0'])
            continue
        text.append(f'纳入第 {ordered} 对。' + ('后台结果只用于排查焦点影响。' if code == 'back' else ''))
        text.extend(['', f'| 指标 | {old} | {new} | 相对变化 | 配对差中位数 | 改善 | 持平 |',
                     '|---|---:|---:|---:|---:|---:|---:|'])
        for label, key, digits in METRICS:
            a, b = [[p[v][key] for p in pairs] for v in ('Old', 'New')]
            x, y = st.median(a), st.median(b)
            ds = [newer - prior for prior, newer in zip(a, b)]
            better = sum(delta > 0 if key == 'fps' else delta < 0 for delta in ds)
            equal = ds.count(0)
            left, right = f'{x:.{digits}f}', f'{y:.{digits}f}'
            text.append(f'| {label} | {left} | {right} | {y/x-1:+.2%} | {st.median(ds):+.{digits}f} | '
                        f'{better}/{len(pairs)} | {equal}/{len(pairs)} |')
            table['rows'].append([prefix + ' ' + label, left, right])
    text.extend(['', '计时包含机器负载、频率和温度的变化。配对样本少，无法由此隔离单个效果的成本，'
                 '也无法推断屏幕实际呈现帧率或实体头显的持续表现。'])
    return '\n'.join(text) + '\n', table


def build(qa, doc):
    hw, rows = collect(qa)
    markdown, table = render(hw, rows)
    rep = doc / 'Reports'
    rep.mkdir(parents=True, exist_ok=True)
    (rep / 'Cross182.md').write_bytes(markdown.encode('utf8'))
    (rep / 'Cross182.json').write_bytes((json.dumps(table, ensure_ascii=False, indent=2) + '\n').encode('utf8'))
    with (rep / 'Cross182.csv').open('w', encoding='utf8', newline='') as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]), lineterminator='\n')
        writer.writeheader()
        writer.writerows(rows)
    print(markdown)


if __name__ == '__main__':
    if len(sys.argv) != 3:
        raise SystemExit('python -B compare182.py <qa> <doc>')
    if hasattr(sys.stdout, 'reconfigure'):
        sys.stdout.reconfigure(encoding='utf8')
    build(*map(Path, sys.argv[1:3]))
