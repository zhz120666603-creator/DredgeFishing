
"""Validate exact staged Workshop payloads, without enabling or installing mods."""
from pathlib import Path
import os,sys,tempfile,subprocess,hashlib,json
root=Path(__file__).resolve().parents[1]
game=Path(r'E:\steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed')
version=sys.argv[1] if len(sys.argv)>1 else "3.47.56"
release=root.parent/"\u53d1\u5e03"/("v"+version)/"\u6210\u54c1"/"\u5de5\u574a\u4e0a\u4f20-\u6df1\u7a7a\u6697\u6d8c"
cache=root/".build-cache";cache.mkdir(exist_ok=True)
source=r'''
using System;using System.IO;using System.Linq;using System.Reflection;using System.Runtime.Loader;using System.Xml.Linq;using System.Collections.Generic;
class Program{
 static void Main(string[] args){
  AssemblyLoadContext.Default.Resolving+=(ctx,n)=>{var p=Path.Combine(args[0],n.Name+".dll");return File.Exists(p)?ctx.LoadFromAssemblyPath(p):null;};
  var game=Assembly.LoadFrom(Path.Combine(args[0],"Assembly-CSharp.dll"));
  var version=game.GetType("ModGameVersion");
  Console.WriteLine("GameVersion "+version.GetProperty("Current").GetValue(null));
  foreach(var folder in args.Skip(1)){
   var man=XElement.Load(Path.Combine(folder,"manifest.xml"));
   var declared=man.Element("Assemblies").Elements("Assembly").Select(n=>n.Value).ToArray();
   var dlls=declared.Select(n=>Path.Combine(folder,n)).ToArray();
   if(dlls.Length!=1||!File.Exists(dlls[0])||Directory.GetFiles(folder,"*.dll",SearchOption.AllDirectories).Length!=1)throw new Exception("unlisted/missing dll");
   var caps=man.Element("Capabilities").Elements("Capability").Select(n=>n.Value).ToList();
   var versions=man.Element("GameVersions").Elements("Version").Select(n=>n.Value).ToArray();
   if((bool)version.GetMethod("NeedsWarning").Invoke(null,new object[]{versions}))throw new Exception("game version warning");
   var capType=game.GetType("ModCapability");
   if(caps.Any(c=>(bool)capType.GetMethod("IsRefused").Invoke(null,new object[]{c})))throw new Exception("refused declared capability");
   var refs=Directory.GetFiles(args[0],"*.dll").Concat(dlls).Select(Path.GetFileNameWithoutExtension).ToArray();
   var scan=game.GetType("ModScanner").GetMethod("ScanWithInactiveBuilds");
   object result=scan.Invoke(null,new object[]{dlls,refs,folder,false,Array.Empty<string>()});
   object F(string id)=>result.GetType().GetField(id).GetValue(result);
   var used=(IEnumerable<string>)F("Capabilities");
   var missing=(IEnumerable<string>)capType.GetMethod("Undeclared").Invoke(null,new object[]{used,caps});
   var hard=((System.Collections.IList)F("HardFlags")).Count;
   Console.WriteLine(Path.GetFileName(folder)+" v"+man.Element("ModVersion").Value+" id="+man.Element("ID").Value+" methods="+F("MethodsScanned")+" error="+F("Error")+" flags="+hard+" used="+string.Join(",",used)+" undeclared="+string.Join(",",missing));
   if(hard>0||F("Error")!=null||missing.Any()||(int)F("MethodsScanned")==0)Environment.ExitCode=1;
  }
 }
}
'''
with tempfile.TemporaryDirectory(dir=cache,prefix="workshop-activation-") as q:
 d=Path(q)
 (d/"Check.csproj").write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>')
 (d/"Program.cs").write_text(source,encoding="utf8")
 subprocess.run(["dotnet","build",str(d/"Check.csproj"),"-v:q"],check=True)
 subprocess.run(["dotnet",str(d/"bin/Debug/net10.0/Check.dll"),str(game),str(release/"pc"),str(release/"mobile")],check=True)
for name in ("pc","mobile"):
    files=[p for p in (release/name).rglob("*") if p.is_file()]
    print(name,"files",len(files),"bytes",sum(p.stat().st_size for p in files),"dllSHA",hashlib.sha256((release/name/"DredgeFishing.dll").read_bytes()).hexdigest())

