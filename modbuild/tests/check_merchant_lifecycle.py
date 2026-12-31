"""Compile the actual merchant entry points with a lifecycle-faithful native stub."""
from pathlib import Path
import re, subprocess, tempfile, os

root = Path(__file__).resolve().parents[1]
merchant = (root / "DredgeFishing/DredgeMerchant.cs").read_text(encoding="utf-8-sig")

def extract(name, optional=False):
    match = re.search(r"(?:public|private|internal)\s+static\s+[\w<>]+\s+" + name + r"\s*\(", merchant)
    if not match:
        if optional: return ""
        raise AssertionError(name)
    start = match.start()
    at = merchant.index("{", match.end())
    depth = 0
    for i in range(at, len(merchant)):
        if merchant[i] == "{": depth += 1
        elif merchant[i] == "}":
            depth -= 1
            if depth == 0: return merchant[start:i+1]
    raise AssertionError(name)

stubs = r'''
using System;
using System.Collections.Generic;
static class Debug {
    public static List<string> Warnings=new();
    public static void Log(object s) {}
    public static void LogWarning(object s) {Warnings.Add(s.ToString());}
}
class NewGameData { public static NewGameData Instance; public bool isInMainMenu=true; }
class PlayerStore {
    public static PlayerStore Current;
    public static int InstanceReads;
    public static bool HasInstance => Current!=null;
    // Native getter lazily creates PlayerStore, whose constructor touches NewGameData.Instance.
    public static PlayerStore Instance { get { InstanceReads++; if(Current==null) throw new NullReferenceException("main-menu lazy store creation"); return Current; } }
    public Dictionary<string,NetworkUpgrade> networkUpgrade = new();
    public Dictionary<long,StorePhoneClient> PhoneClientDict = new();
    public HashSet<string> Unlocked = new();
}
class NetworkUpgrade {
    public static bool IsUnlocked(string id) => PlayerStore.Instance.Unlocked.Contains(id);
}
static class NetworkUpgradeList { public static Dictionary<string,Action> UnlockActions = new(); }
static class ModHelper {
    public static int Registrations;
    public static void AddNetworkUpgrade(string modId,string id,int cost,string subtitle,Func<string> title,Func<string> desc,Action unlock,object tab,string icon,object prereq,int cooldown,Func<string> sub,Func<string> bought,bool recommended) {
        Registrations++;
        NetworkUpgradeList.UnlockActions[id] = unlock;
        var s=PlayerStore.Instance; // Same eager access as the installed game's RegisterModUpgrade.
        if(s.networkUpgrade!=null && !s.networkUpgrade.ContainsKey(id))s.networkUpgrade.Add(id,new NetworkUpgrade());
    }
}
static class PhoneClientList { public static Dictionary<string,object> DialogFuncs=new(); }
static class StoreClientListDict { public static Dictionary<string,Func<object>> storeClientDict=new(); public static void ClearDisplayNameCache(){} }
class StorePhoneClient {
    public enum PhoneState { Regular }
    public string displayName, locID, dialogFuncId;
    public int cooldownDuration,currentCooldown;
    public bool dialedBefore;
    public PhoneState phoneState;
}
static class Loc {public static string T(string s)=>s;}
static class DredgeFishingMod { public const string ModId="dredge_fishing"; }
class StoreUIManager { public static StoreUIManager Instance=new(); public void Notify(string s){} }
public static class DredgeMerchant {
    public const string NodeId="DREDGE_SPECIMEN_MERCHANT", ClientId="dredge_specimen_merchant", ClientLocId="name_dredge_merchant", PhoneDialogId="DredgeSpecimenMerchant";
    public const long PhoneNumber=74129;
    public const int NodeCost=600;
    private static bool _nodeRegistered;
    private static void HookPhoneDialog() => PhoneClientList.DialogFuncs[PhoneDialogId]=new object();
    private static object CreateStoreClient()=>new object();
'''
methods = ["TryGetReadyStore","EnsureRegistered","RegisterNode","OnNodeUnlocked","IsUnlocked","CreatePhoneClient","EnsurePhoneRegisteredIfUnlocked"]
body = "\n".join(extract(m, optional=(m=="TryGetReadyStore")) for m in methods)
tests = r'''
}
public static class Program {
    static void Assert(bool ok,string message) {if(!ok)throw new Exception(message);}
    public static int Main(){
        try { Run(); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
    static void Run(){
        DredgeMerchant.EnsureRegistered();
        Assert(PlayerStore.InstanceReads==0,"startup accessed lazy PlayerStore.Instance");
        Assert(Debug.Warnings.Count==0,"startup emitted warning");
        Assert(ModHelper.Registrations==0,"startup touched runtime node");
        Assert(PhoneClientList.DialogFuncs.ContainsKey(DredgeMerchant.PhoneDialogId),"static phone callback not registered");
        Assert(StoreClientListDict.storeClientDict.ContainsKey(DredgeMerchant.ClientId),"static customer factory not registered");
        Assert(!DredgeMerchant.IsUnlocked() && PlayerStore.InstanceReads==0,"menu unlock check accessed store");
        // Returning to menu may leave an old store instance temporarily alive.
        NewGameData.Instance=new NewGameData{isInMainMenu=true};
        PlayerStore.Current=new PlayerStore();
        DredgeMerchant.EnsureRegistered();
        Assert(ModHelper.Registrations==0,"menu stale store mutated");
        // Ready gameplay: register runtime node, do not expose locked merchant phone.
        NewGameData.Instance.isInMainMenu=false;
        DredgeMerchant.EnsureRegistered();
        var old=PlayerStore.Current;
        Assert(ModHelper.Registrations==1 && old.networkUpgrade.ContainsKey(DredgeMerchant.NodeId),"ready store did not get node");
        Assert(old.PhoneClientDict.Count==0,"locked merchant exposed phone");
        old.Unlocked.Add(DredgeMerchant.NodeId);
        DredgeMerchant.EnsurePhoneRegisteredIfUnlocked();
        DredgeMerchant.EnsureRegistered();
        Assert(old.PhoneClientDict.Count==1 && old.PhoneClientDict[DredgeMerchant.PhoneNumber].dialogFuncId==DredgeMerchant.PhoneDialogId,"unlocked phone missing/duplicate");
        old.PhoneClientDict[DredgeMerchant.PhoneNumber]=null;
        DredgeMerchant.EnsureRegistered();
        Assert(old.PhoneClientDict[DredgeMerchant.PhoneNumber]!=null,"null phone record");
        Assert(ModHelper.Registrations==1,"duplicate registration");
        // Different loaded save in the same process; cached static bool must not skip runtime node.
        PlayerStore.Current=new PlayerStore();
        DredgeMerchant.EnsureRegistered();
        Assert(ModHelper.Registrations==2 && PlayerStore.Current.networkUpgrade.ContainsKey(DredgeMerchant.NodeId),"switch save lost node");
        Assert(PlayerStore.Current.PhoneClientDict.Count==0 && old.PhoneClientDict.Count==1,"phone leaked across saves");
        Assert(Debug.Warnings.Count==0,"unexpected warnings");
        Console.WriteLine("PASS: menu/no lazy store, stale menu store, ready registration, locked/unlocked phone, idempotence, second save");
    }
}
'''
cache=root/'.build-cache'
cache.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(prefix='merchant-lifecycle-',dir=cache) as d:
    d=Path(d)
    (d/'Tests.cs').write_text(stubs+body+tests,encoding='utf8')
    (d/'Tests.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding='utf8')
    subprocess.run(['dotnet','build',str(d/'Tests.csproj'),'-c','Release','-v:q'],check=True)
    subprocess.run(['dotnet',str(d/'bin/Release/net10.0/Tests.dll')],check=True)
