
from pathlib import Path
from collections import Counter
import subprocess,tempfile,re
from PIL import Image
root=Path(__file__).resolve().parents[1]
def block(s, marker):
    start=s.index(marker)
    b=s.index("{",start); depth=0
    for i in range(b,len(s)):
        if s[i]=="{": depth+=1
        if s[i]=="}":
            depth-=1
            if not depth: return s[start:i+1]
    raise AssertionError(marker)
stubs=r'''
using System;
class Input { public static bool Esc; public static bool GetKeyDown(KeyCode key)=>Esc; }
enum KeyCode { Escape }
class Panel { public bool activeInHierarchy; }
class AdvCalendarUIManager {
 public static AdvCalendarUIManager Instance; public Panel UIPanel=new Panel(); public int Closed;
 public void CloseUI(){Closed++; UIPanel.activeInHierarchy=false;}
}
class TMP_FontAsset { public object material=new object(); }
class TextMeshProUGUI { public TMP_FontAsset font; public object fontSharedMaterial; }
class FontLoader {
 public static FontLoader Instance=new FontLoader();
 public TMP_FontAsset simplifiedChineseFont=new(), japaneseFont=new(), koreanFont=new(), notoSans_Bold=new(), notoSans_Normal=new();
}
class Loc {public static string CurrentLanguage;}
class FishExtraUi {public static TMP_FontAsset ResolveFont(bool bold)=>new();}
class Test {
 static bool BackConsumed, Overlay;
 static bool HasOverlay()=>Overlay;
 static void ConsumeBack()=>BackConsumed=true;
'''
test=r'''
 static void C(bool condition,string message){if(!condition)throw new Exception(message);}
 static void Main(){
  var cal=AdvCalendarUIManager.Instance=new AdvCalendarUIManager();
  Input.Esc=true; Overlay=true; bool result=false;
  C(!Dispatch(ref result)&&result&&!OpenMenu(),"manual first");
  Overlay=false; BackConsumed=true; result=false;
  C(!Dispatch(ref result)&&result&&!OpenMenu(),"manual closed before dispatcher");
  BackConsumed=false; cal.UIPanel.activeInHierarchy=true;
  C(!Dispatch(ref result)&&result&&cal.Closed==1,"calendar closes");
  C(!OpenMenu()&&cal.Closed==1,"same frame does not open native menu twice");
  BackConsumed=false; C(Dispatch(ref result)&&OpenMenu(),"ordinary ESC unaffected");
  cal.UIPanel.activeInHierarchy=true; C(!OpenMenu()&&cal.Closed==2,"direct menu path");
  Input.Esc=false; BackConsumed=false; C(OpenMenu(),"ordinary menu button unaffected");
  var fonts=FontLoader.Instance;
  var fallback=new TextMeshProUGUI{font=fonts.notoSans_Bold,fontSharedMaterial=new object()};
  foreach(var x in new[]{("zh",fonts.simplifiedChineseFont),("ja",fonts.japaneseFont),("ko",fonts.koreanFont),("de",fonts.notoSans_Bold),("en",fonts.notoSans_Bold),("ru",fonts.notoSans_Bold),("es",fonts.notoSans_Bold),("fr",fonts.notoSans_Bold),("pl",fonts.notoSans_Bold)}){
   Loc.CurrentLanguage=x.Item1;
   var label=new TextMeshProUGUI{font=fonts.notoSans_Bold,fontSharedMaterial=fallback.fontSharedMaterial};
   SetCalendarFont(label,true,fallback);
   C(label.font==x.Item2 && label.fontSharedMaterial==x.Item2.material,"language font+matching material "+x.Item1);
  }
  Console.WriteLine("PASS native escape dispatch (7 scenarios), language font/material (9 locales)");
 }
}
'''
for pc in (root/"DredgeFishing", root/"DredgeFishing-Mobile"):
    esc=(pc/"FishExtraRuntime.cs").read_text(encoding="utf-8-sig")
    font=(pc/"StatusSanityBar.cs").read_text(encoding="utf-8-sig")
    guide=(pc/"ForgeGuide.cs").read_text(encoding="utf-8-sig")
    assert 'HarmonyPatch(typeof(StoreUIManager), nameof(StoreUIManager.ResolveEscape))' in esc
    assert 'HarmonyPatch(typeof(EscapeUIManager), nameof(EscapeUIManager.OpenEscapeMenu))' in esc
    dispatch=block(esc,"private static bool Prefix(ref bool __result)" if False else "internal static class NativeEscapeDispatchPatch")
    dispatch=block(dispatch,"private static bool Prefix(ref bool __result)").replace("private static bool Prefix","static bool Dispatch")
    menu=block(block(esc,"internal static class NativeEscapeMenuPatch"),"private static bool Prefix()").replace("private static bool Prefix","static bool OpenMenu")
    code=stubs+dispatch+menu+block(font,"private static void SetCalendarFont")+test
    assert 'SetCalendarFont(t, bold, style);' in font
    assert 'mgr.totalWealthTMP' not in font and 'mgr.currentCreditTMP' not in font
    assert 'if(Input.GetKeyDown(KeyCode.Escape)) FishExtraRuntime.ConsumeBack();' in guide
    with tempfile.TemporaryDirectory(prefix='ui60-',dir=root/'.build-cache') as tmp:
        t=Path(tmp)
        (t/'P.cs').write_text(code,encoding='utf8')
        (t/'P.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding='utf8')
        subprocess.run(['dotnet','build',str(t/'P.csproj'),'-c','Release','-v:q'],check=True)
        subprocess.run(['dotnet',str(t/'bin/Release/net10.0/P.dll')],check=True)
    for f in (pc/"EmbeddedAssets/Localization").glob("*.csv") if (pc/"EmbeddedAssets/Localization").exists() else (pc/"Localization").glob("*.csv"):
        line=next(x for x in f.read_text(encoding="utf-8-sig").splitlines() if x.startswith("tank.hint.aqua,"))
        assert r"\n" not in line and len(line)>36,f
    base=pc/"EmbeddedAssets/Textures"
    if not base.exists(): base=pc/"Textures"
    items=base/"Items"
    if not items.exists(): items=base
    egg=Image.open(items/"dredge_eel_roe.png").convert("RGBA")
    template=Image.open(items/"dredge_longfin_eel_roe.png").convert("RGBA")
    fert=Image.open(items/"dredge_eel_roe_fert.png").convert("RGBA")
    assert egg.size==(64,64) and egg.getchannel("A").tobytes()==template.getchannel("A").tobytes()
    assert len(egg.getcolors(1000))==8 and egg.tobytes()!=template.tobytes()
    assert set(egg.getdata()) <= set(fert.getdata())
    line=Image.open(items/"dredge_mat_spec_tiger_mackerel_ab_2.png").convert("RGBA")
    assert line.size==(64,64)
    x,y,X,Y=line.getbbox()
    assert 0.7 < (X-x)/(Y-y) < 1.3 and X-x<65 and Y-y<=58
    mod=(pc/"DredgeFishingMod.cs").read_text(encoding="utf-8-sig")
    assert 'TryRescaleSprite(loaded, key, width, grid, DredgeMaterials.CraftedOf(key) != null)' in mod
    assert 'TryRescaleSprite(loaded, r.RoeId, 1, grid)' in mod
    print(pc.name,"PASS same eel mask, sample palette, line aspect/footprint, selected craft filtering, 8 locale labels")

