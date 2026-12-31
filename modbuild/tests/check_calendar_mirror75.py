"""Current calendar/mirror ownership regression; read-only static and extracted C# state tests.
Run with --both after the canonical PC sources have been synchronized to mobile.
No game process, game saves, or package build are involved.
"""
import os, subprocess, sys, tempfile
from pathlib import Path

root=Path(__file__).resolve().parents[1]
def block(source,marker):
    start=source.index(marker)
    begin=source.index("{",start)
    depth=0
    for i in range(begin,len(source)):
        if source[i]=="{": depth+=1
        elif source[i]=="}":
            depth-=1
            if depth==0: return source[start:i+1]
    raise AssertionError(marker)

def check(pc):
    helpers=(pc/"StatusSanityBar.cs").read_text(encoding="utf-8-sig")
    room=(pc/"TideRoomUI.cs").read_text(encoding="utf-8-sig")
    entry=(pc/"TideRoomEntry.cs").read_text(encoding="utf-8-sig")
    runtime=(pc/"FishExtraRuntime.cs").read_text(encoding="utf-8-sig")
    mod=(pc/"DredgeFishingMod.cs").read_text(encoding="utf-8-sig")
    all_cs="\n".join(f.read_text(encoding="utf-8-sig") for f in pc.rglob("*.cs"))
    for obsolete in ("DredgeSanityPage","DredgeSanityTab","CanEnterFromCalendar","SanityTabAnchor",
                     "StatusSanityBarView","StatusSanityTabPatch","SanitySectionResetPatch"):
        assert obsolete not in all_cs,(pc.name,"obsolete calendar path",obsolete)
    # No native calendar object, state, color, layout, status button or external
    # child is read/modified by the remaining shared sanity helpers.
    for forbidden in ("Harmony", "AdvCalendar", "GameObject", "SetActive", "Layout", "Button", "Transform"):
        assert forbidden not in helpers,(pc.name,"calendar interference",forbidden)
    for marker in ("TideRoomEntry.EnsureCreated()",): assert marker in mod
    for marker in ("TideRoomUI.Open()", "ComputeCanShow()", "TopHitIsOurs(mouse)"):
        assert marker in entry,(pc.name,"lost collection room entry",marker)
    if pc.name.endswith("-Mobile"):
        assert all(x in entry for x in ("Input.GetTouch(0)","TouchPhase.Began","TouchPhase.Ended"))
    else:
        assert "Input.GetMouseButtonDown(0)" in entry and "Input.GetMouseButtonUp(upButton)" in entry
    assert "MapUIManager map = MapUIManager.Instance;" in entry and "(map.IsOutside || map.IsInTransit)" in entry
    assert "BuildWallMirror();" in room and "CabinetMirrorGraphic.Contains(p)" in room
    assert "if (mirrorHover)" in room and "OpenMirrorModal();" in room
    modal=block(room,"private void OpenMirrorModal()")
    refresh=block(room,"private void RefreshMirrorPanel()")
    for marker in ("StatusSanityBar.TodaySummary()", "StatusSanityBar.StateKey(value)",
                   "StatusSanityBar.StateIndex(value)", "StatusSanityBar.FillActiveBlessings(_mirrorBlessings)"):
        assert marker in refresh
    assert "CloseFishModal();" in modal and "if (_mirrorOpen) CloseFishModal();" in room
    assert "FishExtraRuntime.ConsumeBack();" in room and "TideRoomUI.IsOpen" in block(runtime,"private static bool HasOverlay()")
    assert "SetRelicLayout" not in modal+refresh and "RequestRoomAutosave" not in modal+refresh
    dispatch=block(runtime,"internal static class NativeEscapeDispatchPatch")
    menu=block(runtime,"internal static class NativeEscapeMenuPatch")
    # Extract unchanged authoritative ESC methods and run with in-memory native
    # calendar and overlay cases, including same-frame suppression.
    dispatch=dispatch.replace("private static bool Prefix", "public static bool Prefix")
    menu=menu.replace("private static bool Prefix", "public static bool Prefix")
    stub=r"""
using System;
using System.Collections.Generic;
using DredgeFishing;
class StoreStation {public static StoreStation Instance;public int dayCounter;}
class BlessEntry {public int id,left;}
class TideRoomState {public static int SanityFishDay,SanityFishCount;public static List<BlessEntry> Blessings=new();}
class Loc {public static string T(string key, params object[] args)=>key+":"+string.Join("|",args);}
class SanitySystem {public const int T_Unease=60,T_Distort=40,T_Deep=25,T_Mad=10,MaxSanity=100,CastFreeLimit=15; public static float AberrationMul=1f;}
enum KeyCode {Escape}
class Input {public static bool pressed;public static bool GetKeyDown(KeyCode key)=>pressed;}
class Panel {public bool activeInHierarchy;}
class AdvCalendarUIManager {public static AdvCalendarUIManager Instance; public Panel UIPanel=new();public int closed;
 public void CloseUI(){closed++;UIPanel.activeInHierarchy=false;}}
class Harness {
 public static bool BackConsumed, overlay;
 public static bool HasOverlay()=>overlay;
 public static void ConsumeBack()=>BackConsumed=true;
"""
    test=r"""
 static void C(bool b,string msg){if(!b)throw new Exception(msg);}
 static void Main(){
  string[] names={"sanity.tab.lucid","sanity.tab.unease","sanity.tab.distort","sanity.tab.deep","sanity.tab.mad"};
  for(int v=0;v<=100;v++){int i=v>=60?0:v>=40?1:v>=25?2:v>=10?3:4; C(StatusSanityBar.StateIndex(v)==i&&StatusSanityBar.StateKey(v)==names[i],"sanity threshold "+v);}
  StoreStation.Instance=new StoreStation{dayCounter=9};
  for(int n=0;n<=25;n++){TideRoomState.SanityFishDay=9;TideRoomState.SanityFishCount=n;C(StatusSanityBar.TodaySummary()=="sanity.today:"+n+"|"+Math.Max(0,15-n)+"|1","daily count "+n);}
  TideRoomState.SanityFishDay=8;C(StatusSanityBar.TodaySummary()=="sanity.today:0|15|1","next day");
  StoreStation.Instance=null;C(StatusSanityBar.TodaySummary()=="sanity.today:0|15|1","no store");
  var a=new BlessEntry{id=1,left=2}; var b=new BlessEntry{id=3,left=1};
  TideRoomState.Blessings.AddRange(new[]{null,new BlessEntry{id=0,left=4},new BlessEntry{id=2,left=0},a,b});
  var active=new List<BlessEntry>{new BlessEntry{id=9,left=2}};StatusSanityBar.FillActiveBlessings(active);
  C(active.Count==2&&active[0]==a&&active[1]==b&&TideRoomState.Blessings.Count==5,"blessings read only");
  var calendar=AdvCalendarUIManager.Instance=new AdvCalendarUIManager();
  Input.pressed=true;calendar.UIPanel.activeInHierarchy=true;bool handled=false;
  C(!NativeEscapeDispatchPatch.Prefix(ref handled)&&handled&&calendar.closed==1&&BackConsumed,"native calendar ESC");
  C(!NativeEscapeMenuPatch.Prefix()&&calendar.closed==1,"no duplicate close/menu");
  BackConsumed=false;overlay=true;calendar.UIPanel.activeInHierarchy=true;handled=false;
  C(!NativeEscapeDispatchPatch.Prefix(ref handled)&&handled&&calendar.closed==1,"room overlay prior to calendar");
  C(!NativeEscapeMenuPatch.Prefix()&&calendar.closed==1,"mirror blocks native menu");
  overlay=false;calendar.UIPanel.activeInHierarchy=false;handled=false;
  C(NativeEscapeDispatchPatch.Prefix(ref handled)&&NativeEscapeMenuPatch.Prefix(),"no overlay, native ESC untouched");
  calendar.UIPanel.activeInHierarchy=true;
  C(!NativeEscapeMenuPatch.Prefix()&&calendar.closed==2&&BackConsumed,"direct menu bypass closes calendar");
  Console.WriteLine("PASS 101 states, 28 daily-count cases, blessing filtering, calendar and mirror ESC priorities");
 }
}
"""
    cache=root/".build-cache";cache.mkdir(exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="calendar-mirror75-",dir=cache) as tmp:
        base=Path(tmp)
        (base/"State.cs").write_text(helpers,encoding="utf-8")
        (base/"Harness.cs").write_text(stub+dispatch+menu+test,encoding="utf-8")
        (base/"Harness.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding="utf-8")
        env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_NOLOGO="1",DOTNET_CLI_TELEMETRY_OPTOUT="1")
        subprocess.run(["dotnet","build",str(base/"Harness.csproj"),"-c","Release","-v:q"],env=env,check=True)
        subprocess.run(["dotnet",str(base/"bin/Release/net10.0/Harness.dll")],env=env,check=True)
    print(pc.name,"PASS no calendar injection, normal wall entry, mirror-only status, native ESC ownership")
check(root/"DredgeFishing")
if "--both" in sys.argv:check(root/"DredgeFishing-Mobile")
