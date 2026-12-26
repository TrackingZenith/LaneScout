"""Build the reader from the local HUD. No game files are written."""
from pathlib import Path
from hud import index, idx, data
import io,copy,zlib,struct,hashlib,urllib.request,tempfile,os
import lz4.block,keyvalues3 as kv

def verify(condition):
 if not condition:raise ValueError('Unexpected game resource layout')

class NoRedirect(urllib.request.HTTPRedirectHandler):
 def redirect_request(self,*args):return None

def script_template():
 # A dependency of the local build only. Never accept an unreviewed replacement.
 path=Path('blank.vjs_c')
 url='https://raw.githubusercontent.com/deadlock-mod-manager/deadlock-mod-manager/main/apps/desktop/src-tauri/src/panorama/script_template.vjs_c'
 if path.exists():
  if path.is_symlink() or path.stat().st_size>1104:raise ValueError('Unexpected template')
  payload=path.read_bytes()
 else:
  print('Fetching Deadlock Mod Manager script template from GitHub')
  with urllib.request.build_opener(NoRedirect).open(url,timeout=15) as response:
   payload=response.read(1105)
 if hashlib.sha256(payload).hexdigest()!='98f50a36b20d24ad3ec52676e3acc61f4bf25b31f51db7890726bbee098235f6':
  raise SystemExit('Unexpected script template. Check the upstream version before building.')
 return payload

def words(items):
 return struct.pack('<%dI'%len(items),*items)
def encode(layout,old):
 # KV3 v5 schema used by the top-bar layout. Round-trip the parsed layout before writing.
 strings={}; ints=[]; types=[]; sizes=[]; counts=[]; coords=[];object_arrays=[]
 def add(s):
  if s not in strings:strings[s]=len(strings)
  ints.append(strings[s])
 def visit(v,typed=False):
  if isinstance(v,dict):
   if not typed:types.append(9)
   sizes.append(len(v))
   for k,a in v.items():
    add(k); visit(a)
  elif isinstance(v,str):types.append(6);add(v)
  elif isinstance(v,list):
   if not v:types.append(8);ints.append(0)
   elif isinstance(v[0],dict):
    types.extend([24,9]);counts.append(len(v));object_arrays.append(len(v))
    for a in v:visit(a,True)
   else:
    types.extend([25,11]);counts.append(len(v));coords.extend(v)
  else: raise ValueError(type(v))
 visit(layout)
 raw=b''.join(k.encode()+b'\0' for k in strings)
 a=raw+b'\0'*(-len(raw)%4)+words([len(strings)]+coords)
 b=words(sizes)+bytes(counts)+b'\0'*(-len(counts)%4)+words(ints)+bytes(types)+words([0xffeedd00])
 ac,bc=[lz4.block.compress(t,store_size=False) for t in (a,b)]
 h=old[:28]+words([len(raw),1+len(coords),0,len(types),len(sizes)+65536*(len(counts)+1),len(a)+len(b),len(ac)+len(bc),0,0,0,0,len(a),len(ac),len(b),len(bc),len(counts),0,len(ints),0,len(types)-len(counts),len(sizes),len(object_arrays)+1,sum(object_arrays)+1])
 verify(len(h)==120)
 obj=h+ac+bc
 verify(kv.read(io.BytesIO(obj)).value==layout)
 return obj
def block(d,tag):
 for i in range(16,16+12*struct.unpack_from('<I',d,12)[0],12):
  k,off,n=struct.unpack_from('<4sII',d,i)
  if k==tag:
   verify(i+4+off+n==len(d))
   return i,d[i+4+off:]
 raise ValueError(tag)
def replace(d,tag,v):
 pos,tail=block(d,tag)
 return words([len(d)-len(tail)+len(v)])+d[4:pos+8]+words([len(v)])+d[pos+12:len(d)-len(tail)]+v
def vpk(parts):
 tree=b'';payload=b''
 for path,content in sorted(parts.items()):
  folder,file=path.rsplit('/',1);name,ext=file.rsplit('.',1)
  tree+=(ext+'\0'+folder+'\0'+name+'\0').encode()+struct.pack('<IHHIIH',zlib.crc32(content),0,0x7fff,len(payload),len(content),65535)+b'\0\0'
  payload+=content
 tree+=b'\0'
 return words([0x55aa1234,1,len(tree)])+tree+payload
def recipe(hud,template,script,result):
 # Ship copy instructions and new bytes, never the complete game HUD or script container.
 import difflib
 base=hud+template+script
 out=io.BytesIO()
 out.write(words([len(result)]))
 for part in (result,hud,template):
  out.write(hashlib.sha256(part).digest())
 cursor=0
 for source,start,count in difflib.SequenceMatcher(None,base,result,autojunk=False).get_matching_blocks():
  literal=result[cursor:start]
  if literal:out.write(words([len(literal)])+literal)
  if count:out.write(words([0x80000000+count,source]))
  cursor=start+count
 verify(len(out.getvalue())<len(result)//2)
 Path('reader.bin').write_bytes(out.getvalue())

def build():
 team='panorama/layout/citadel_hud_top_bar_team.vxml_c'
 script='panorama/scripts/lanescout.vjs_c'
 d=data(idx[team])
 la=block(d,b'LaCo')[1]
 layout=kv.read(io.BytesIO(la)).value
 root=layout['m_AST']['m_pRoot']['vecChildren']
 verify([x['eType'] for x in root]==['STYLES','PANEL'])
 extra=copy.deepcopy(root[0]);extra['eType']='SCRIPTS';extra['vecChildren']=extra['vecChildren'][:1]
 extra['vecChildren'][0]['child']['name']=script
 root.insert(1,extra)
 out=replace(d,b'LaCo',encode(layout,la))
 js=Path('Scout.js').read_bytes()
 template=script_template()
 module=replace(template,b'DATA',js)
 parts={team:out,script:module}
 target=Path('Scout.vpk')
 verify(kv.read(io.BytesIO(block(out,b'LaCo')[1])).value==layout)
 with tempfile.TemporaryDirectory(dir='.') as tmp:
  candidate=Path(tmp)/'Scout.vpk'
  candidate.write_bytes(vpk(parts))
  verify({key:data(t) for key,t in index(candidate)}==parts)
  os.replace(candidate,target)
 recipe(d,template,js,target.read_bytes())
 print('Verified VPK entries and HUD layout',len(out),len(module),len(js))
if __name__=='__main__':build()
