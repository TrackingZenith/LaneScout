"""Read the current local HUD when building Lane Scout. Never edit the game."""
from pathlib import Path
import os, struct, re

def local(path):
 import ctypes
 if not path.is_absolute() or not re.fullmatch(r'[A-Za-z]:',path.drive):
  return False
 if ctypes.windll.kernel32.GetDriveTypeW(path.anchor) not in (2,3):
  return False
 return not any(p.is_symlink() or p.is_junction() for p in [*reversed(path.parents),path])

def game_folder():
 if os.environ.get('DEADLOCK_CITADEL'):
  folder=Path(os.environ['DEADLOCK_CITADEL'])
  if not local(folder):raise SystemExit('Select a local, non-linked game folder.')
  return folder
 import winreg
 with winreg.OpenKey(winreg.HKEY_CURRENT_USER, r'Software\Valve\Steam') as reg:
  steam = Path(winreg.QueryValueEx(reg, 'SteamPath')[0])
 roots = [steam]
 libraries = steam / 'steamapps' / 'libraryfolders.vdf'
 if local(libraries) and libraries.is_file() and libraries.stat().st_size<2000000:
  text = libraries.read_text(encoding='utf-8-sig')
  roots.extend(Path(x.replace('\\\\','\\')) for x in re.findall(r'"path"\s+"([^"]+)"',text))
 for root in roots:
  folder = root / 'steamapps' / 'common' / 'Deadlock' / 'game' / 'citadel'
  if local(folder) and (folder / 'pak01_dir.vpk').is_file():
   return folder
 raise SystemExit('Set DEADLOCK_CITADEL to the game/citadel folder and build again.')

base=game_folder()
def z(f):
 b=bytearray()
 while a:=f.read(1):
  if a==b'\x00':break
  if len(b)>=4096:raise ValueError('Invalid VPK name')
  b+=a
 return b.decode(errors="ignore")
def index(file):
 if not local(file.absolute()):raise ValueError('Invalid VPK path')
 with file.open('rb') as f:
  sig,ver,size=struct.unpack('<III',f.read(12))
  if sig!=0x55aa1234 or ver not in (1,2) or size>128*1024*1024 or size>file.stat().st_size:raise ValueError('Invalid VPK header')
  if ver==2:f.read(16)
  while ext:=z(f):
   while path:=z(f):
    while name:=z(f):
     crc,pre,shard,off,n,term=struct.unpack('<IHHIIH',f.read(18))
     g=f.read(pre)
     if shard==0x7fff:other=file;off+=size+(28 if ver==2 else 12)
     else:other=file.with_name(file.name.replace('_dir','_%03d'%shard))
     yield (path+'/'+name+'.'+ext,(other,off,n,g))
def data(tup):
 file,o,n,pre=tup
 if n>16777216 or not local(file.absolute()) or o+n>file.stat().st_size:raise ValueError('Invalid HUD record')
 with file.open('rb') as f:
  f.seek(o);return pre+f.read(n)
idx=dict(index(base/'pak01_dir.vpk'))
