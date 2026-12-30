from pathlib import Path
import tempfile,os,subprocess,re
b=Path(__file__).resolve().parents[1]
pc=b/'DredgeFishing'
def src(n):return (pc/(n+'.cs')).read_text('utf-8-sig')
m=src('FishMeats')
def part(x,y):return m[m.index(x):m.index(y,m.index(x))]
weights=list(map(int,re.search(r'GradeWeights = \{ ([\d, ]+) \}',src('DredgeFishingMod'))[1].split(',')))
assert sum(weights)==10000 and len(weights)==7 and min(weights)>0
code="""using System;
using System.Collections.Generic;
using System.Linq;
using DredgeFishing;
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
static void Main(){
 var all=FishData.All;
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
   if(price<=prev||rate<=last||rate>95||FishPricing.PoolWeight(f)<=0)throw new Exception(f.Id);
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
 assert len(out.splitlines())==855
 (b.parent/'设计/逐鱼价格与出肉-v3.47.14.csv').write_text(out,encoding='utf-8-sig',newline='\n')
 print(out.splitlines()[1],out.splitlines()[7])

