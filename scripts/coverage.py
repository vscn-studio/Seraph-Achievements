"""Generate a CSV from the pack and optionally check game registry exports from an isolated server."""
import csv, json, pathlib, re, sys, zipfile, fnmatch
from collections import Counter
P=pathlib.Path
pack=P(sys.argv[1])
self_id=json.loads(P('modinfo.json').read_text(encoding='utf8'))['modid']
mods={}
def field(text,key):
 m=re.search(r"""(?i)["']?"""+key+r"""["']?\s*:\s*["']?([^"',\n}]+)""",text)
 return m[1].strip() if m else ''
for zipfilePath in pack.glob('*.zip'):
 with zipfile.ZipFile(zipfilePath) as z:
  text=z.read(next(x for x in z.namelist() if x.lower()=='modinfo.json')).decode('utf-8-sig','replace')
  mid=field(text,'modid')
  if mid==self_id:continue
  assert mid and mid not in mods,zipfilePath
  mods[mid]=[field(text,'name'),field(text,'version'),zipfilePath.name]
rows=[]
covered=set()
for raw in P('src/achievements.txt').read_text(encoding='utf8').splitlines():
 if raw.startswith('#'):chapter=raw[1:].strip()
 if raw.startswith('>'):branch=raw[1:].strip()
 if '|' not in raw:continue
 r=raw.split('|')
 g=r[6] if len(r)>6 else ''
 mod=g.lstrip('~@') if g!='!lore' else ''
 kind='场景挑战' if g.startswith('~') else '客户端挑战' if g.startswith('@') else '模组' if mod else '原版'
 if mod:covered.add(mod)
 rows.append([chapter,branch,r[0],r[3],r[4],r[5],kind,mod or 'game',*mods.get(mod,['原版','','']),r[2]])
assert set(mods)==covered,(set(mods)-covered,covered-set(mods))
print(len(mods),'mods,',len(rows),'achievements', Counter(r[6] for r in rows))
P('artifacts').mkdir(exist_ok=True)
with open('artifacts/achievements.csv','w',encoding='utf-8-sig',newline='') as f:
 w=csv.writer(f)
 w.writerow('章节 分支 成就ID 名称 条件 趣味文本 类型 来源ID 名称或原版 版本 文件 触发规则'.split())
 w.writerows(rows)
for directory in sys.argv[2:]:
 root=P(directory)
 def lines(name):return (root/(name+'.txt')).read_text(encoding='utf-8-sig').splitlines()
 enabled=set(lines('enabled'))
 items=lines('items')
 entities=lines('entities')
 print(root,len(items),len(entities),'absent mods:',sorted(set(mods)-enabled))
 for row in rows:
  op,key,*rest=row[-1].split()
  if op in ['signal','client'] or row[7] not in enabled:continue
  pool=entities if op in ['kill','ride','look'] else items
  found=set()
  for pat in key.split(','):
   found.update(fnmatch.filter(pool,pat if ':' in pat else 'game:'+pat))
  if len(found)<(int(rest[0]) if op=='kinds' else 1):print('unmatched',row[2],row[-1],len(found))

