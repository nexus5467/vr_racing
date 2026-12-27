"""R14.32 game panel A/B. Only --collect needs Pillow, NumPy and original sources."""
import argparse,csv,io,re,hashlib
from pathlib import Path
from statistics import mean
HERE=Path(__file__).resolve().parent
RAW=HERE/'UpscaleRaw'
REPORT=HERE.parent/'Reports'
MODES=['Native','DQuality','DBalance','DSpeed']
LABEL=['原生','DLSS 质量','DLSS 均衡','DLSS 性能']
KEYS=['Panel172CheckNight'+m for m in MODES]+['Panel172NightDQualityCycleModes','Panel172NightNative','Panel172NightDQuality']
TICKS=[64,118,132,175,240,320,416,498]
DIMS=[(1920,1080),(1280,720),(1114,626),(960,540)]
def require(ok,msg):
    if not ok:raise ValueError(msg)
def table(rows):
    b=io.StringIO()
    csv.writer(b,lineterminator='\n').writerows(rows)
    return b.getvalue()
def write(file,s):
    file.write_bytes(('\n'.join(z.rstrip() for z in s.splitlines()).rstrip()+'\n').encode())
def collect(root):
    import numpy as np
    from PIL import Image
    RAW.mkdir(exist_ok=True)
    pixels=[['case','tick','width','height','sum_r','sum_g','sum_b','abs_r','abs_g','abs_b','reference','sha256']]
    marks=[['case','tick','stage','m','kph','mode','rain','wet','night','wiper','phase','sweeps']]
    def read(k,j):
        p=root/(k+f'_Frame{j}.png')
        with Image.open(p) as pic:
            image=np.asarray(pic)
        require(image.dtype==np.uint8 and image.shape==(1080,1920,3),p.name)
        return image,p
    for i,k in enumerate(KEYS):
        t=(root/(k+'.log')).read_text('utf8',errors='replace')
        require('ROUND BENCH done=True' in t and not re.search('^FAIL |Exception:|Shader error|^R172 DLSS fallback',t,re.M),k)
        lines=[s for s in t.splitlines() if s.startswith(('R160 BENCH ','R167 CAR ','R165 START ','R172 ORIGINAL ','R172 DLSS ','R172 NGX ','R172 PROOF ','R172 SUMMARY ','ROUND BENCH','=== NVIDIA Nsight'))]
        write(RAW/(k+'.txt'),'\n'.join(lines))
        write(RAW/(k+'.csv'),(root/(k+'_view.csv')).read_text('utf-8-sig'))
        wx={int(r['tick']):r for r in csv.DictReader((root/(k+'_weather.csv')).read_text('utf-8-sig').splitlines())}
        ref=KEYS[5 if i>=5 else 0]
        for j in TICKS[:6 if i>=5 else 8]:
            marks.append([k]+[wx[j][x] for x in marks[0][1:]])
            a,p=read(k,j)
            baseline=read(ref,j)[0] if ref!=k else a
            err=np.abs(a.astype(np.int16)-baseline)
            pixels.append([k,j,1920,1080,*a.sum((0,1)),*err.sum((0,1)),ref,hashlib.sha256(p.read_bytes()).hexdigest()])
    write(RAW/'PixelSums.csv',table(pixels))
    write(RAW/'Weather.csv',table(marks))
def readcsv(file):
    return list(csv.DictReader((RAW/file).read_text('utf8').splitlines()))
def analyse():
    frames={(x['case'],int(x['tick'])):x for x in readcsv('PixelSums.csv')}
    wx={(x['case'],int(x['tick'])):x for x in readcsv('Weather.csv')}
    require(len(frames)==len(wx)==52,'source frame count')
    poses={};means={};runs={};events={};samples={}
    for i,k in enumerate(KEYS):
        t=(RAW/(k+'.txt')).read_text('utf8')
        require(all(s in t for s in ['ROUND BENCH done=True','tier=3 target=3 dimensions=1920x1080 backend=Direct3D11','RTX 4060 Laptop GPU','xr=False camera=True','R167 CAR 0 expected=0','cars=7']),k)
        shots=re.findall(r'R172 PROOF tick=(\d+) camera=(.+?) forward=(.+?) mode=',t)
        poses[k]={int(q[0]):q[1:] for q in shots}
        ticks=TICKS[:6 if i>=5 else 8]
        require(list(poses[k])==ticks,k+' camera series')
        base=KEYS[5 if i>=5 else 0]
        for j in ticks:
            require(poses[k][j]==poses[KEYS[0]][j],k+str(j)+' camera mismatch')
            a=wx[k,j];b=wx[base,j]
            require(a['mode']=='4' and a['stage']=='0' and all(a[f]==b[f] for f in a if f!='case'),k+str(j)+' weather mismatch')
        r=readcsv(k+'.csv')
        if i<5:
            require([int(x['tick']) for x in r]==list(range(4,501)),k+' ticks')
            require(all(x['quality']=='3' and x['outW']=='1920' and x['outH']=='1080' for x in r),k+' dimensions')
            if i==0:reference=r
            require(all(all(a[f]==b[f] for f in ('kph','bodies','high','shops','trim','ridge','visible')) for a,b in zip(r,reference)),k+' replay state')
            z=re.search('R172 SUMMARY .*? samples=(\\d+)',t)
            require(z,k+' summary')
            samples[k]=int(z.group(1))
            ev=[(int(a),int(b),int(c)) for a,b,c in re.findall(r'R172 NGX valid=True mode=(\d+) input=(\d+)x(\d+) output=1920x1080',t)]
            expected=[1,2,3,1] if i==4 else [i] if i else []
            require(ev==[(x,*DIMS[x]) for x in expected],k+' device proof')
            require(('R172 ORIGINAL post=False volume=1' in t),k+' original post')
            states=[]
            for x in r:
                mode,valid=int(x['preset']),int(x['valid'])
                if not states or (mode,valid)!=states[-1][1:]:states.append((int(x['tick']),mode,valid))
                if valid or mode==0:
                    require((int(x['inW']),int(x['inH']))==DIMS[mode] and bool(mode)==bool(valid),k+' active dimensions')
            require([m for _,m,v in states if v]==expected,k+' mode transitions')
            if i==4:require((267,0,0) in states,k+' native reset')
            for j in ticks:
                x=r[j-4];m=int(x['preset'])
                require((m==0 or x['valid']=='1') and (m==i or i==4),k+' shot was not confirmed')
            runs[k]=sum(int(x['valid']) for x in r)
            events[k]=states
        values=[]
        for j in ticks:
            f=frames[k,j];b=frames[base,j]
            require(f['reference']==base and f['width']=='1920' and f['height']=='1080' and len(f['sha256'])==64,k+' pixel dimensions')
            channels=[(int(f['sum_'+c])-int(b['sum_'+c]))/(1920*1080) for c in 'rgb']
            mae=sum(int(f['abs_'+c]) for c in 'rgb')/(1920*1080*3)
            values.append([*channels,mae,channels[2]-(channels[0]+channels[1])/2])
        means[k]=values
    return means,runs,events,samples
def report(means,runs,events,samples):
    rows=[['case','preset','in_w','in_h','out_w','out_h','input_pixel_pct','frames','confirmed_rows','valid_polls','mean_delta_r','mean_delta_g','mean_delta_b','mean_blue_bias','mae_rgb']]
    md=['# NEW R14.32 · 原生与 NVIDIA DLSS 超分图像复验','',
    '桌面 Windows，Direct3D 11，RTX 4060 Laptop GPU，812 驾驶位，极致档，城市雨夜八车。原生和三个 DLSS 档位都输出 1920 × 1080。每档运行一次，留取 8 帧。该测试验证设备执行状态、取景和画面码值，没有测量 DLSS 帧率收益。','',
    '## 设备与图像','',
    '| 模式 | 内部输入尺寸 | 原生像素占比 | NGX 有效轮询 | 平均 ΔR | 平均 ΔG | 平均 ΔB | 蓝偏差 | RGB 平均绝对误差 |',
    '|---|---:|---:|---:|---:|---:|---:|---:|---:|']
    def stats(k,n=8):
        return [mean(x[i] for x in means[k][:n]) for i in range(5)]
    for i,k in enumerate(KEYS[:4]):
        w,h=DIMS[i];pct=w*h/(1920*1080)*100
        r,g,b,mae,blue=stats(k)
        vals=[f'{v:.4f}' for v in (r,g,b,blue,mae)]
        rows.append([k,MODES[i],w,h,1920,1080,f'{pct:.3f}',8,runs[k],samples[k],*vals])
        md.append(f'| {LABEL[i]} | {w} × {h} | {pct:.2f}% | {samples[k]} | '+ ' | '.join(vals)+' |')
    former=stats(KEYS[6],6)
    after=stats(KEYS[1],6)
    mx=max(abs(val[-1]) for k in KEYS[1:4] for val in means[k])
    md.extend(['',
    'NGX 记录来自主摄像机渲染回调中的 NVIDIA 调试视图。程序核对 validFeature、档位、输出尺寸以及执行子区域或初始化输入尺寸。原生档不创建 DLSS 特性，原生行的 0 次符合预期。工具同时记录的 Nsight Aftermath 崩溃处理器初始化提示与 NGX 查询分别处理。',
    '',
    '三个 DLSS 档均从第 12 步下发请求。首次确认步依次为 '+ ' / '.join(str(next(j for j,m,v in events[k] if v)) for k in KEYS[1:4])+'，497 条记录中分别有 '+ ' / '.join(str(runs[k]) for k in KEYS[1:4])+' 条保持已确认状态。状态在两次设备轮询之间保持，不能将每条记录都当成独立设备确认。',
    '',
    '同进程切档记录依次为 '+ ' → '.join(f'{LABEL[m]}（第 {j} 步）' for j,m,v in events[KEYS[4]] if v or m==0)+'。只在确认后的采样点比较图像。切回原生时已恢复 1920 × 1080 的输入尺寸和原生状态。此处用测试脚本调用设置接口。',
    '',
    '## 取景与颜色','',
    '固定采样步 '+ '、'.join(map(str,TICKS))+'。四档和另一次切档测试的相机位置、前向向量按日志四位小数逐项匹配。留图步的速度、天气、积水与雨刮相位一致。镜面与车漆局部环境的更新计数存在差异，图像差值也包含时序采样和这些更新的影响。',
    '',
    '取游戏渲染目标读回的整帧 PNG，统计 8 位 RGB 码值，范围为 0 至 255。Δ 表示测试档的通道均值减去同一步原生值。蓝偏差为 ΔB − (ΔR + ΔG) / 2，正值表示相对偏蓝。误差为对齐像素上 RGB 通道绝对差的均值。此处不线性化，不将其解释成物理亮度、色差标准或画质排名。',
    '',
    f'首轮质量档开启后处理时出现明显蓝偏。后续在原相机关闭后处理的条件下，超分通路排除了原先未参与的场景调色卷。取两轮都保留的前 6 个步号，各自对照同轮原生图，蓝偏差均值从 {former[4]:+.3f} 降至 {after[4]:+.3f}，RGB 平均绝对误差从 {former[3]:.3f} 变为 {after[3]:.3f}。本轮三档 24 帧的单帧绝对蓝偏差最大为 {mx:.3f}。大范围蓝偏已基本消退，不能据此排除局部色差、细线闪烁和运动重影。首轮与本轮有些雨刮时刻不同，仅比较各自相对同期原生的偏差。',
    '',
    '输入像素占比仅为矩形尺寸之比。输出分辨率、镜面更新、历史帧、合成等仍有成本。本轮未验证帧生成、光线重建、其他 GPU、头显或其他分辨率下的表现。','',
    '## 复验','',
    '在评审目录的 QA 文件夹运行 python -B compare172.py --check。脚本只用 Python 标准库，从 UpscaleRaw 的视图记录、日志摘录、天气采样及 PNG 逐通道总和、绝对差总和重建表格和本报告。原 PNG 的 SHA-256 留在 PixelSums.csv。压缩后的展示图不能用于复算这些像素统计。若保留完整的测试程序输出和原 PNG，使用 python -B compare172.py --collect 原始记录目录 可重新采集，需要 NumPy 与 Pillow。'])
    return {'Upscale.csv':table(rows),'SuperResolution.md':'\n'.join(md)+'\n'}
if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--collect',type=Path)
    parser.add_argument('--check',action='store_true')
    args=parser.parse_args()
    if args.collect:collect(args.collect)
    for name,data in report(*analyse()).items():
        p=REPORT/name
        if args.check:require(p.read_text(encoding='utf8')==data,name+' mismatch')
        else:write(p,data)
    print('PASS | 4 desktop presets, 8 matched poses, one preset cycle, paired 6-frame baseline, 52 PNG summaries')
