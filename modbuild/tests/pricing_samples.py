"""Compile current FishPricing + generated FishData and the numeric slices of the
actual FinalizeCatch path. Economic-flow tests remain an approximation of cast/item/
injury rules, but do not independently reimplement fish odds, age, length or price.
A fixed sample bank stratifies senior status to preserve the very small wild tail.
"""
from array import array
from pathlib import Path
import os, subprocess, tempfile

_STUBS=r"""
using System;
using System.Linq;
using System.Globalization;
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
}
public static class Random {
 private static System.Random rng=new System.Random(34714);
 public static float value=>(float)rng.NextDouble();
 public static float Range(float lo,float hi)=>lo+(hi-lo)*value;
}}
namespace DredgeFishing {
"""
_MAIN=r"""
static void Main(){
 Console.OutputEncoding=System.Text.Encoding.UTF8;
 CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
 const int n=384;
 foreach(var f in FishData.All){
  int pw=FishPricing.PoolWeight(f);
  Console.WriteLine("F\t"+f.Id+"\t"+pw+"\t"+FishPricing.SeniorChance(f).ToString("R"));
  if(pw<=0)continue;
  for(int g=f.Aberration?7:0;g<=(f.Aberration?7:6);g++){
   for(int mode=0;mode<5;mode++){
    bool relic=mode>0, large=relic&&((mode-1)&1)!=0, lucky=relic&&((mode-1)&2)!=0;
    for(int se=0;se<2;se++){
     long[] a=new long[n];for(int i=0;i<n;i++)a[i]=Sample(f,g,large,se==1,relic,lucky);
     Console.WriteLine("P\t"+f.Id+"\t"+g+"\t"+mode+"\t"+se+"\t"+string.Join(",",a));
    }
   }
  }
 }
}
}}
"""
def build_price_samples(pc:Path,cache:Path):
    def read(name):return (pc/name).read_text(encoding="utf-8-sig")
    fishmod=read("DredgeFishingMod.cs")
    meats=read("FishMeats.cs")
    def slice_(s,a,b):
        i=s.index(a)
        return s[i:s.index(b,i)]
    enum=slice_(meats,"public enum MeatKind","    public sealed class MeatDef")
    body=slice_(fishmod,"float p = FishPricing.SizeQuantile(grade, UnityEngine.Random.value);",'item.ModifyTag("DREDGE_CM_TAG"')
    # Condition on the real senior probability instead of hoping an extremely rare
    # tail appears in a small sample bank; the actual remaining numeric path stays exact.
    senior_line="bool senior = fromCatch && UnityEngine.Random.value < FishPricing.SeniorChance(f);"
    assert body.count(senior_line)==1,"FinalizeCatch senior logic changed; update stratification"
    body=body.replace(senior_line,"bool senior = forceSenior;")
    factors=slice_(fishmod,"float qualityFactor = 0.92f + 0.16f * Mathf.Clamp01(quality);","SetFloatTag(item, FishPricing.QualityTag")
    driver=_STUBS+enum+r"""
class PricingSamples {
 static class TideRoomState {
  public static bool Relic;
  public static bool IsActive(string id)=>Relic&&(id=="emblem"||id=="conch");
 }
 static long Sample(FishRecord f,int grade,bool large,bool forceSenior,bool relic,bool lucky){
  FishPricing.WeightStages(f,out int wMin,out _,out _,out int wMax);
  bool fromCatch=true,maxSize=false,goldScale=false,goldenTouch=false,luckyStrike=false;
  float quality=.5f; TideRoomState.Relic=relic;
"""+body+factors+r"""
  return FishPricing.Compute(f,grade,cm,Mathf.RoundToInt(grams*sizeMul),age,qualityFactor,variance,luckyBonus,relicMul);
 }
"""+_MAIN
    cache.mkdir(exist_ok=True)
    env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_CLI_TELEMETRY_OPTOUT="1",DOTNET_NOLOGO="1",NuGetAudit="false")
    with tempfile.TemporaryDirectory(dir=cache) as td:
        t=Path(td)
        (t/"Program.cs").write_text(driver,encoding="utf-8")
        for name in ("FishPricing.cs","generated/FishData.g.cs"):
            (t/Path(name).name).write_text(read(name),encoding="utf-8")
        (t/"PricingSamples.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>')
        subprocess.run(["dotnet","build","-c","Release","-v:q"],cwd=t,env=env,check=True)
        stream=subprocess.check_output(["dotnet","bin/Release/net10.0/PricingSamples.dll"],cwd=t,env=env).decode("utf-8")
    weights={}; senior={}; bank={}
    for line in stream.splitlines():
        parts=line.split("\t")
        if parts[0]=="F":
            _,id_,weight,chance=parts
            weights[id_]=int(weight);senior[id_]=float(chance)
        elif parts[0]=="P":
            _,id_,g,mode,se,values=parts
            bank[(id_,int(g),int(mode),bool(int(se)))]=array("q",map(int,values.split(",")))
        else:raise AssertionError(line[:100])
    count=len(weights); excluded=[k for k,v in weights.items() if v==0]
    assert count==236 and len(excluded)==6 and all("_mut_" in x for x in excluded)
    assert len(bank)==(854-6)*5*2 and all(len(a)==384 and min(a)>0 for a in bank.values())
    print(f"PASS compiled real FishPricing/FinalizeCatch numeric samples: {count} species, {len(excluded)} wild-excluded artificial fish, {len(bank)*384} prices, exact current odds and senior probabilities.")
    return weights,senior,bank
