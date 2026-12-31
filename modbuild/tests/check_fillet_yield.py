"""Compare actual meat split and leftover calculation against the mod preview, before routing."""
from pathlib import Path
import os,subprocess,tempfile
b=Path(__file__).resolve().parents[1]
pc=b/'DredgeFishing'
m=(pc/'FishMeats.cs').read_text('utf-8-sig')
a=(b/'_decomp_all/AquacultureItems.cs').read_text('utf-8-sig')
g=(pc/'MeatKcalGuard.cs').read_text('utf-8-sig')
def block(s,sig):
 i=s.index(sig);j=s.index('{',i);n=1
 while n:
  j+=1;n+=(s[j]=='{')-(s[j]=='}')
 return s[i:j+1]
code="""using System;
using System.Collections.Generic;
using System.Linq;
namespace DredgeFishing {
class GraphUtils {public static void DestroyIfUnplaced(GameItem item){item.destroyed=true;}}
class GameItem {
 public string identifier;public int kcal;public long unitValue;public bool destroyed;
 public GameItem(string id,int k){identifier=id;kcal=k;unitValue=1;}
 public bool IsTag(string s)=>true;
 public GameItem GetTagReadonly(string s)=>this;
 public int GetInt()=>kcal;
 public GameItem Enable()=>this;
 public void SetInt(int k)=>kcal=k;
 public void ModifyTag(string s,Action<GameItem> a)=>a(this);
}
class FishSpecies {public string speciesID; public (string id,int kcal)[] meatItems;}
class Debug {public static void LogWarning(string s)=>throw new Exception(s);}
class Mathf {public static int FloorToInt(float f)=>(int)Math.Floor(f);public static float Max(float a,float b)=>Math.Max(a,b);}
"""+m[m.index('public enum MeatKind'):m.index('public static string TierLabel')]+block(m,'internal static bool MergeRemainder')+block(m,'internal static void MergeScrap')+block(m,'public static List<(string id, int count)> ExpectedYield')+"""
}
class AquacultureItems {
"""+a[a.index('public static readonly (string id, int kcal)[] TILAPIA_MEAT'):a.index('public const int EEL_JUVENILE_PRICE')]+block(a,'public static List<string> BreakDownMeat').replace('BreakDownMeat(', 'NativeSplit(')+block(a,'public static int GetMeatKcal').replace('GetMeatKcal(', 'NativeKcal(')+block(a,'public static int GetLeftoverScrapKcal')+block(g,'private static void Postfix(FishSpecies species, int kcal')+block(g[g.index('class CustomMeatKcalPatch'):],'private static bool Prefix(string identifier')+"""
 static int GetMeatKcal(string id){int value=0;return Prefix(id,ref value)?NativeKcal(id):value;}
 static List<string> BreakDownMeat(FishSpecies s,int kcal){var pieces=NativeSplit(s,kcal);Postfix(s,kcal,pieces);return pieces;}
 static void Main(){
 int n=0;
 foreach(var f in FishData.All){
  var s=new FishSpecies{speciesID="DREDGE_SP_"+f.Id,meatItems=FishMeats.MeatItems(FishMeats.Classify(f))};
  for(int k=0;k<=2000;k++){
   var actual=BreakDownMeat(s,k);
   if(actual.Count==0||actual.Contains("fish_scrap"))throw new Exception(f.Id+" no meat");
   int scrap=GetLeftoverScrapKcal(s,k);
   bool nonFish=FishMeats.Classify(f) is MeatKind.Crab or MeatKind.Shrimp or MeatKind.Snail or MeatKind.Squid or MeatKind.Urchin;
   if(scrap>0)actual.Add("fish_scrap");
   if(scrap>0){
    var items=actual.Select(id=>new GameItem(id,id=="fish_scrap"?scrap:GetMeatKcal(id))).ToList();
    var last=items.Last();int total=items.Sum(x=>x.kcal);long value=items.Sum(x=>x.unitValue);
    FishMeats.MergeScrap(f,items);
    if(items.Sum(x=>x.kcal)!=total||items.Sum(x=>x.unitValue)!=value||last.destroyed!=FishMeats.MergeRemainder(f))throw new Exception(f.Id+" loss");
    actual=items.Select(x=>x.identifier).ToList();
    if(k==450 && (f.Id=="dredge_spiny_lobster"||f.Id=="dredge_sea_stars"||f.Id=="dredge_cod"))Console.WriteLine(f.Id+" "+string.Join("+",items.Select(x=>x.identifier+"="+x.kcal)));
    if((f.Id=="dredge_cod"||f.Id=="dredge_snailfish")&&!actual.Contains("fish_scrap"))throw new Exception("fish regression");
   }
   var preview=FishMeats.ExpectedYield(f,k).SelectMany(x=>Enumerable.Repeat(x.id,x.count));
   if(nonFish && preview.Contains("fish_scrap"))throw new Exception(f.Id+" fish scrap at "+k);
   if(!actual.SequenceEqual(preview))throw new Exception(f.Id+" mismatch "+k);

   n++;
  }
 }
 Console.WriteLine("PASS "+n+" cases");
 }
}}
"""
cache=b/'.build-cache'
cache.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(dir=cache) as d:
 p=Path(d)
 (p/'Test.cs').write_text(code,'utf8')
 (p/'Data.cs').write_bytes((pc/'generated/FishData.g.cs').read_bytes())
 (p/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost></PropertyGroup></Project>')
 env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
 subprocess.run(['dotnet','build','-v:q'],cwd=p,env=env,check=True)
 subprocess.run(['dotnet','bin/Debug/net10.0/Test.dll'],cwd=p,env=env,check=True)
