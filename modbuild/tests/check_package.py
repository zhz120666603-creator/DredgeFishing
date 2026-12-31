"""Check delivered zips with the local game's own ModScanner. Does not enable or install anything."""
import sys,os,zipfile,tempfile,subprocess,xml.etree.ElementTree as ET
from pathlib import Path
build=Path(__file__).resolve().parents[1];base=build.parent
cache=build/'.build-cache';cache.mkdir(exist_ok=True)
game=Path(r'E:\steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed')
source=r'''
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Xml.Linq;
using System.Collections.Generic;
class PackageTest{
 static void Main(string[] args){
  AssemblyLoadContext.Default.Resolving+=(ctx,name)=>{
   var p=Path.Combine(args[0],name.Name+".dll");
   return File.Exists(p)?ctx.LoadFromAssemblyPath(p):null;
  };
  var game=Assembly.LoadFrom(Path.Combine(args[0],"Assembly-CSharp.dll"));
  var checker=game.GetType("ModGameVersion");
  Console.WriteLine("Game "+checker.GetProperty("Current").GetValue(null));
  foreach(var folder in args.Skip(1)){
    var man=XElement.Load(Path.Combine(folder,"manifest.xml"));
    string[] versions=man.Element("GameVersions").Elements("Version").Select(n=>n.Value).ToArray();
    if((bool)checker.GetMethod("NeedsWarning").Invoke(null,new object[]{versions}))throw new Exception("Incompatible GameVersions declaration");
    var dlls=man.Element("Assemblies").Elements("Assembly").Select(n=>Path.Combine(folder,n.Value)).ToArray();
    var caps=man.Element("Capabilities").Elements("Capability").Select(n=>n.Value).ToList();
    if(dlls.Length!=1||!File.Exists(dlls[0])||Directory.GetFiles(folder,"*.dll",SearchOption.AllDirectories).Length!=1)throw new Exception("Assembly list");
    var scan=game.GetType("ModScanner").GetMethod("Scan");
    // Outside Unity its Managed directory isn't the host runtime. Supply the actual game references.
    var references=Directory.GetFiles(args[0],"*.dll").Concat(dlls).Select(f=>Path.GetFileNameWithoutExtension(f)).ToArray();
    var result=scan.Invoke(null,new object[]{dlls,references,folder,false});
    object Field(string id)=>result.GetType().GetField(id).GetValue(result);
    var used=(IEnumerable<string>)Field("Capabilities");
    var missing=(IEnumerable<string>)game.GetType("ModCapability").GetMethod("Undeclared").Invoke(null,new object[]{used,caps});
    var hard=((System.Collections.IList)Field("HardFlags")).Count;
    Console.WriteLine(Path.GetFileName(Path.GetDirectoryName(folder))+" "+man.Element("ModVersion").Value+" methods="+Field("MethodsScanned")+" error="+Field("Error")+" flags="+hard+" used="+string.Join(",",used)+" missing="+string.Join(",",missing));
    if(hard>0)Console.WriteLine(result.GetType().GetMethod("FormatFindings").Invoke(result,new object[]{6}));
    if(hard>0||Field("Error")!=null||missing.Any()||(int)Field("MethodsScanned")==0) Environment.ExitCode=1;
  }
 }
}
'''
ver=sys.argv[1] if len(sys.argv)>1 else ET.parse(build/'DredgeFishing/manifest.xml').findtext('ModVersion')
addon='--nextwatch' in sys.argv
folder='NextWatch' if addon else 'DredgeFishing'
prefix='深空暗涌-替夜-' if addon else '深空暗涌-'
env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_NOLOGO='1',DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='0',NuGetAudit='false')
with tempfile.TemporaryDirectory(dir=cache) as tmp:
 d=Path(tmp)
 folders=[]
 for platform in ('电脑版','手机版'):
  p=next((base/'成品').rglob(prefix+platform+'-v'+ver+'.zip'))
  dest=d/platform
  with zipfile.ZipFile(p) as z:
   assert z.testzip() is None
   assert all(n.startswith(folder+'/') and '..' not in n and '\\' not in n for n in z.namelist())
   z.extractall(dest)
  folders.append(str(dest/folder))
 (d/'Check.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
 (d/'Program.cs').write_text(source,encoding='utf8')
 subprocess.run(['dotnet','build',str(d/'Check.csproj'),'-v:q'],env=env,check=True)
 raise SystemExit(subprocess.run(['dotnet',str(d/'bin/Debug/net10.0/Check.dll'),str(game),*folders],env=env).returncode)
