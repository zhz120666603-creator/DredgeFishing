from pathlib import Path
import tempfile,os,subprocess,re,argparse,xml.etree.ElementTree as ET
b=Path(__file__).resolve().parents[1]
pc=b/'DredgeFishing'
parser=argparse.ArgumentParser()
parser.add_argument('--report',type=Path)
args=parser.parse_args()
version=ET.parse(pc/'manifest.xml').findtext('ModVersion')
report=args.report or b.parent/f'设计/逐鱼价格与出肉-v{version}.csv'
def src(n):return (pc/(n+'.cs')).read_text('utf-8-sig')
m=src('FishMeats')
fishmod=src('DredgeFishingMod')
a=fishmod.index('private static int WeightWithTide(')
weight_with_tide=fishmod[a:fishmod.index('// Base species share',a)]
def part(x,y):return m[m.index(x):m.index(y,m.index(x))]
weights=list(map(int,re.search(r'GradeWeights = \{ ([\d, ]+) \}',src('DredgeFishingMod'))[1].split(',')))
assert sum(weights)==10000 and len(weights)==7 and min(weights)>0
code="""using System;
using System.Collections.Generic;
using System.Linq;
using DredgeFishing;
using UnityEngine;
namespace UnityEngine {
public static class Mathf{
 public static float Clamp(float v,float a,float b)=>Math.Clamp(v,a,b);
 public static int Clamp(int v,int a,int b)=>Math.Clamp(v,a,b);
 public static float Clamp01(float v)=>Clamp(v,0,1);
 public static float Sqrt(float v)=>MathF.Sqrt(v);
 public static float Pow(float a,float b)=>MathF.Pow(a,b);
 public static int RoundToInt(float v)=>(int)MathF.Round(v);
 public static int Min(int a,int b)=>Math.Min(a,b);
 public static int Max(int a,int b)=>Math.Max(a,b);
 public static float Max(float a,float b)=>Math.Max(a,b);
 public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp01(t);
 public static float InverseLerp(float a,float b,float x)=>a==b?0:Clamp01((x-a)/(b-a));
}}
namespace DredgeFishing{
"""+part("public enum MeatKind","    public sealed class MeatDef")+"""
class Run{
"""+part("private static readonly HashSet<string> Straight","// 物种宰杀时")+"""
static class SanitySystem { public static float AberrationMul=1f; }
"""+weight_with_tide+"""
static void Main(){
 int[] chest=new int[7]; int mutations=0;
 for(int r=0;r<10000;r++){
   chest[FishPricing.ChestGrade(r)]++;
   if(FishPricing.ChestAberrant(r))mutations++;
   float t=r/10000f, z=FishPricing.TrophySize(t);
   if(z<.9f||z>1||z<t)throw new Exception("trophy size");
 }
 if(!chest.SequenceEqual(new[]{4300,2800,1700,800,300,80,20})||mutations!=600)throw new Exception("chest rolls");
 for(int i=0;i<8;i++)if(FishPricing.CatchGrade(i,true,false)!=Math.Max(i,2)||FishPricing.CatchGrade(i,false,true)!=Math.Max(i,4)||FishPricing.CatchGrade(i,false,false)!=i)throw new Exception("grade floor");
 Console.OutputEncoding=System.Text.Encoding.UTF8;
 int[] weights={"""+','.join(map(str,weights))+"""};
 foreach(int chance in new[]{0,1,550,2500,9999,10000}){
   FishPricing.HighGradeOdds=chance;
   int[] counts=new int[7];
   for(int r=0;r<10000;r++)counts[FishPricing.GradeFromRoll(r,weights)]++;
   if(counts.Skip(4).Sum()!=chance || (chance==550 && !counts.SequenceEqual(weights)))throw new Exception("grade distribution");
 }
 FishPricing.HighGradeOdds=550;
 if(FishPricing.YieldPercent(.76f,0)!=76 || FishPricing.YieldPercent(.76f,4)!=90 || FishPricing.YieldPercent(.76f,7)!=89)throw new Exception("yield");
 FishPricing.RarePoints=0;
 if(FishPricing.YieldPercent(.76f,4)!=87)throw new Exception("old yield");
 FishPricing.MeatPercent=200;
 if(FishPricing.YieldPercent(.76f,0)!=152)throw new Exception("double");
 foreach(int bonus in new[]{0,3,15})for(int grade=0;grade<8;grade++)foreach(float baseline in new[]{.48f,.54f,.58f,.64f,.7f,.72f,.74f,.76f}){
  FishPricing.RarePoints=bonus;
  FishPricing.MeatPercent=100;int normal=FishPricing.YieldPercent(baseline,grade);
  int kcal=FishPricing.MeatKcal(1379.6f,baseline,grade);
  FishPricing.MeatPercent=200;if(FishPricing.MeatKcal(1379.6f,baseline,grade)!=kcal*2)throw new Exception("double kcal");
  if(FishPricing.YieldPercent(baseline,grade)!=2*normal)throw new Exception("scaled");
 }
 FishPricing.BaseConversion=100;
 if(FishPricing.MeatKcal(1000,.48f,6)!=2660)throw new Exception("100 + grade 33 x 200");
 FishPricing.BaseConversion=500;
 if(FishPricing.ConversionPercent(.48f,6)!=500||FishPricing.MeatKcal(1000,.48f,6)!=10000)throw new Exception("500 x 200");
 FishPricing.BaseConversion=499;
 if(FishPricing.ConversionPercent(.48f,6)!=500)throw new Exception("grade cap");
 FishPricing.BaseConversion=10000;
 if(FishPricing.ConversionPercent(.48f,0)!=500)throw new Exception("manual config cap");
 if(FishPricing.MeatKcal(float.MaxValue,.48f,0)!=int.MaxValue||FishPricing.MeatKcal(float.NaN,.48f,0)!=0||FishPricing.MeatKcal(-5,.48f,0)!=0)throw new Exception("finite guard");
 for(int basis=1;basis<=500;basis++)for(int g=0;g<8;g++){
  FishPricing.BaseConversion=basis;
  int conversion=FishPricing.ConversionPercent(.48f,g);
  if(conversion<basis||conversion>500)throw new Exception("manual range");
 }
 FishPricing.BaseConversion=60;FishPricing.MeatPercent=150;
 if(FishPricing.MeatKcal(1000,.76f,0)!=900)throw new Exception("manual rate");
 FishPricing.BaseConversion=1;FishPricing.MeatPercent=25;
 if(FishPricing.MeatKcal(1000,.76f,0)!=2)throw new Exception("minimum");
 FishPricing.BaseConversion=0;FishPricing.MeatPercent=100; FishPricing.RarePoints=3;
 var all=FishData.All;
 if(all.Count(FishPricing.IsArtificialFish)!=6)throw new Exception("artificial fish registration");
 foreach(var f in all){
   bool artificial=FishPricing.IsArtificialFish(f);
   int w=FishPricing.PoolWeight(f);
   if(artificial ? w!=0 : w<=0)throw new Exception("pool eligibility "+f.Id);
   SanitySystem.AberrationMul=6f;
   int boosted=WeightWithTide(f,true,f.Id,f.Id);
   int expected=artificial?0:f.Aberration?Mathf.Max(1,Mathf.RoundToInt(w*6f)):w*4;
   if(boosted!=expected)throw new Exception("tide/sanity eligibility "+f.Id);
   if(artificial){
     // Excluded fish retain the old static rarity calibration for mutagen/old saves.
     float oldW=Mathf.Min(f.Weight,10000);
     float oldScale=Mathf.Clamp(Mathf.Sqrt(90f/Mathf.Max(1f,f.Value)),.45f,1.25f)*.68f;
     int priceWeight=Mathf.Max(1,Mathf.RoundToInt(oldW*10f*oldScale));
     float priceBase=Mathf.Pow(Mathf.Max(1f,f.Value),.78f)*2.1f*Mathf.Clamp(Mathf.Pow(20f/Mathf.Max(1,priceWeight),.28f),.80f,1.65f);
     if(Math.Abs(FishPricing.SpeciesBase(f)-priceBase)>.001f)throw new Exception("artificial value changed "+f.Id);
   }
   float hi=FishPricing.CmMax(f), lo=FishPricing.CmMin(f);
   foreach(float cm in new[]{lo,(lo+hi)/2f,hi,hi*1.5f}){
     float old=FishPricing.LengthBase+FishPricing.LengthGain*Mathf.Clamp01(Mathf.InverseLerp(lo,hi,cm))+Mathf.Clamp(cm/hi-1f,0f,.50f)*.60f;
     if(Math.Abs(FishPricing.LengthValueFactor(f,cm)-old)>.00001f)throw new Exception("ordinary price changed "+f.Id);
   }
   float lastFactor=FishPricing.LengthValueFactor(f,hi*1.5f), firstFactor=lastFactor;
   foreach(float mult in new[]{2f,3f,5f,1000f}){
     float factor=FishPricing.LengthValueFactor(f,hi*mult);
     if(factor<=lastFactor || factor>=firstFactor+.24f)throw new Exception("tail monotonic/bounded "+f.Id);
     lastFactor=factor;
   }
 }
 var lobster=all.First(f=>f.Id=="dredge_spiny_lobster");
 long prevPrice=0;
 foreach(float cm in new[]{90f,120f,180f,300f}){
   long price=FishPricing.Compute(lobster,6,cm,1200,FishPricing.SeniorAge(lobster,.5f),1,1,1,1);
   if(price<=prevPrice)throw new Exception("extreme lobster price");
   prevPrice=price;
   Console.Error.WriteLine("Lobster fixed-grade price "+cm+"cm = "+price);
 }
 Console.Error.WriteLine("PASS artificial exclusion under max low-sanity/tide; historical artificial static price retained; normal length price unchanged; extreme bonus increasing and bounded.");
 int sum=all.Sum(FishPricing.PoolWeight);
 Console.Error.WriteLine("Species="+all.Length+" aberrant share="+all.Where(f=>f.Aberration).Sum(FishPricing.PoolWeight)/(double)sum);
 string[] grades={"普通","良好","精良","珍稀","稀有","棱彩","传说","畸变"};
 int[] odds={"""+','.join(map(str,weights))+""",10000};
 Console.WriteLine("鱼名,品种ID,基础鱼池占比%,品质,该品种内概率%,体长cm,体重g,中位体型参考价,常规最小cm,常规最大cm,长寿上限cm,净热量出肉率%,每1000净千卡出肉kcal,肉品分类");
 foreach(var f in all){
  int last=0;long prev=0;
  for(int i=f.Aberration?7:0;i<=(f.Aberration?7:6);i++){
   var kind=Classify(f);
   int rate=FishPricing.YieldPercent(FishPricing.MeatBase(kind),i);
   float t=FishPricing.SizeQuantile(i,.5f);
   float previous=-1;
   int elder=FishPricing.GrowthDays(f,out int old)[5];
   for(int j=0;j<=100;j++){
     float p=FishPricing.SizeQuantile(i,j/100f);
     if(p<=previous||p<0||p>1|| (j==0 && p!=0) || (j==100 && p!=1))throw new Exception("distribution");
     previous=p;
     float baseline=FishPricing.LengthAt(f,p,elder);
     float wild=FishPricing.WildLength(f,i,baseline,p);
     if(wild<baseline||wild>f.MaxSize*5.001f||(i<4 && wild!=baseline))throw new Exception("wild");
     if(baseline<f.MinSize-.001f||baseline>f.MaxSize+.001f)throw new Exception("bounds");
     float capped=FishPricing.LengthAt(f,p,old-1);
     if(capped<baseline || capped>f.MaxSize*1.50001f || FishPricing.LengthAt(f,p,old+100)!=capped)throw new Exception("old");
   }
   if(FishPricing.SeniorAge(f,1)>old-4)throw new Exception("age");
   FishPricing.WeightStages(f,out int w,out _,out _,out int e);
   int g=(int)Math.Round((w+(e-w)*t)*FishPricing.SizeMul(i));
   float cm=FishPricing.LengthAt(f,t,FishPricing.AgeFromProgress(f,t));
   long price=FishPricing.Compute(f,i,cm,g,FishPricing.AgeFromProgress(f,t),1,1,1,1);
   FishPricing.PricePercent=200;
   if(FishPricing.Compute(f,i,cm,g,FishPricing.AgeFromProgress(f,t),1,1,1,1,true)!=price)throw new Exception("standard price");
   if(FishPricing.Compute(f,i,cm,g,FishPricing.AgeFromProgress(f,t),1,1,1,1)!=2*price)throw new Exception("price");
   FishPricing.PricePercent=100;
   if(price<=prev||rate<=last||rate>95||(FishPricing.IsArtificialFish(f)?FishPricing.PoolWeight(f)!=0:FishPricing.PoolWeight(f)<=0))throw new Exception(f.Id);
   last=rate;prev=price;
   Console.WriteLine($"{f.Name},{f.Id},{100.0*FishPricing.PoolWeight(f)/sum:F4},{grades[i]},{odds[i]/100.0:F2},{cm:F1},{g},{price},{f.MinSize},{f.MaxSize},{FishPricing.WildLength(f,i,FishPricing.LengthAt(f,1,old),1):F1},{rate},{rate*10},{kind}");
  }
 }
}
}}
"""
with tempfile.TemporaryDirectory(dir=b/'.build-cache') as d:
 d=Path(d)
 (d/'Program.cs').write_text(code,encoding='utf8')
 for n in ['FishPricing','generated/FishData.g']:(d/Path(n+'.cs').name).write_text(src(n),encoding='utf8')
 (d/'Model.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost></PropertyGroup></Project>')
 os.environ['DOTNET_CLI_HOME']=str(b/'.build-cache')
 subprocess.run(['dotnet','build','-v:q'],cwd=d,check=True)
 out=subprocess.check_output(['dotnet','bin/Debug/net10.0/Model.dll'],cwd=d).decode('utf8')
 assert len(out.splitlines())==856
 report.write_text(out,encoding='utf-8-sig',newline='\n')
 print(out.splitlines()[1],out.splitlines()[7])

