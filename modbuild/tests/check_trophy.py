from pathlib import Path
import os,subprocess
base=Path(__file__).resolve().parents[1]
out=base/'.build-cache/trophy-test'
out.mkdir(exist_ok=True,parents=True)
(out/'test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost></PropertyGroup></Project>')
def read(name): return (base/'DredgeFishing'/name).read_text('utf8')
def method(s,key):
 a=s.index(key)
 b=s.index('{',a)
 level=1
 while level:
  b+=1
  level+=(s[b]=='{')-(s[b]=='}')
 return s[a:b+1]
s=read('CodexBook.cs')
code="""using System;using System.Globalization;using System.Text;using System.Collections.Generic;
class Mathf {public static float Round(float v)=>MathF.Round(v); public static int Clamp(int v,int a,int b)=>Math.Clamp(v,a,b);public static int Max(int a,int b)=>Math.Max(a,b);public static float Max(float a,float b)=>Math.Max(a,b);}
class Test{
static class Debug { public static void LogWarning(string x){throw new Exception(x);} }
static bool _dexLoaded=true;
static List<DexRecord> _dex=new();
static void RefreshFromBook(){}
static void FlushDexToBook(){}
""" +method(read('DredgeFishingMod.cs'),'public class DexRecord')+'\n'.join(method(s,k) for k in ['public static DexRecord FindRecord','internal static int TrophyTotal','public static void RecordCatch','static string SerializeDex','static void ParseDex'])+"""
static int Main(){
 ParseDex("a,12,40;");
 if(TrophyTotal!=0)return 1;
 RecordCatch("a",60,true); RecordCatch("a",50);RecordCatch("b",20,true);
 string raw=SerializeDex();_dex.Clear();ParseDex(raw);
 if(TrophyTotal!=2 || !FindRecord("a").maxTrophy || FindRecord("a").count!=14)return 2;
 RecordCatch("a",70);raw=SerializeDex();_dex.Clear();ParseDex(raw);
 if(TrophyTotal!=2 || FindRecord("a").maxTrophy || !FindRecord("b").maxTrophy)return 3;
 Console.WriteLine(raw);return 0;
}}
"""
(out/'Program.cs').write_text(code,encoding='utf8')
subprocess.run(['dotnet','run','--project',str(out/'test.csproj')],env=dict(os.environ,DOTNET_CLI_HOME=str(out.parent),NuGetAudit='false'),check=True)

