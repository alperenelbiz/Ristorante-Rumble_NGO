#!/usr/bin/env python3
"""balance.py <outdir of balance.sh>: dishes and money per restaurant and day"""
import json,sys,glob,re,os,statistics as st
rows={}
for d in sorted(glob.glob(sys.argv[1]+'/b*-c*-s*/')):
    n,c,s=re.search(r'b(\d)-c(\d)-s(\d+)',d).groups()
    if not os.path.exists(d+'economy.json'): print('no result:',d); continue
    e=[r for r in json.load(open(d+'economy.json')) if r['players']]
    bugs=[l for l in open(d+'result.txt') if l.startswith('BUG')]
    acts=[json.loads(l) for f in glob.glob(d+'p*.jsonl') for l in open(f) if '"k":"act"' in l]
    stuck=sum(1 for f in glob.glob(d+'p*.jsonl') for l in open(f) if '"k":"stuck"' in l)
    rows.setdefault((int(n),int(c)),[]).append((s,e,bugs,stuck,len(acts)))
print('bots per restaurant | carry | seed | restaurant-days | orders served lost /day | income ingr. net /day | per day served | findings stuck')
for k in sorted(rows,key=lambda x:(x[0],-x[1])):
    allr=[]
    for s,e,b,stuck,a in rows[k]:
        allr+=e; m=lambda f:st.mean(r[f] for r in e)
        print(f"{e[0]['players']} ({k[0]} bots) | {'on ' if k[1] else 'off'} | {s} | {len(e)} | {m('orders'):.1f} {m('served'):.1f} {m('lost'):.1f} | {m('income'):.0f} {m('ingredients'):.0f} {m('income')-m('ingredients'):.0f} | {[r['served'] for r in e]} | {len(b)} {stuck}")
        for x in b: print('     ',x.strip())
    if len(rows[k])>1:
        m=lambda f:st.mean(r[f] for r in allr)
        print(f"   both seeds: orders {m('orders'):.1f} served {m('served'):.1f} lost {m('lost'):.1f} income {m('income'):.0f} ingredients {m('ingredients'):.0f}")
