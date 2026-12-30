from pathlib import Path
import sys,zipfile,hashlib,shutil,xml.etree.ElementTree as ET
root=Path(__file__).resolve().parent.parent; ver=sys.argv[1]
tgt=Path(r"E:\steam\steamapps\common\Probably Stolen\Mods\DredgeFishing")
assert tgt.resolve()==tgt and tgt.is_dir()
zip_path=root/"成品"/("开发测试-v"+ver)/f"深空暗涌-电脑版-v{ver}.zip"
m=ET.parse(tgt/"manifest.xml"); assert m.findtext("ID")=="dredge_fishing"
oldver=m.findtext("ModVersion"); assert oldver
backup=root/"备份"/f"本地安装-v{oldver}-更新至{ver}前"
import subprocess
def check_closed():
 if subprocess.check_output(['powershell.exe','-NoProfile','-Command',"Get-Process -ErrorAction Stop | Where-Object ProcessName -eq 'Probably Stolen' | Select-Object -ExpandProperty Id"]).strip():sys.exit("请先正常退出游戏")
check_closed()
assert tuple(map(int,oldver.split('.'))) <= tuple(map(int,ver.split('.')))
assert not any(f.is_symlink() or f.is_junction() for f in tgt.rglob("*"))
base=backup
i=1
while backup.exists():
 backup=base.with_name(base.name+f"-{i}")
 i+=1
config=tgt/"fishing_config.json"; config_bytes=config.read_bytes() if config.is_file() else None
names={"DredgeFishing/DredgeFishing.dll","DredgeFishing/manifest.xml","DredgeFishing/preview.png"}|{"DredgeFishing/Localization/"+l+".csv" for l in ("zh","en","de","es","fr","ja","pl","ru")}
with zipfile.ZipFile(zip_path) as z:
 assert z.testzip() is None and set(z.namelist())==names
 manifest=ET.fromstring(z.read("DredgeFishing/manifest.xml"))
 assert manifest.findtext("ID")=="dredge_fishing" and manifest.findtext("ModVersion")==ver
 if "--check" in sys.argv:print("OK",oldver,ver);sys.exit(0)
 shutil.copytree(tgt,backup)
 for f in tgt.rglob("*"):
  if f.is_file():assert hashlib.sha256(f.read_bytes()).digest()==hashlib.sha256((backup/f.relative_to(tgt)).read_bytes()).digest()
 check_closed()
 for name in sorted(names,key=lambda n:n.endswith("/manifest.xml")):
  dest=tgt/Path(name).relative_to("DredgeFishing")
  assert dest.resolve().is_relative_to(tgt.resolve())
  dest.parent.mkdir(parents=True,exist_ok=True)
  if dest.is_file() and dest.read_bytes()==z.read(name):continue
  temp=dest.with_name(dest.name+".dot-installing")
  assert not temp.exists()
  temp.write_bytes(z.read(name));temp.replace(dest)
 for name in names:assert (tgt/Path(name).relative_to("DredgeFishing")).read_bytes()==z.read(name)
 assert config_bytes is None or config.read_bytes()==config_bytes
 print("Installed",ver,"verified",len(names),"files; old config preserved.", "DLL",hashlib.sha256((tgt/"DredgeFishing.dll").read_bytes()).hexdigest()[:16].upper())
 print("Backup",backup)


if '--cleanup-old-previews' in sys.argv:
 check_closed()
 folder=tgt/'previews'
 if folder.exists():
  allowed=root/'备份/本地安装-v3.47.9-更新至3.47.12前/previews'
  assert folder.resolve()==tgt/'previews' and not folder.is_junction() and not folder.is_symlink()
  files=list(folder.iterdir())
  assert len(files)==15 and all(f.is_file() and not f.is_symlink() and f.suffix=='.png'
    and f.name.startswith(('v325_','v326_','v327_','v328_','v329_'))
    and (backup/'previews'/f.name).read_bytes()==f.read_bytes()==(allowed/f.name).read_bytes() for f in files)
  for f in files:f.unlink()
  folder.rmdir()
  print('Removed 15 obsolete preview images. Cover preserved.')
