"""Run actual chest assignment methods against deterministic fake inventory and catalog."""
import re,tempfile,subprocess
from pathlib import Path
b=Path(__file__).resolve().parents[1]
src=(b/'DredgeFishing/SeaChests.cs').read_text('utf-8-sig')
defs=re.findall(r'Kind = "(\w+)", Id = "dredge_chest_.*?MaxItemValue = (\d+)',src,re.S)
assert defs==[('wood','100'),('stone','250'),('silver','500'),('gold','1000'),('aberrant','1500')],defs
def method(name):
 a=src.index('        private static bool '+name+'(')
 return src[a:src.index('\n        }',a)+10]
code="""using System;
using System.Collections.Generic;
namespace UnityEngine {class Random{
 static System.Random rng=new(47);
 public static int Range(int a,int b)=>rng.Next(a,b);
 public static float value=>(float)rng.NextDouble();
}}
class Test{
 const int InnerW=7,InnerH=5;
 record ChestDef(string Kind,int MaxItemValue,long GuaranteeValue=0,float ToolChance=.18f,float KeyChance=.2f);
 record PoolEntry(string Id,long Value=10,int Weight=10);
 record FishRecord(string Id="mut",int Value=90,int W=2,int H=2,bool Aberration=true);
 class GameItem{
  public string identifier;public object contentWindow=null;
  public GameGridInventory parentInventory;
  public int unitValue=10,unitCount=1,modifiedShape=1;
  public bool IsTag(string t)=>identifier==t;
  public bool IsGameItemType(string t)=>identifier==t;
  public long GetValue()=>unitCount*unitValue;
  public void Destroy(){}
 }
 class GridShapeBuilder{
  public int width,height=1,x,y;
  public GridShapeBuilder(int n){width=n;}
  public void SetTransform(int a,int b,bool f,int turn){x=a;y=b;}
 }
 class GameGridInventory{
  public int filled;public bool mutated,vanilla;
  bool[,] cells=new bool[7,5];
  public bool HasFreeCell()=>filled<35;
  public Slot TryInventorySlot(GameItem item,int n,GridShapeBuilder s){
    if(s.x+s.width>7)return null;
    for(int x=s.x;x<s.x+s.width;x++)if(cells[x,s.y])return null;
    return new Slot(this,item,s);
  }
  public record Slot(GameGridInventory g,GameItem item,GridShapeBuilder s){
    public int numTransfer=>1;
    public bool IsValid()=>true;
    public int TryAcceptOnce(int n){
      for(int x=s.x;x<s.x+s.width;x++){g.cells[x,s.y]=true;g.filled++;}
      item.parentInventory=g;g.mutated|=item.identifier=="mut";g.vanilla|=item.identifier=="vanilla";return n;
    }
  }
 }
 static GameGridInventory grid;
 static object GetInnerInventory(GameItem c)=>grid;
 class DredgeFishingMod{
  public static FishRecord FindFishRecord(string id)=>id=="mut"?new FishRecord():null;
  public static void FinalizeLootFish(GameItem i){}
  public record Roe(int Value,string RoeId); public static List<Roe> RoeList=new(){new Roe(8,"roe")};
  public static Settings Config=new();
  public record Settings(float treasureChance=.2f,float chestRelicChanceRatio=.6f);
 }
 class FishData{public static FishRecord[] All={new FishRecord()};}
 class FishPricing{public static bool IsArtificialFish(FishRecord f)=>false;}
 class Debug{public static void LogWarning(string m)=>throw new Exception(m);}
 class TideRoomState{public static bool IsActive(string s)=>UnityEngine.Random.value>.5f;}
 class DirectoryMaster{public static GameItem Item(string id,bool _)=>new(){identifier=id,modifiedShape=id=="roe"?1:UnityEngine.Random.Range(2,6)};}
 class SpecialTreasures{public static string PickKindAtMost(int n)=>"gem";public static GameItem Create(string s)=>DirectoryMaster.Item(s,true);}
 class Mathf{public static float Clamp01(float f)=>Math.Clamp(f,0,1);}
 static GameItem CreateKey()=>DirectoryMaster.Item("key",true);
 static void EnsurePool(){}
 static PoolEntry PickGuarantee(ChestDef d,long v)=>null;
 static PoolEntry PickTool(ChestDef d)=>new("MACHINE");
 static PoolEntry PickNormal(ChestDef d,int n)=>new(UnityEngine.Random.value<.4f?"mut":"loot");
 static List<PoolEntry> singles=new(){new("roe")};
 static List<PoolEntry> _pool=new(){new("vanilla")};
"""+method('Forbidden')+method('IsHypertechItem')+src[src.index('        private static bool Allowed('):src.index('        // ---------- 开箱结算')]+"""
 static void Main(){
 foreach(var d in new ChestDef[]{"""+','.join(f'new ChestDef("{s}",{n})' for s,n in defs)+"""}){
  foreach(string id in new[]{"BACKPACK","STORAGE","MACHINE","HYPERTECH_TAG","energy_credit_hyp","storage_kit","backpack2"})
   if(Allowed(d,new GameItem{identifier=id},1))throw new Exception(id);
  var i=new GameItem{identifier="plain",unitValue=d.MaxItemValue};
  if(!Allowed(d,i,1))throw new Exception("boundary");
  i.unitValue++;if(Allowed(d,i,1))throw new Exception("cap");
  i.unitValue--;i.unitCount++;if(Allowed(d,i,1))throw new Exception("stack");
  for(int n=0;n<200;n++){
   grid=new();FillChest(new GameItem(),d);
   if(grid.filled!=35||grid.mutated!=(d.Kind=="aberrant")||!grid.vanilla)throw new Exception(d.Kind);
  }
 }
 Console.WriteLine("PASS 1000 simulated 35-cell chests, five caps, stacks, exclusions, mutation gate, guaranteed available vanilla");
 }}
"""
with tempfile.TemporaryDirectory(dir=b/'.build-cache') as d:
 d=Path(d)
 (d/'Program.cs').write_text(code,encoding='utf8')
 (d/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><NuGetAudit>false</NuGetAudit></PropertyGroup></Project>')
 subprocess.run(['dotnet','run','-v:q'],cwd=d,check=True)
