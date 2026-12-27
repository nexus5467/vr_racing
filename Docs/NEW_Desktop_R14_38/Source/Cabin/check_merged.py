from pathlib import Path
import re, sys, subprocess
here=Path(__file__).resolve().parent
total=0
for stem in ('R11Cabins','R10Dial','R11Heritage','R12Finish','R177DialFinish','R147Finish'):
    cmd=[sys.executable,'-B',str(here/'D3D11.py'),sys.argv[1],stem+'.shader']
    proc=subprocess.run(cmd,capture_output=True)
    data=proc.stdout.decode('utf8',errors='replace').replace('\0','')
    (here/(stem+'.merged.log')).write_text(data,encoding='utf-8')
    if proc.returncode:
        print(data,proc.stderr);sys.exit(1)
    rows=re.findall(r"^[01] [012] b'\w+' (\d+)",data,re.M)
    count=12 if stem=='R147Finish' else 4
    assert len(rows)==count and min(map(int,rows))>0
    warnings=lambda text:sorted(re.findall('warning (X[0-9]+: [^\n\r\x00]+)',text))
    expected=here/(stem+'.baseline.log')
    old=warnings(expected.read_text(encoding='utf-8-sig')) if expected.exists() else []
    actual=warnings(data)
    print(stem,count,'stages',len(actual),'warnings. Match R14.37 or warning-free:',old==actual,flush=True)
    assert actual==old
    total+=count
print('PASS',total,'D3D11 stages, stereo instancing on/off')
