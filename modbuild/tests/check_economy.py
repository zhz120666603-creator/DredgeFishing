"""Economy review: real source slices in .NET stubs and deterministic data estimates; no Unity/game launch."""
import csv, math, json, os, re, subprocess, tempfile, random, statistics, sys
from pathlib import Path
build=Path(__file__).resolve().parents[1]
pc=build/'DredgeFishing'
source=(pc/'DredgeMaterials.cs').read_text(encoding='utf-8-sig')
machine=(pc/'DredgeCraftMachines.cs').read_text(encoding='utf-8-sig')
tide=(pc/'TideRoomState.cs').read_text(encoding='utf-8-sig')
def part(s,start,end):
    a=s.index(start)
    return s[a:s.index(end,a)]
tags='\n'.join(l for l in source.splitlines() if re.search(r'const string (?:OldSealedBoxId|ReworkBoxTag|BoxPlanTag|BoxRarePlanTag|BoxLegendPlanTag|ReworkBoxValueTag) ',l))
stubs=r"""
using System;
using System.Linq;
using System.Collections.Generic;
namespace UnityEngine {public static class Random {public static float value=>0.3f;public static int Range(int lo,int hi)=>lo;}}
namespace DredgeFishing {
public static class Mathf { public static int Max(int a,int b)=>Math.Max(a,b); }
public static class Debug { public static void LogWarning(string s)=>throw new Exception(s); }
public sealed class Tag {public object V;public Tag Enable()=>this;public void SetString(string s)=>V=s;public string GetString()=>(string)V;public void SetInt(int n)=>V=n;public int GetInt()=>(int)V;}
public class GameItem {public string identifier;public long unitValue;public Dictionary<string,Tag> Tags=new();public bool IsTag(string k)=>Tags.ContainsKey(k);public Tag GetTagReadonly(string k)=>Tags[k];public void ModifyTag(string k,Action<Tag> f){if(!Tags.ContainsKey(k))Tags[k]=new Tag();f(Tags[k]);}}
public static class DredgeCraftMachines {public static int ReworkBoxCurioValue(string s)=>88;}
public static class TideRoomState { public static int _sealedSinceRare,_sealedSinceLegend;public static void Save(){}
"""
pity=part(tide,'        public static void GetSealedBoxPity','        public static void AddBlessRefreshBonus')
materials=r"""
public static class DredgeMaterials {
public class MaterialDef {public string Id,UseGroup;public int Value;public bool Dedicated=true;}
public class CraftedDef {public string Id;public int Value;public bool DynamicPrice,Reworked=true;}
public static List<MaterialDef> DedicatedMaterials=Enumerable.Range(0,24).Select(i=>new MaterialDef{Id="m"+i,UseGroup="g"+i%4,Value=i<8?12:i<16?40:50}).ToList();
public static List<CraftedDef> ReworkedCrafted=new(){new CraftedDef{Id="common",Value=88,DynamicPrice=true},new CraftedDef{Id="dredge_craft_v2_sleeper_shield",Value=820},new CraftedDef{Id="dredge_craft_v2_abyss_crown",Value=980}};
public static MaterialDef MaterialOf(string s)=>DedicatedMaterials.FirstOrDefault(m=>m.Id==s);
public static CraftedDef CraftedOf(string s)=>ReworkedCrafted.FirstOrDefault(m=>m.Id==s);
"""
box=part(source,'        private sealed class BoxRewardPlan','        private static void DiscardLoot')
price=part(source,'        public static void SetReworkBoxValue','        private static void BindLoaded')
tests=r"""
static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
static GameItem NewBox(){var box=new GameItem{identifier=OldSealedBoxId,unitValue=450}; box.ModifyTag(ReworkBoxTag,t=>t.Enable().SetInt(1));return box;}
static int Peek(GameItem b){Check(ReadOrCreateReworkBoxPlan(b,out int r,out var plan)&&plan.Count>0,"valid plan");return r;}
static int Open(GameItem b){int r=Peek(b);TideRoomState.RecordSealedBoxResult(r);return r;}
public static void Main(){
 var a=NewBox();var b=NewBox();
 SetReworkBoxValue(a,96);Check(a.unitValue==96&&a.GetTagReadonly(ReworkBoxValueTag).GetInt()==96,"persist value");
 SetReworkBoxValue(b,400);Check(b.unitValue==400,"upper material total");
 var legacy=new GameItem{identifier=OldSealedBoxId,unitValue=450};SetReworkBoxValue(legacy,96);Check(legacy.unitValue==450&&!legacy.IsTag(ReworkBoxValueTag),"legacy price");
 TideRoomState._sealedSinceRare=9;TideRoomState._sealedSinceLegend=59;
 Check(Peek(a)==3&&Peek(b)==3&&TideRoomState._sealedSinceLegend==59,"two failed full-bag opens retain count");
 var naturalA=a.GetTagReadonly(BoxPlanTag).GetString();var naturalB=b.GetTagReadonly(BoxPlanTag).GetString();
 var legend=a.GetTagReadonly(BoxLegendPlanTag).GetString();
 Check(Peek(a)==3&&a.GetTagReadonly(BoxLegendPlanTag).GetString()==legend,"repeated failure does not reroll");
 Check(Open(a)==3&&TideRoomState._sealedSinceLegend==0,"first actual open consumes guarantee");
 Check(Open(b)==0&&TideRoomState._sealedSinceLegend==1,"second prepared box cannot duplicate guarantee");
 Check(a.GetTagReadonly(BoxPlanTag).GetString()==naturalA&&b.GetTagReadonly(BoxPlanTag).GetString()==naturalB,"natural plans remain stable");
 var c=NewBox(); var d=NewBox();TideRoomState._sealedSinceRare=9;TideRoomState._sealedSinceLegend=2;
 Check(Peek(c)==2&&Peek(d)==2&&TideRoomState._sealedSinceRare==9,"rare failed opens retain count");
 var rare=c.GetTagReadonly(BoxRarePlanTag).GetString();Check(Peek(c)==2&&c.GetTagReadonly(BoxRarePlanTag).GetString()==rare,"rare plan cached");
 Check(Open(c)==2&&Open(d)==0&&TideRoomState._sealedSinceRare==1,"rare guarantee once");
 Check(legacy.unitValue==450,"old price preserved");
 Console.WriteLine("PASS actual C# plan/price and pity slices: 10/60 guarantee single consumption, failed retries keep count and saved draws, old box price unchanged");
}
}}
"""
cache=build/'.build-cache';cache.mkdir(exist_ok=True)
env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',NuGetAudit='false')
with tempfile.TemporaryDirectory(dir=cache) as tmp:
    out=Path(tmp)
    (out/'Tests.cs').write_text(stubs+pity+'}\n'+materials+tags+'\n'+box+price+tests,encoding='utf-8')
    (out/'Tests.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>')
    subprocess.run(['dotnet','build',str(out/'Tests.csproj'),'-c','Release','-v:q'],env=env,check=True)
    subprocess.run(['dotnet',str(out/'bin/Release/net10.0/Tests.dll')],env=env,check=True)
assert 'item.IsTag(ReworkBoxTag) && item.IsTag(ReworkBoxValueTag)' in source
assert 'RecordSealedBoxResult(rarity)' in part(source,'        private static void OpenSealedBoxOnce','        private static int RollBoxRarity')
# Actual generated game data, recipe curves, and independent box loot Monte Carlo.
defs=(pc/'DredgeReworkData.g.cs').read_text(encoding='utf8')
def attrs(l): return {k:v.strip('"') for k,v in re.findall(r'(\w+)=("[^"]*"|[^, }]+)',l)}
mats=[attrs(l) for l in defs.splitlines() if 'new MaterialDef {' in l]
crafted=[attrs(l) for l in defs.splitlines() if 'new CraftedDef {' in l]
assert len(mats)==133 and len(crafted)==16
for m in mats:m['Value']=int(m['Value']);m['FarmNights']=int(m['FarmNights'])
byid={m['Id']:m for m in mats}; bygroup={}
for m in mats:bygroup.setdefault(m['UseGroup'],[]).append(m['Value'])
farm=sorted(m['Value']/m['FarmNights'] for m in mats if m['FarmNights'])
assert len(farm)==16
print(f'Farm gross material/day: {min(farm):.2f}–{max(farm):.2f}, median {statistics.median(farm):.2f}, total {sum(farm):.2f} across all 16 simultaneously productive adult fish, before feeding/maintenance.')
recipe={}
for line in machine.splitlines():
 if 'ProductId = "dredge_craft_v2_' not in line:continue
 rec=re.search(r'ProductId = "([^"]+)"',line)[1]
 recipe[rec]=re.findall(r'Spec\("([^"]+)", 1\)',line) or re.findall(r'Purpose\("([^"]+)"\)',line)
for c in crafted:
 r=recipe[c['Id']]
 if len(r)==3:
  cost=sum(byid[k]['Value'] for k in r); value=int(c['Value']); print(f"{c['Id'][16:]}: in {cost}, out {value}, base gross increment {value-cost}, collector {value*1.5:.0f} before negotiation/order")
 else:
  low=sum(min(bygroup[g]) for g in r);high=sum(max(bygroup[g]) for g in r)
  print(f"{c['Id'][16:]}: in {low}–{high}, out {low+48}–{high+48}, base +48")
rng=random.Random(3478)
def loot(r):
    lo,hi,count=[(12,39,rng.randint(4,6)),(40,79,rng.randint(3,5)),(40,79,rng.randint(2,3)),(50,146,rng.randint(3,5))][r]
    cost=0
    if r==2:
        rec=recipe[rng.choice([c['Id'] for c in crafted if c['DynamicPrice']=='true'])]
        cost=48+sum(rng.choice([v for v in bygroup[g] if 12<=v<=39]) for g in rec)
    elif r==3:cost=820 if rng.random()<.6 else 980
    pool=[m for m in mats if lo<=m['Value']<=hi]
    for _ in range(count):
        g=rng.choice(list(dict.fromkeys(m['UseGroup'] for m in pool)))
        pick=rng.choice([m for m in pool if m['UseGroup']==g]);cost+=pick['Value'];pool.remove(pick)
    return cost
means=[statistics.mean(loot(r) for _ in range(10000)) for r in range(4)]
rs=ls=0; counts=[0]*4
for _ in range(100000):
    x=rng.random()
    if ls>=59:r=3
    elif rs>=9:r=2 if x<10/12 else 3
    else:r=0 if x<.60 else 1 if x<.88 else 2 if x<.98 else 3
    counts[r]+=1;rs=0 if r>=2 else rs+1;ls=0 if r==3 else ls+1
print('Box per rarity mean base: '+', '.join(f'{m:.1f}' for m in means))
print('Box natural expected base '+str(round(sum(m*w for m,w in zip(means,(.6,.28,.1,.02))),1)))
print('Box expected with pity '+str(round(sum(m*n/100000 for m,n in zip(means,counts)),1))+'; actual simulated rarity shares '+str(counts))
print('Input 96–400 (at least two purposes; 8 pieces <=50); direct resale newly produced equals input, no guaranteed base spread; legacy box 450 retained.')
print('Fishing daily cast fee: 5=100, 10=300, 15=600, 30=1500, free casts still count; fishing EV model separate.')

# Fishing sensitivity model: current base table; approximate pre-negotiation fish prices and
# ordinary chest shell value (not contents); no luck, bag limits or special altar blessings.
# 100-credit start uses only 80% legal live-fish field recovery for funding.
from bisect import bisect_right
from itertools import accumulate
fish=[]
for line in (pc/'generated/FishData.g.cs').read_text(encoding='utf8').splitlines():
    if 'new FishRecord {' not in line:continue
    fields=dict(re.findall(r'(\w+)=("[^"]*"|[^, ]+)',line.split('Desc=')[0]))
    def number(k):return float(fields[k].rstrip('Lf'))
    fish.append(dict(id=fields['Id'].strip('"'),cells=int(number('SizeCells')),w=int(number('W')),h=int(number('H')),weight=int(number('Weight')),value=int(number('Value')),minSize=number('MinSize'),maxSize=number('MaxSize'),aberr=fields['Aberration']=='true'))
assert len(fish)==237
# Current probabilities and prices come from compiled source, not duplicated formulas.
sys.path.insert(0,str(build/'tests'))
from pricing_samples import build_price_samples
pool_weights,senior_chances,price_bank=build_price_samples(pc,cache)
fish=[f for f in fish if pool_weights[f['id']]>0]
assert len(fish)==231
normal=[f for f in fish if not f['aberr']]
danger=set(re.findall(r'"(dredge_[a-z_]+)"',(pc/'FishingRiskRules.cs').read_text(encoding='utf8')))
normal_cum=list(accumulate(f['weight'] for f in normal))
grade_weights=[int(x) for x in re.search(r'GradeWeights = \{ ([\d, ]+) \}',(pc/'DredgeFishingMod.cs').read_text(encoding='utf-8-sig'))[1].split(',')]
assert len(grade_weights)==7 and sum(grade_weights)==10000
grade_cum=list(accumulate(grade_weights))
def choose(lst,cum):
    return lst[bisect_right(cum,rng.random()*cum[-1])]
def pool_weight(f):
    return pool_weights[f['id']]
print('Basic variant share',sum(pool_weight(f) for f in fish if f['aberr'])/sum(map(pool_weight,fish)))
def grade_price(f,g,large=False,lucky=False,relic=1):
    # mode 0 neutral; modes 1..4 select actual relic, large and lucky branches.
    mode=0 if relic==1 else 1+int(large)+2*int(lucky)
    senior=rng.random()<senior_chances[f['id']]
    return rng.choice(price_bank[(f['id'],g,mode,senior)])
ab_by_base={}
for f in fish:
    m=re.match(r'(.+)_ab_\d+$',f['id'])
    if m:ab_by_base.setdefault(m[1],[]).append(f)
chest_values=[20,50,100,150]; chest_cum=list(accumulate([50,28,16,6]))
treasure_values=[340,450,580,640,700,740,800,850,960,1040,1120,1220,1350]
treasure_cum=list(accumulate([100,85,70,56,58,54,50,46,42,38,35,30,22]))
def run_fishing(n,mode,hardcash=False):
    relic=mode=='relic'; abmul=6 if mode=='low-sanity' else 1
    cum=list(accumulate(pool_weight(f)*(abmul if f['aberr'] else 1) for f in fish))
    samples=[]; immediate=[]; casts=[]; injuries=0
    for _ in range(10000):
      cash=100 if hardcash else 10**9; cost=0; gross=0; recyclable=0; altar=False; done=0
      for i in range(n):
        fee=20 if i<5 else 40 if i<10 else 60
        if relic:fee=0 if i==0 or rng.random()<.2 else fee-2
        if cash<fee:break
        cash-=fee;cost+=fee;done+=1
        m=1.2 if relic else 1
        if rng.random()<.06*m:gross+=choose(chest_values,chest_cum);continue
        if rng.random()<.05*m:gross+=80;continue
        if rng.random()<.005:gross+=choose(treasure_values,treasure_cum);continue
        if not altar and rng.random()<.004:altar=True;continue # altar base 0
        if rng.random()<.08:gross+=28 if rng.random()<.4 else 12;continue
        if not(relic and i==0) and rng.random()<.03:
          if not(relic and rng.random()<.5):gross+=10;continue # ordinary junk approximate nominal
          forcefish=True
        else:forcefish=False
        if not forcefish and rng.random()<.2:gross+=max(1,round(choose(normal,normal_cum)['value']*.25));continue
        f=choose(fish,cum);lucky=False
        if relic and rng.random()<.08 and not f['aberr']:
          if f['id'] in ab_by_base:f=rng.choice(ab_by_base[f['id']])
          else:lucky=True
        if f['aberr']:tier=3
        elif f['id'] in danger or f['cells']>=8:tier=2
        elif 'crab' in f['id'] or 'lobster' in f['id']:tier=1
        else:tier=0 if f['cells']<=2 else 1
        minor,major=[(2,0),(4,1),(7,2),(10,3)][tier]
        extra=max(0,i+1-5); minor=min(20,minor+extra); major=min(5,major+.25*extra) if major else 0
        if rng.random()<(minor+major)/100:injuries+=1;break
        g=7 if f['aberr'] else bisect_right(grade_cum,rng.random()*grade_cum[-1])
        if relic and g<7:g=min(6,max(2,g)+(1 if rng.random()<.12 else 0))
        value=grade_price(f,g,relic and rng.random()<.12,lucky,(1.05*(1.05 if f['aberr'] else 1)) if relic else 1)
        gross+=value; got=int(value*.8); cash+=got; recyclable+=got
      samples.append(gross-cost);immediate.append(recyclable-cost);casts.append(done)
    return (round(statistics.mean(samples),1),round(statistics.median(samples),1),round(sorted(samples)[9000],1),round(sum(v<0 for v in samples)/100,1),round(statistics.mean(immediate),1),round(statistics.mean(casts),1),round(injuries/100,1))
print("Fishing estimates with compiled source price samples per attempted daily target: mode/target, nominal mean/median/P90/loss%, fish-only immediate cash mean, actual casts, injured%; assume neutral luck (no bad-luck misses, no lucky injury protection), no chest loot/opening, no minigame/blessings, no healing; low-sanity multiplier held fixed and ignores rehab, advanced relic assumes max equipment Lv5.")
for mode in ('fresh','low-sanity','relic'):
    for n in (5,10,15,30):print(mode,n,run_fishing(n,mode))
print('fresh 100-credit start, attempted 5/10/15/30, only recyclable fish add same-day cash',*[run_fishing(n,'fresh',True) for n in (5,10,15,30)],sep='\n')
