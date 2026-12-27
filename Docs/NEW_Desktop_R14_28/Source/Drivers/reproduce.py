"""Recalculate the representative subset and compare every field with the complete runs."""
import csv,subprocess,sys,tempfile
from pathlib import Path
root=Path(__file__).resolve().parent
names={p.name.split('_pose.csv')[0] for p in (root/'Raw').glob('*_pose.csv.gz')}
assert names,'Missing archived poses'
with tempfile.TemporaryDirectory() as d:
    temp=Path(d)
    for cmd in [['proximity.py','--resources',str(Path(sys.argv[1]).resolve())],['close.py']]:
        subprocess.run([sys.executable,'-B',*cmd,'--out',str(temp),'--archive'],cwd=root,check=True)
    for key in ('proximity.csv','races.csv','overlap.csv'):
        def read(folder):
            with (folder/key).open(encoding='utf8') as f:
                return [r for r in csv.DictReader(f) if r['test'] in names]
        expected,actual=read(root),read(temp)
        if key!='overlap.csv':assert len(expected)==len(names)
        assert expected==actual,key
        print(key,len(actual),'rows verified')
print('PASS',len(names),'representative runs')
