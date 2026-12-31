"""Offline: compile actual generated entry geometry and actual callback with lightweight Unity/game stand-ins."""
from pathlib import Path
import os,tempfile,subprocess
b=Path(__file__).resolve().parents[1]
mobile=b/'DredgeFishing-Mobile'
def src(n):return (mobile/(n+'.cs')).read_text('utf-8-sig')
ui=src('TideRoomEntry')
assert all(x in ui for x in ['Input.GetTouch(0)','TouchPhase.Began','TouchPhase.Ended','FitEntry(cw,ch,ref x,ref y);'])
assert 'TideRoomUI.Open()' in src('StatusSanityBar')
assert 'TideRoomEntry.EnsureCreated()' in src('DredgeFishingMod')
assert 'DF_CHEST_GRID' in src('SeaChests')
geom=ui[ui.index('private static float LimitCenter'):ui.index('private void SetVisible')]
guard=src('MeatKcalGuard')
guard=guard[guard.index('internal static void GuardCycleEnd'):guard.index('    }\n\n    // 成鱼：原版 InitFishItem')]
code="""using System;
using Mathf=System.Math;
class GameItem{public bool air; public bool IsTag(string t)=>air;public void DisableTag(string t)=>air=false;public Action<GameItem,GameInventory,SlotMarker> onCycleEndSlotItemFunc;}
class GameInventory {public string tag;public bool IsTag(string t)=>tag==t;}
class SlotMarker{}
class Debug{public static void LogWarning(string e)=>throw new Exception(e);}
class FishingTools{public const string TankGridTag="tank";}
struct Rect{public float width,height,xMin,xMax,yMin,yMax;}
class Screen{public static int width,height;public static Rect safeArea;}
class Test {
 const float RefW=1920,RefH=1080;
"""+geom+guard+"""
 static void Main(){
 var test=new Test(); int count=0;
 foreach(var (w,h) in new[]{(1280,720),(2340,1080),(2400,1080),(2796,1290),(2048,1536),(1920,1200),(720,1280),(1080,2400)})
 foreach(int notch in new[]{0,50,110})
 foreach(float x0 in new[]{0,.045f,.9368f,.955f,1})
 foreach(float y0 in new[]{0,.085f,.7056f,.915f,1}){
  Screen.width=w;Screen.height=h;
  Screen.safeArea=new Rect{width=w-notch-20,height=h-75,xMin=notch,xMax=w-20,yMin=50,yMax=h-25};
  float scale=Math.Min(w/1920f,h/1080f),cw=w/scale,ch=h/scale,x=(x0-.5f)*cw,y=(y0-.5f)*ch;
  test.FitEntry(cw,ch,ref x,ref y);
  if((x+cw/2-55)*scale<notch||(x+cw/2+55)*scale>w-20||(y+ch/2-88)*scale<50||(y+ch/2+88)*scale>h-25)throw new Exception("outside");
  count++;
 }
 foreach(bool old in new[]{false,true}){
  int deaths=0;
  var fish=new GameItem{air=old,onCycleEndSlotItemFunc=(a,b,c)=>deaths++};
  GuardCycleEnd(fish,"fish");
  var bag=new GameInventory{tag="DF_CHEST_GRID"};
  for(int n=0;n<30;n++)fish.onCycleEndSlotItemFunc(fish,bag,null);
  bag.tag="tank";fish.onCycleEndSlotItemFunc(fish,bag,null);
  if(deaths!=0)throw new Exception("container");
  bag.tag="ground";fish.onCycleEndSlotItemFunc(fish,bag,null);
  if(deaths!=1||fish.air)throw new Exception("loose");
 }
 Console.WriteLine($"PASS {count} geometry cases; two x 30 nights, tank and removal");
 }
}"""
cache=b/'.build-cache'
with tempfile.TemporaryDirectory(dir=cache) as d:
 d=Path(d)
 (d/'Program.cs').write_text(code,encoding='utf8')
 (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(d/'Test.csproj')],check=True,env=dict(os.environ,DOTNET_CLI_HOME=str(cache),NuGetAudit='false'))
