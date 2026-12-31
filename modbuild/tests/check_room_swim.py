from pathlib import Path
import tempfile,subprocess,os
b=Path(__file__).resolve().parents[1]
pc=b/'DredgeFishing'
s=(pc/'TideRoomUI.cs').read_text(encoding='utf8')
assert s.index('RectangleContainsScreenPoint(_spiritHint')<s.index('if (tankHover)')
assert 'ScreenPointToLocalPointInRectangle((RectTransform)_spiritFishRt.parent' in s
assert s.index('"SpiritForeground"')>s.index('"TankHit"')
assert '_buffText.gameObject.SetActive(buff)' in s
def extract(a,b):return s[s.index(a):s.index(b,s.index(a))]
src="""using System;
using System.Collections.Generic;
using DredgeFishing.Tank.Core;
class Test {
const float _waterW=320,_waterH=498;
class FishView {public string SchoolKey; public SchoolTerritory Territory; public Swimmer Motion; public float BodyW,BodyH;}
List<FishView> _fishViews=new();
List<double[]> _territoryZones=new();
Dictionary<string,SchoolTerritory> _territories=new();
"""+extract('private static int StableTerritoryHash','/// <summary>')+extract('private static void TerritoryBounds','private static bool IsOutsideTerritory')+"""
static void Main(){for(int n=1;n<=16;n++) new Test().Run(n);Console.WriteLine("PASS 1..16, 60s each, bounds and overlap");}
void Run(int n){
for(int i=0;i<n;i++) _fishViews.Add(new FishView{SchoolKey="same:"+i,Motion=new Swimmer(i,0,0),BodyW=124,BodyH=41});
RebuildTerritories();
if(_territories.Count!=n)throw new Exception();
for(int frame=0;frame<3600;frame++){
TickTerritories(1f/60);
foreach(var f in _fishViews){
var t=f.Territory;
t.TargetFor(0,1,out double x,out double y);
f.Motion.StepTerritory(1.0/60,320,498,f.BodyW+12,f.BodyH+12,t.X0,t.Y0,t.X1,t.Y1,x,y,t.AnchorVX,t.AnchorVY);
var m=f.Motion;
if(m.X<62||m.X>258||m.Y<20.5||m.Y>477.5)throw new Exception("glass");
foreach(var g in _fishViews) if(g!=f && Math.Abs(m.X-g.Motion.X)<124 && Math.Abs(m.Y-g.Motion.Y)<41)throw new Exception("overlap");
}}}}
"""
os.environ['DOTNET_CLI_HOME']=str(b/'.build-cache')
with tempfile.TemporaryDirectory(dir=b/'.build-cache') as d:
 d=Path(d)
 (d/'Test.cs').write_text(src,encoding='utf8')
 for n in ['Swimmer.cs','SchoolTerritory.cs']:(d/n).write_bytes((pc/'Tank/Core'/n).read_bytes())
 (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>')
 subprocess.run(['dotnet','run','-v:q'],cwd=d,check=True)
