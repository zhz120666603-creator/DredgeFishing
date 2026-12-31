"""Test real PickKind + default migration code, probabilities and chest price paths."""
from pathlib import Path
import re, subprocess, tempfile, json
root=Path(__file__).resolve().parents[1]
def method(s, name):
    m=re.search(r"(?:public|internal) static \w+ "+name+r"\(",s)
    assert m, name
    b=s.index("{",m.end()); depth=0
    for i in range(b,len(s)):
        if s[i]=="{":depth+=1
        elif s[i]=="}":
            depth-=1
            if depth==0:return s[m.start():i+1]
    raise AssertionError(name)
for folder in ["DredgeFishing","DredgeFishing-Mobile"]:
    d=root/folder
    s=(d/"SeaChests.cs").read_text("utf-8-sig")
    f=(d/"DredgeFishingMod.cs").read_text("utf-8-sig")
    assert 'Kind = "wood"' in s
    defs=re.findall(r'Kind = "(\w+)", Id = "[^"]+", Sprite = "[^"]+",\s*Value = (\d+), Weight = (\d+),',s)
    version=re.search(r"<ModVersion>(.*?)</ModVersion>",(d/"manifest.xml").read_text("utf-8-sig")).group(1)
    weights=[520,250,170,50,10] if tuple(map(int,version.split("."))) >= (3,47,55) else [600,250,100,40,10]
    steps=[-25,0,15,8,2] if tuple(map(int,version.split("."))) >= (3,47,56) else [-8,0,5,3,0]
    expected_expr=",".join(f"{w}+level*({step})" for w,step in zip(weights,steps))
    base=[(k,"100",str(w)) for k,w in zip(["wood","stone","silver","gold","aberrant"],weights)]
    assert defs==base, defs
    chance=0.05 if tuple(map(int,version.split("."))) >= (3,47,55) else 0.03
    assert [int(x) for x in re.findall(r'MaxItemValue = (\d+), Theme',s)]==[100,250,500,1000,1500]
    assert "item.unitValue = def.Value;" in s and "chest.unitValue = def.Value;" in s and "it.unitValue = def.Value;" in s and "if (!locked) it.unitValue" not in s
    assert "LockHelper.InitLockedContainerItem(item, LockId, inv);\n            RestoreValue(item);" in s
    assert "cfg.chestChance = NormalizeChestChance(cfg.chestChance);" in f
    assert "public float chestChance = DefaultChestChance;" in f
    assert json.loads((d/"fishing_config.json").read_text("utf-8-sig"))["chestChance"]==chance
    default=re.search(r'public const float DefaultChestChance = [\d.]+f;',f).group()
    code=r"""
using System;
using System.Collections.Generic;
class ChestDef {public string Kind; public int Weight;}
static class ToolData {public static (int MaxLevel,int Other) Basket=(5,0);}
static class UnityEngine {public static class Random{
 public static int Roll;
 public static int Range(int a,int b){if(a!=0||b!=1000)throw new Exception("total="+b);return Roll;}
}}
static class FishingConfig {"""+default+r"""}
class Test {
static ChestDef[] All={"""+",".join('new ChestDef{Kind="'+k+'",Weight='+w+'}' for k,v,w in defs)+r"""};
"""+method(s,"PickKind")+method(f,"NormalizeChestChance")+r"""
static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
static void Main(){
 for(int lvl=-2;lvl<=8;lvl++){
  int level=Math.Clamp(lvl,0,5);
  int[] expected={"""+expected_expr+r"""};
  int[] actual=new int[5];
  for(int r=0;r<1000;r++){UnityEngine.Random.Roll=r;actual[Array.IndexOf(All,PickKind(lvl))]++;}
  for(int i=0;i<5;i++) Check(actual[i]==expected[i],"tier "+i+" level "+lvl);
  Console.WriteLine("level "+lvl+": "+string.Join("/",actual));
 }
 foreach(float f in new float[]{0f,-1f,1.1f,float.NaN,float.PositiveInfinity,.06f,.03f})
  Check(NormalizeChestChance(f)==FishingConfig.DefaultChestChance,"default migration");
 Check(NormalizeChestChance(.02f)==.02f && NormalizeChestChance(.10f)==.10f,"custom config");
}}
"""
    with tempfile.TemporaryDirectory() as td:
        p=Path(td)
        (p/"test.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework></PropertyGroup></Project>')
        (p/"Program.cs").write_text(code)
        subprocess.run(["dotnet","run","--project",str(p/"test.csproj"),"-c","Release"],check=True)
    print(folder, "11000 exact rolls, config migration, shell value/caps passed",flush=True)
