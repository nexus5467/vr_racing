from pathlib import Path
import sys,subprocess,concurrent.futures,re
here=Path(__file__).resolve().parent
def run(stem):
 cmd=[sys.executable,'-B',str(here/'D3D11.py'),sys.argv[1],stem+'.shader']
 if len(sys.argv)>2:cmd.append(sys.argv[2])
 r=subprocess.run(cmd,capture_output=True)
 log=r.stdout.decode('utf8',errors='replace').replace(chr(0),'').replace(chr(13),'')
 log=re.sub(r'[A-Za-z]:[^\r\n]*?[\\/]NEW_R10[\\/]', 'NEW_R10/', log)
 (here/(stem+'.log')).write_text(log,encoding='utf8')
 print(stem,r.returncode,'X4000=',log.count('warning X4000'),'X3556=',log.count('warning X3556'),flush=True)
 assert r.returncode==0 and len(re.findall(r"^[01] 0 b'\w+' ([1-9]\d+)",log,re.M))==4
with concurrent.futures.ThreadPoolExecutor(4) as t:
 list(t.map(run,['R11Heritage','R11Cabins','R10Dial','R177DialFinish']))
print('PASS 16 D3D11 stages')
