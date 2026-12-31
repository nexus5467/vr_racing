"""Run with Python 3.11+ outside the engine. Verifies the actual review files."""
import csv, hashlib, json, math, re
from pathlib import Path
d=Path(__file__).resolve().parent.parent
r=d/'Reports'
def text(p):return p.read_text(encoding='utf-8-sig')
def table(n):return list(csv.DictReader(text(r/n).splitlines()))
def obj(n):return json.loads(text(r/n))
assert (d/'Review.html').is_file()
assert len(text(r/'changes203.txt').splitlines())==22
assert len((d/'Installer/VRSetup.iss').read_bytes())>2000
for k in ['Install203','Fixture203']:
 u=obj(k+'.json')
 assert u['status']=='PASS' and u['perUserWindowsUninstallEntry'] and u['registrationRemoved']
 assert u['preservedSyntheticFiles']==4 and u['modifiedPackageFilePreserved'] and u['foreignFolderUntouched']
 assert u['chinesePathWithSpace'] and u['payloadHashesMatchedTwice']
 assert all(u['exitCodes'][m]==0 for m in ('install','repair','uninstall'))
 if u['fixture']:assert u['exitCodes']['upgrade']==0 and 'verified' in u['shortcuts']
 else:
  assert u['installedPlayer']['passed'] and u['payloadFiles']==201
  assert u['packageSHA256']==obj('Setup203.json')['sha256']
  assert u['packageSHA256'].lower()==text(r/'Setup_SHA256.txt').split()[0].lower()
assert obj('ExtractExit203.json')['exitCode']==0 and not obj('ExtractExit203.json')['forcedClose']
assert obj('Install203.json')['installedPlayer']['exitCode']==0 and not obj('Install203.json')['installedPlayer']['forcedClose']
assert obj('InitialInstall203.json')['installedPlayer']['forcedClose']
assert len(table('Upgrade203.csv'))==2 and all(x['R14_62']==x['RC1'] for x in table('Upgrade203.csv'))
assert text(d/'QA/Recovery203.txt').count('OK ')==27
assert 'PASS 3805' in text(d/'QA/Payout203.txt') and 'PASS 459' in text(d/'QA/Finale203.txt')
assert sum(int(x['cases']) for x in csv.DictReader(text(d/'QA/Balance203.csv').splitlines()))==1440
cases={row['case']:int(row['checks']) for row in table('Journey203.csv')}
assert len(cases)==31
for name,checks in cases.items():
 s=text(r/(name+'.txt'))
 assert 'JOURNEY complete=True' in s and checks==s.count('JOURNEY check=True ')>0 and 'JOURNEY check=False' not in s,name
for name,flags in {
 'SetupFreshAllB':['empty archive and setup','six races earned the invitation','first win ceremony','seven official finishes and balance'],
 'SetupFreshAllBCold':['cold title ledger 7 races','medal and reward survive restart'],
 'Wheel200C':['held accelerator at hot plug','released pedals arm','G923 pedals handbrake boost','unplug cancels capture'],
 'SetupWheel203C':['held throttle and lock ignored','neutral restores calibrated wheel','disabled releases pedals'],
 'ShellStall203AutoB':['unscaled ignition clock','reset cover dropped','auto rollover'],
 'SeriesPair200UpgradeBCold':['V8 eligible','resume in chapter two'],
 'Repair203B':['invalid primary falls back','two damaged copies retained']
}.items():
 s=text(r/(name+'.txt'))
 for token in flags:assert token in s,(name,token)
fund=5000-2800-550-400-450
points=0
rows=table('Career203.csv')
assert len(rows)==7
for n,x in enumerate(rows):
 assert float(x['seconds'])>0
 fund+=sum(int(x[k]) for k in ['prize','level','chapter','season'])
 assert fund==int(x['balance'])
 if n<6:
  points+=[0,25,18,15,12,10,8,6,4][int(x['place'])]
  assert points==int(x['points'])
 else:assert int(x['place'])==1
assert f'currency={fund}' in text(r/'SetupFreshAllB.txt')
assert 'champion=0 cups=1' in text(r/'SetupFreshAllB.txt')
assert text(r/'Checks203.txt').count('exit=0 ROUND BENCH done=True')==14
for i in (0,9,11):
 s=text(r/('Seat195_'+str(i)+'.txt'))
 for needle in ['XRTEST DONE errors=0','203 adaptive grid pointer True','203 reached Seated True','grid drift=0']:assert needle in s
races=table('Race.csv')
assert len(races)==11 and {row['field'] for row in races}=={'4','6','8'}
assert all(x['slides']==x['recovered'] and 0<int(x['drivers'])<1<<(int(x['field'])-1) for x in races)
assert len(table('City203.csv'))==900 and all(float(x['ms'])>0 for x in table('City203.csv'))
for n in ('Build203','Bench203_MainB','Bench203_MainC','VerifyExtract203','Launch203'):
 s=text(r/(n+'.txt'))
 assert ('showroom ready exhibits=12' in s if n.startswith(('Verify','Launch')) else 'errors=0' in s)
for f in ['Gallery.js','Season.js','Track.js']:
 raw=json.loads(text(d/f).split('=',1)[1].strip().rstrip(';'))
 if f=='Gallery.js':
  for album in raw.values():
   for nm,*_ in album:assert (d/'Frames'/(nm+'.jpg')).is_file()
 else:assert len(raw)==7
if (d/'SHA256SUMS.txt').exists():
 hashlist={}
 for line in text(d/'SHA256SUMS.txt').splitlines():
  digest,rel=line.split('  ',1);hashlist[rel]=digest
  p=(d/rel).resolve()
  assert p.is_relative_to(d) and hashlib.sha256(p.read_bytes()).hexdigest()==digest,rel
 assert len(hashlist)==sum(p.is_file() for p in d.rglob('*'))-1
print('RC1 PASS',len(cases),sum(cases.values()),'assertions',points,'points',fund,'CR')
