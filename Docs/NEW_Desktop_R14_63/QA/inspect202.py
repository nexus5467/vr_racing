"""Inspect R14.62 binary packets without importing game assemblies.

python -B inspect202.py <path/to/race202.bin> [more .bin paths] > Tape202.csv
Accepts R14QA directories containing synthetic Profile_* subfolders as well.
Columns avoid private paths, slot names, history IDs and checkpoint stamps.
"""
import argparse
import csv
import hashlib
import math
from pathlib import Path
import re
import struct
import sys

header = struct.Struct('<10i2fq')
pose = struct.Struct('<8fB')
mark = struct.Struct('<fB')
labels = ['starts','passes','drifts','flights','impacts','finishes','cuts','timeouts','resumes']
cols = ['test','type','bytes','field','mode','weather','course','kind','laps','frames','seconds',
        'offset','step','marks',*labels,'slots','samples','stageMasks','firstMetres','lastMetres',
        'cutEdges','maxStep','sha256','version','maxKmh','rpmFractionMin','rpmFractionMax','gearChanges','gears']


def require(ok, text):
    if not ok:
        raise ValueError(text)


def inspect(path, label='record'):
    with path.open('rb') as f:
        raw = f.read(8*1024*1024+1)
    require(88 <= len(raw) <= 8*1024*1024, 'packet length')
    buf = memoryview(raw)
    require(hashlib.sha256(buf[32:]).digest()==buf[:32], 'digest')
    magic,version,n,mode,weather,course,kind,laps,frames,count,step,offset,ticket=header.unpack_from(buf,32)
    require(magic==0x52543232 and version in (1,2), 'header')
    require(n in (1,4,6,8) and mode in range(4) and weather in range(5), 'field')
    require(-2 <= course <= 6 and kind in range(5) and laps in (2,3), 'route')
    require(2 <= frames <= 30720 and 1 <= count <= 96 and .049999 <= step <= 512, 'duration')
    require(0 <= offset < 1_000_000 and ticket >= 0, 'resume')
    require(len(raw)==88+4*n+mark.size*count+(4*version+n*pose.size)*frames, 'strides')
    slots=struct.unpack_from('<'+str(n)+'i',buf,88)
    require(slots[0] in range(12) and slots[1:]==(0,1,5,1,5,9,10)[:n-1], 'grid order')
    idx=88+4*n
    markers=[0]*len(labels)
    previous=0
    for j in range(count):
        t,code=mark.unpack_from(buf,idx)
        idx+=mark.size
        require(code<len(labels) and previous<=t,'marker order')
        markers[code]+=1
        previous=t
    last_marker=previous
    last_time=0
    samples=[0]*n
    masks=[0]*n
    first=[None]*n
    last=[None]*n
    previous=[None]*n
    jumps=0
    max_delta=0.
    max_kmh,lo_rev,hi_rev,changes=0.,1.,0.,0
    gears=set()
    previous_gear=None
    for frame in range(frames):
        t,=struct.unpack_from('<f',buf,idx)
        idx+=4
        if version==2:
            word,=struct.unpack_from('<I',buf,idx)
            idx+=4
            kmh=(word&16383)/16
            frac=((word>>14)&8191)/8191
            gear=(word>>27)-1
            require(0<=kmh<1024 and 0<=frac<=1 and -1<=gear<=30, 'telemetry')
            max_kmh=max(max_kmh,kmh)
            lo_rev=min(lo_rev,frac)
            hi_rev=max(hi_rev,frac)
            if previous_gear is not None and previous_gear!=gear:
                changes+=1
            gears.add(gear)
            previous_gear=gear
        require((t==0 if frame==0 else last_time<t<1_000_000),'sample order')
        last_time=t
        for k in range(n):
            x,y,z,qx,qy,qz,qw,m,flags=pose.unpack_from(buf,idx)
            idx+=pose.size
            if flags==255:
                require(k!=0,'missing driver')
                previous[k]=None
                continue
            require((flags&127)<=6 and -250 <= m <= 24000,'station')
            require(x*x+y*y+z*z<=1e10 and .98<qx*qx+qy*qy+qz*qz+qw*qw<1.02,'pose')
            samples[k]+=1
            masks[k]|=1<<(flags&7)
            if first[k] is None:
                first[k]=m
            last[k]=m
            if previous[k] is not None:
                old_pos,old_stage,old_m=previous[k]
                dist=math.dist((x,y,z),old_pos)
                if flags!=old_stage or dist>=35 or abs(old_m-m)>=50:
                    jumps+=1
                else:
                    max_delta=max(max_delta,dist)
            previous[k]=((x,y,z),flags&7,m)
    require(last_time>=last_marker and all(samples) and idx==len(raw),'incomplete grid')
    elapsed=round(last_time,3)
    fields=lambda values:' '.join(map(str,values))
    metres=lambda values:' '.join(f'{v:.2f}' for v in values)
    row=[label,'checkpoint' if ticket else 'finish',len(raw),n,mode,weather,course,kind,laps,
         frames,elapsed,round(offset,3),round(step,4),count,*markers,fields(slots),fields(samples),
         fields(masks),metres(first),metres(last),jumps,round(max_delta,3),hashlib.sha256(buf).hexdigest()]
    row.append(version)
    row.extend([round(max_kmh,3),round(lo_rev,5),round(hi_rev,5),changes,fields(sorted(gears))] if version==2 else ['']*5)
    return dict(zip(cols,row,strict=True))


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('packets',nargs='+',type=Path)
    args=parser.parse_args()
    writer=csv.DictWriter(sys.stdout,fieldnames=cols,lineterminator='\n')
    writer.writeheader()
    seen=0
    for src in args.packets:
        paths=[src] if not src.is_dir() else sorted(src.glob('Profile_*/*202.bin'))
        for p in paths:
            if src.is_dir() and p.name not in ('race202.bin','pending202.bin'):
                continue
            label=re.fullmatch('Profile_([A-Za-z0-9_]{1,80})',p.parent.name)
            writer.writerow(inspect(p,label[1] if label else 'record'))
            seen+=1
    require(seen>0,'no replay files')


if __name__=='__main__':
    main()
