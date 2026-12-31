"""Actual C# equipment, chest selection and adult species probability matrix."""
from pathlib import Path
import re,subprocess,tempfile,csv
root=Path(__file__).resolve().parents[1]
def method(s,name):
    m=re.search(r"(?:public|internal|private) static \w+ "+name+r"\(",s);assert m,name
    b=s.index("{",m.end());depth=0
    for i in range(b,len(s)):
        if s[i]=="{":depth+=1
        elif s[i]=="}":
            depth-=1
            if depth==0:return s[m.start():i+1]
for folder in ["DredgeFishing","DredgeFishing-Mobile"]:
    d=root/folder
    s=(d/"SeaChests.cs").read_text("utf-8-sig")
    f=(d/"DredgeFishingMod.cs").read_text("utf-8-sig")
    t=(d/"FishingTools.cs").read_text("utf-8-sig")
    u=(d/"GalaxyFishingUI.cs").read_text("utf-8-sig")
    pr=(d/"FishPricing.cs").read_text("utf-8-sig")
    save=(d/"TideRoomState.cs").read_text("utf-8-sig")
    assert "SeaChests.ChestCastChance(Config.chestChance, rodLevel, basketLevel, chestMul, lootMul)" in f
    assert "FishingTools.FishBonusPercent(rodLevel)" in f and "FishingTools.FishBonusPercent(basketLevel)" in f
    assert "cfg.toolBonusPerLevel = FishingTools.NormalizeToolBonus(cfg.toolBonusPerLevel);" in f
    assert "int pct = FishBonusPercent(level);" in t
    assert "tool.effect.chestTier" in t and "EquipmentHighTierBonusPercent(level)" in t
    assert "FishBonusPercent(rod)" in u and "FishBonusPercent(basket)" in u and u.count("gf.chestBonus")==2
    for lang in "zh en ja de fr es ru pl".split():
        with (d/"EmbeddedAssets/Localization"/(lang+".csv")).open(encoding="utf-8-sig",newline="") as file:
            rows=[r for r in csv.reader(file) if r and r[0] in ["tool.effect.chest","tool.effect.chestTier","gf.chestBonus"]]
        assert len(rows)==3 and all("{0:0.#}" in r[1] for r in rows)
    defs=re.findall(r'Kind = "(\w+)", Id = "[^"]+", Sprite = "[^"]+",\s*Value = (\d+), Weight = (\d+),',s)
    default=re.search(r'public const int DefaultToolBonusPerLevel = \d+;',f).group()
    code=r"""
using System;
using System.Linq;
using System.Text.RegularExpressions;
using DredgeFishing;
class ChestDef {public string Kind; public int Weight;}
static class ToolData {public static (int MaxLevel,int Other) Rod=(5,0), Basket=(5,0);}
static class UnityEngine {public static class Random{
 public static System.Random rng=new(20270101);
 public static int Range(int a,int b)=>rng.Next(a,b);
}}
static class Mathf{
 public static float Clamp01(float v)=>Math.Clamp(v,0,1);
 public static float Clamp(float v,float lo,float hi)=>Math.Clamp(v,lo,hi);
 public static float Min(float x,float y)=>Math.Min(x,y);
 public static float Max(float x,float y)=>Math.Max(x,y);
 public static int Max(int x,int y)=>Math.Max(x,y);
 public static float Sqrt(float v)=>MathF.Sqrt(v);
 public static float Pow(float a,float b)=>MathF.Pow(a,b);
 public static int RoundToInt(float v)=>(int)MathF.Round(v);
}
class FishingConfig {"""+default+r""" public int toolBonusPerLevel=DefaultToolBonusPerLevel;}
class DredgeFishingMod{public static FishingConfig Config=new();}
static class FishingTools{"""+method(t,"NormalizeToolBonus")+method(t,"FishBonusPercent")+r"""}
static class SeaChests {
 static ChestDef[] All={"""+",".join('new ChestDef{Kind="'+k+'",Weight='+w+'}' for k,v,w in defs)+r"""};
 public static ChestDef Find(string k)=>All.Single(x=>x.Kind==k);
"""+method(s,"EquipmentChestBonusPercent")+method(s,"EquipmentHighTierBonusPercent")+method(s,"ChestCastChance")+method(s,"PickKind")+method(s,"ApplySilverPity")+method(s,"IsSilverOrBetter")+r"""
}
static class FishPricing {"""+method(pr,"IsArtificialFish")+method(pr,"RarityWeight")+method(pr,"PoolWeight")+r"""}
class Program{
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static void Main(){
  Check(FishingTools.NormalizeToolBonus(1)==3 && FishingTools.NormalizeToolBonus(0)==0 && FishingTools.NormalizeToolBonus(8)==8,"config migration");
  int total=FishData.All.Sum(FishPricing.PoolWeight), ab=FishData.All.Where(x=>x.Aberration).Sum(FishPricing.PoolWeight);
  var baseids=FishData.All.Where(x=>x.Aberration&&Regex.IsMatch(x.Id,@"_ab_\d+$")).Select(x=>Regex.Replace(x.Id,@"_ab_\d+$","")).ToHashSet();
  int convertible=FishData.All.Where(x=>!x.Aberration&&baseids.Contains(x.Id)).Sum(FishPricing.PoolWeight);
  Console.WriteLine($"adult wild pool={total} natural={ab} convertible={convertible}");
  string[] kinds={"wood","stone","silver","gold","aberrant"};
  double prev=0;
  for(int rod=0;rod<=5;rod++)for(int basket=0;basket<=5;basket++){
   double p=SeaChests.ChestCastChance(.05f,rod,basket,1,1);
   Check(Math.Abs(p-(.05+.002*(rod+basket)))<1e-7,"overall");
   Check(Math.Abs(SeaChests.EquipmentHighTierBonusPercent(basket)-2.5*basket)<1e-5,"tier boost");
   Check(FishingTools.FishBonusPercent(rod)==rod*3&&FishingTools.FishBonusPercent(basket)==basket*3,"fish boost");
   Check(Math.Abs(SeaChests.ChestCastChance(.05f,rod,basket,1.2f,3f)-p*3.6)<1e-6,"buff stacking");
   int n=100000, count=0, streak=0, max=0, forced=0;int[] stats=new int[5],sample=new int[5];
   UnityEngine.Random.rng=new(20270101);
   for(int i=1;i<=n;i++){
    streak++;bool due=streak>=100;
    ChestDef c=UnityEngine.Random.rng.NextDouble()<p?SeaChests.PickKind(basket):null;
    if(due && (c==null||!SeaChests.IsSilverOrBetter(c.Kind)))forced++;
    c=SeaChests.ApplySilverPity(c,due);
    if(c!=null){int j=Array.IndexOf(kinds,c.Kind);stats[j]++;count++;if(i<=100)sample[j]++;if(j>=2){max=Math.Max(max,streak);streak=0;}}
    Check(streak<100,"pity");
   }
   // Adult branch conditional on fish selection, before blessings/sanity modifiers.
   double aberration=100.0*(ab+convertible*FishingTools.FishBonusPercent(basket)/100.0)/total;
   double nonmutLucky=100.0*(total-ab-convertible)*FishingTools.FishBonusPercent(basket)/100.0/total;
   Console.WriteLine($"r{rod} b{basket} natural={p*100:F2}% actual={100.0*count/n:F3}% high={100.0*(stats[2]+stats[3]+stats[4])/n:F3}% abFish={aberration:F3}% luckyNonMut={nonmutLucky:F3}% sample={string.Join("/",sample)} all={string.Join("/",stats)} pity={forced} gap={max}");
  }
 }
}
"""
    with tempfile.TemporaryDirectory() as td:
        p=Path(td);(p/"test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>')
        (p/"Program.cs").write_text(code)
        (p/"FishData.cs").write_text((d/"generated/FishData.g.cs").read_text("utf-8-sig"),encoding="utf-8")
        subprocess.run(["dotnet","run","--project",str(p/"test.csproj"),"-c","Release"],check=True)
    print(folder,"PASS 36 equipment combinations, 3.6 million casts, UI localization, buffs and actual species weight computation",flush=True)
