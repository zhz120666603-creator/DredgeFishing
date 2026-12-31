from pathlib import Path
import subprocess,tempfile
root=Path(__file__).resolve().parents[1]
def block(s,marker):
 i=s.index(marker); b=s.index("{",i); n=0
 for j in range(b,len(s)):
  n+=(s[j]=="{")-(s[j]=="}")
  if not n:return s[i:j+1]
 raise AssertionError(marker)
for app in ['DredgeFishing','DredgeFishing-Mobile']:
 s=(root/app/'TooltipSafety.cs').read_text(encoding='utf-8-sig')
 guard=block(s,'internal static class InjectorDebugTooltipGuard')
 code=r'''
using System;
using System.Collections.Generic;
class RichTextBuilder {public List<string> Rows=new();}
class GameItem {public bool IsInjector,Throw; public bool IsTag(string tag){if(Throw)throw new NullReferenceException();return tag=="INS_INJECTOR_TAG"&&IsInjector;}}
class PlayerStore {public static PlayerStore Instance; public bool devMode;}
class Program {
'''+block(guard,'private static bool Prefix')+'\n'+block(guard,'private static Exception Finalizer')+r'''
static void Check(bool b){if(!b)throw new Exception("assertion failed");}
static void Full(GameItem item,bool injectedFault,bool expectDebug) {
 var b=new RichTextBuilder();
 b.Rows.Add("name");b.Rows.Add("category");b.Rows.Add("estimated value");
 try {if(Prefix(b,item)){
      if(injectedFault)throw new NullReferenceException();
      b.Rows.Add("developer issue indicator");
 }}catch(Exception e){var ex=Finalizer(e);if(ex!=null)throw ex;}
 b.Rows.Add("description");b.Rows.Add("source");
 Check(b.Rows.Count==(expectDebug?6:5));Check(b.Rows.Contains("estimated value"));Check(b.Rows.Contains("category"));Check(b.Rows.Contains("source"));
}
static void Main(){
 var b=new RichTextBuilder();var plain=new GameItem();var injector=new GameItem{IsInjector=true};
 PlayerStore.Instance=null;Check(!Prefix(b,plain));Check(!Prefix(b,injector));
 PlayerStore.Instance=new PlayerStore{devMode=false};Check(!Prefix(b,plain));Check(!Prefix(b,injector));
 PlayerStore.Instance.devMode=true;Check(!Prefix(b,plain));Check(Prefix(b,injector));
 Check(!Prefix(null,injector));Check(!Prefix(b,null));Check(!Prefix(b,new GameItem{Throw=true}));
 Check(Finalizer(new NullReferenceException())==null);Check(Finalizer(null)==null);
 var unexpected=new InvalidOperationException();Check(ReferenceEquals(unexpected,Finalizer(unexpected)));
 Full(plain,true,false);Full(injector,false,true);Full(injector,true,false);
 Console.WriteLine("PASS ordinary items skip developer-only injector helper, real debug path retained, NRE isolated, full item rows survive");
}}
'''
 with tempfile.TemporaryDirectory() as d:
  p=Path(d);(p/'test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
  (p/'Program.cs').write_text(code,encoding='utf-8')
  subprocess.run(['dotnet','run','--project',str(p/'test.csproj'),'-v','q'],check=True)
 print(app, 'PASS')

