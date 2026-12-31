
from pathlib import Path
import re,subprocess,tempfile,csv,math
root=Path(__file__).resolve().parents[1]
def block(s,marker):
    a=s.index(marker); b=s.index("{",a); depth=0
    for i in range(b,len(s)):
        if s[i]=="{":depth+=1
        if s[i]=="}":
            depth-=1
            if not depth:return s[a:i+1]
    raise AssertionError(marker)
stub=r'''
using System;
using System.Collections.Generic;
class StoreStation {public static StoreStation Instance;public int dayCounter;}
class BlessEntry {public int id,left;}
class TideRoomState {public static int SanityFishDay,SanityFishCount; public static List<BlessEntry> Blessings=new();}
class Loc {public static string T(string key,params object[] args)=>key+":"+string.Join("|",args);}
class SanitySystem {public const int T_Unease=60,T_Distort=40,T_Deep=25,T_Mad=10,MaxSanity=100,CastFreeLimit=15;public static float AberrationMul=1f;}
class Program {
'''
test=r'''
static void C(bool b,string s){if(!b)throw new Exception(s);}
static void Main(){
 string[] keys={"sanity.tab.lucid","sanity.tab.unease","sanity.tab.distort","sanity.tab.deep","sanity.tab.mad"};
 for(int val=0;val<=100;val++){
  int expected=val>=60?0:val>=40?1:val>=25?2:val>=10?3:4;
  C(StateIndex(val)==expected&&StateKey(val)==keys[expected],"threshold "+val);
 }
 StoreStation.Instance=new StoreStation{dayCounter=10};
 for(int i=0;i<=25;i++){
  TideRoomState.SanityFishDay=10;TideRoomState.SanityFishCount=i;
  C(TodaySummary()=="sanity.today:"+i+"|"+Math.Max(0,15-i)+"|1","today "+i);
 }
 TideRoomState.SanityFishDay=9;C(TodaySummary()=="sanity.today:0|15|1","next day");
 StoreStation.Instance=null;C(TodaySummary()=="sanity.today:0|15|1","no store");
 var a=new BlessEntry{id=7,left=2};var b=new BlessEntry{id=5,left=1};
 TideRoomState.Blessings.Add(null);TideRoomState.Blessings.Add(new BlessEntry{id=1,left=0});
 TideRoomState.Blessings.Add(new BlessEntry{id=0,left=5});TideRoomState.Blessings.Add(a);TideRoomState.Blessings.Add(b);
 var active=new List<BlessEntry>{new BlessEntry{id=33,left=5}};FillActiveBlessings(active);
 C(active.Count==2&&active[0]==a&&active[1]==b&&TideRoomState.Blessings.Count==5,"read-only valid blessings");
 Console.WriteLine("PASS 101 sanity states, 28 day/count cases, blessing filter");
}
}
'''
for pc in [root/"DredgeFishing",root/"DredgeFishing-Mobile"]:
    room=(pc/"TideRoomUI.cs").read_text(encoding="utf-8-sig")
    fonts=(pc/"StatusSanityBar.cs").read_text(encoding="utf-8-sig")
    runtime=(pc/"FishExtraRuntime.cs").read_text(encoding="utf-8-sig")
    methods=block(fonts,"internal static string TodaySummary()")
    methods+=re.search(r"internal static int StateIndex\(int val\)[^;]+;",fonts,re.S).group()
    methods+=block(fonts,"internal static string StateKey(int val)")
    methods+=block(fonts,"internal static void FillActiveBlessings")
    with tempfile.TemporaryDirectory(prefix="mirror62-",dir=root/".build-cache") as d:
        t=Path(d);(t/"P.cs").write_text(stub+methods+test,encoding="utf8")
        (t/"P.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding="utf8")
        subprocess.run(["dotnet","build",str(t/"P.csproj"),"-c","Release","-v:q"],check=True)
        subprocess.run(["dotnet",str(t/"bin/Release/net10.0/P.dll")],check=True)
    # Fixed wall prop is behind collectible draw calls, and bounds clear all 13 original slots.
    if "CabinetMirrorGraphic" not in room:
        match=re.search(r"MirrorX = (\d+)f, MirrorY = (\d+)f, MirrorW = (\d+)f, MirrorH = (\d+)f",room)
        x,y,w,h=map(float,match.groups())
        # Conservative 1-degree rotation and offset shadow padding.
        left,right=x-w/2-10,x+w/2+10;top,bottom=y-h/2-10,y+h/2+10
        assert left>1196 and right<1420 and top>550 and bottom<760
        specs=re.findall(r'new SlotSpec\s*\{ Kind = "([^"]+)",.*?HitCx\s*=\s*(\d+),\s*HitCy\s*=\s*(\d+),\s*HitW\s*=\s*(\d+),\s*HitH\s*=\s*(\d+)',room)
        assert len(specs)==13
        for kind,cx,cy,sw,sh in specs:
            cx,cy,sw,sh=map(float,(cx,cy,sw,sh))
            assert right<cx-sw/2 or left>cx+sw/2 or bottom<cy-sh/2 or top>cy+sh/2,kind
    else:
        # New cabinet perspective geometry is independently exercised in check_cabinet_mirror63.py.
        assert "CabinetMirrorGraphic.Contains(p)" in room
    assert room.index("BuildWallMirror();") < room.index("BuildSlot(",room.index("BuildWallMirror();"))
    assert ("hoverRelic == null && _mirrorHit != null" in room or "hoverRelic == null && MirrorContains(mouse)" in room) and room.index("if (hoverRelic != null)\n                    {")<room.index("if (mirrorHover)\n                    {")
    assert "if (_mirrorOpen) CloseFishModal();" in room and "FishExtraRuntime.ConsumeBack();" in room
    assert "TideRoomUI.IsOpen" in runtime
    assert "StatusSanityBar.TodaySummary()" in room and "StatusSanityBar.StateKey(value)" in room and "StatusSanityBar.FillActiveBlessings(_mirrorBlessings)" in room
    assert "summary.text = TodaySummary();" in fonts and "FillActiveBlessings(active);" in fonts
    modal=block(room,"private void OpenMirrorModal()")
    refresh=block(room,"private void RefreshMirrorPanel()")
    assert "_spPanelDark" in modal and "_spRow" in modal and "status_sanity_medallion.png" in modal
    assert "SetRelicLayout" not in modal+refresh and "RequestRoomAutosave" not in modal+refresh
    assert "CloseFishModal()" in modal and "if (_mirrorOpen && now >= _mirrorRefreshAt)" in room
    assert "MakeBestFit" in room and "if (_modalOpen || _confirmRoot != null)" in modal
    names=["room.mirror","room.mirror.hint","room.mirror.status"]
    for f in (pc/"EmbeddedAssets/Localization").glob("*.csv"):
        lines=f.read_text(encoding="utf-8-sig").splitlines()
        for name in names: assert sum(x.startswith(name+",") for x in lines)==1,(f,name)
    print(pc.name,"PASS original wall geometry/13 slots, selection priority, shared state modal, 8 translations")

