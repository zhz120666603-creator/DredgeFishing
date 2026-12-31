"""Create isolated developer test packages without altering existing releases."""
from pathlib import Path
import zipfile,hashlib,xml.etree.ElementTree as ET
root=Path(__file__).resolve().parent.parent; build=root/"modbuild"; pc=build/"DredgeFishing"; mob=build/"DredgeFishing-Mobile"
ver=ET.parse(pc/"manifest.xml").findtext("ModVersion"); assert ver and ET.parse(mob/"manifest.xml").findtext("ModVersion")==ver
out=root/"成品"/("开发测试-v"+ver)
assert not out.exists(), "Existing development package; choose a new checkpoint version."
# Restoring an older PNG may not invalidate MSBuild's incremental resources.
art=(pc/"EmbeddedAssets/Textures/Items/dredge_hammerhead_shark_ab_2.png").read_bytes()
for proj in (pc,mob):
    raw=(proj/"bin/Release/DredgeFishing.dll").read_bytes()
    assert art in raw, f"{proj.name}: stale Riftlight art, rebuild before packaging"
    assert not any(f.read_bytes() in raw for f in (pc/"NextWatch/Portraits").glob("*.png")), "Optional portraits in main DLL"
    del raw
out.mkdir(parents=True)
langs=("zh","en","de","es","fr","ja","pl","ru")
def add(z,p,arc):
    assert p.is_file(),p
    z.write(p,"DredgeFishing/"+arc)
for label,proj in [("电脑版",pc),("手机版",mob)]:
    zpath=out/f"深空暗涌-{label}-v{ver}.zip"
    with zipfile.ZipFile(zpath,"x",compression=zipfile.ZIP_STORED) as z:
        for p,arc in [(proj/"bin"/"Release"/"DredgeFishing.dll","DredgeFishing.dll"),(proj/"manifest.xml","manifest.xml"),(proj/"preview.png","preview.png")]: add(z,p,arc)
        for lang in langs:add(z,pc/"EmbeddedAssets"/"Localization"/(lang+".csv"),"Localization/"+lang+".csv")
        if label=="手机版":
            tex=pc/"EmbeddedAssets"/"Textures"
            for group in ("Items","Paper"):
                for f in sorted((tex/group).glob("*.png")):add(z,f,f"Textures/{group}/{f.name}")
            add(z,tex/"galaxy_fishing_bg.png","Textures/galaxy_fishing_bg.png")
    with zipfile.ZipFile(zpath) as z:
        assert z.testzip() is None
        assert hashlib.sha256(z.read("DredgeFishing/DredgeFishing.dll")).hexdigest()==hashlib.sha256((proj/"bin"/"Release"/"DredgeFishing.dll").read_bytes()).hexdigest()
        print(label,len(z.namelist()),"CRC/DLL OK")
print(out)

