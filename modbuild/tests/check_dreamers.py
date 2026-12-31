"""Offline test: use the game's decompiled day loop and the addon hook with stub records."""
from pathlib import Path
import os,tempfile,subprocess
b=Path(__file__).resolve().parents[1]
p=b/'DredgeFishing/NextWatch'
game=(b/'_decomp_all/StoreStation.cs').read_text('utf-8-sig')
s=(p/'Politics.cs').read_text('utf8')
code="""using System;
using System.Collections.Generic;
using NextWatch;
class StoreReputation{public string factionId,factionDisplay; public int actionCooldown,strength,influence,maxInfluence;}
class PlayerStore{
 public static PlayerStore Instance=new PlayerStore();
 public List<StoreReputation> storeReputations=new List<StoreReputation>();
}
class Daily {
 static Plot P=new Plot{part=7,rep=30};
 static string T(string id)=>id;
 static int Day=10;
"""+s[s.index('        internal sealed class Tick'):s.index('    static Dialogue Council')].rstrip()[:-1]+game[game.index('public void HandleFaction'):game.index('public void HandleOrder')]+"""
 static void Main(){
  var list=PlayerStore.Instance.storeReputations;
  var old=new StoreReputation{strength=2};
  list.Add(old);
  void Run(bool fail=false){
   Prefix(out var state);
   if(!fail)new Daily().HandleFaction();
   Finalizer(state,fail?new Exception():null);
   if(list.Count!=1||list[0]!=old)throw new Exception("leaked faction");
  }
  Run(true);Run();Run();
  if(P.influence!=3||old.influence!=4)throw new Exception("duplicate tick");
  Day++;Run();P.mandate=1;
  if(!P.Order(2))throw new Exception("dispatch");
  for(int i=0;i<3;i++){Day++;Run();}
  if(!P.Order(2)||P.Ally()!=2)throw new Exception("alliance");
  Console.WriteLine("PASS vanilla day tick, duplicate, exception cleanup, alliance");
 }
}"""
cache=b/'.build-cache'
with tempfile.TemporaryDirectory(dir=cache) as d:
 d=Path(d)
 (d/'Program.cs').write_text(code,encoding='utf8')
 (d/'Plot.cs').write_bytes((p/'Plot.cs').read_bytes())
 (d/'Run.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
 subprocess.run(['dotnet','run','--project',str(d/'Run.csproj')],check=True,env=dict(os.environ,DOTNET_CLI_HOME=str(cache),NuGetAudit='false'))
