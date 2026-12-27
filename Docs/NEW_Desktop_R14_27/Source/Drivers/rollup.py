"""NEW R14.27. Extract comparable metrics from verify.py text output.
python rollup.py verification.txt > runs.csv
"""
import csv, sys, re
from pathlib import Path
writer=csv.writer(sys.stdout,lineterminator='\n')
writer.writerow('run slot cars mode finish grid gates parked samples drafts pulls passes abort brake block clear peak_mps negative_pairs worst_gap_m quick_reversals'.split())
def value(pattern,txt,default=''):
    m=re.search(pattern,txt)
    return m[1] if m else default
for part in Path(sys.argv[1]).read_text(encoding='utf-8-sig').split('\n---- ')[1:]:
    name=part.split(' ----')[0]
    summary=next(s for s in part.splitlines() if s.startswith('SUMMARY '))
    tow=next((s for s in part.splitlines() if s.startswith('R167 TOW ')),'')
    values=dict(re.findall(r'(\w+)=([0-9.]+)',tow))
    if values:
        assert int(values['passes'])<=int(values['pulls'])<=int(values['drafts']),name
        assert int(values['passes'])+int(values['abort'])<=int(values['drafts']),name
        assert float(values['peak'])<=2.441,name
    writer.writerow([name,value(r'player slot (\d+)',part),value(r'Cars: (\d+)',part),
        value(r'R166 HIT mode=(\d+)',part),value(r'R164 RESULT .*?finished=(\w+)',part),
        value(r'grid movement: max station range ([0-9.]+)',part),
        value(r'gates (\d+)',summary),value(r'stationary_in_final_5Hz_sample (\d+)',summary),
        value(r'(\d+) records, player station',part),
        *(values.get(k,'') for k in 'drafts pulls passes abort brake block clear peak'.split()),
        value(r'negative pair samples (\d+)',summary),value(r'worst margin ([-0-9.]+)',summary),
        value(r'oscillations (\d+)',summary)])
