"""Calendar tab lifecycle with production handlers and a small in-memory UI tree. No Unity rendering."""
import csv,os,subprocess,tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[1]
pc=root/'DredgeFishing'
s=(pc/'StatusSanityBar.cs').read_text('utf-8-sig')
native=(root/'_decomp_all/AdvCalendarUIManager.cs').read_text('utf-8-sig')
assert 'nameof(AdvCalendarUIManager.OnStatusButtonClicked)' not in s
assert 'nameof(AdvCalendarUIManager.OpenUI)' in s and 'nameof(AdvCalendarUIManager.OnAnySectionButtonClicked)' in s
for tab in ('Calendar','NightlyReport','Status'):
 assert 'OnAnySectionButtonClicked();' in native.split('public void On'+tab+'ButtonClicked()')[1].split('}')[0]
for lang in 'zh en de fr es pl ja ru'.split():
 rows=[r for r in csv.reader((pc/'EmbeddedAssets/Localization'/(lang+'.csv')).read_text('utf-8-sig').splitlines()) if r and r[0] in ['sanity.'+x for x in 'page today gain gain.body loss loss.body effect effect.body'.split()]]
 assert len(rows)==len(set(r[0] for r in rows))==8 and all(len(r)==2 and r[1] for r in rows)
 assert '17' in dict(rows)['sanity.today'].format(17,0,1.5)
code="""using System;
using System.Linq;
using System.Collections.Generic;
record struct Vector2(float x,float y){public static Vector2 zero=>new();public static Vector2 one=>new(1,1);}
record struct Vector3(float x,float y,float z);
record struct Color(float a,float b,float c,float d){public static Color white=>new();}
record struct Color32(int a,int b,int c,int d){public static implicit operator Color(Color32 c)=>new();}
enum TextAlignmentOptions{Center,MidlineLeft}
class Node {
 public string name,text; public bool activeSelf=true,enableWordWrapping,ignoreLayout;
 public Node parent; public List<Node> children=new(); public float fontSize; public Color color;
 public Node gameObject=>this; public Node transform=>this; public Node image=>this; public Node rectTransform=>this;
 public Node rect=>this;public float xMax=>width/2; public Vector2 center=>new(); public float width=200,height=48;
 public Vector2 anchorMin,anchorMax,pivot,sizeDelta,anchoredPosition,localScale;
 public Vector3 position; public object sprite,type; public Node targetGraphic;
 public Node onClick=>this;public Action click; public void AddListener(Action f)=>click+=f;
 public void SetActive(bool v)=>activeSelf=v;
 public Node Find(string id)=>children.FirstOrDefault(x=>x.name==id);
 public Node GetComponent<T>()=>typeof(T)==typeof(LayoutGroup)?null:this;
 public Node GetComponentInChildren<T>(bool all)=>children.FirstOrDefault();
 public Node AddComponent<T>()=>this;
 public Vector3 TransformPoint(Vector3 p)=>p;
}
class LayoutGroup{} class LayoutElement{} class Button{} class Image{}
class LayoutRebuilder{public static void ForceRebuildLayoutImmediate(Node n){}}
class FishExtraUi{
 public static Node Rect(string id,Node parent){var n=new Node{name=id,parent=parent};parent.children.Add(n);return n;}
 public static Node Image(string id,Node parent,Color c,bool ray=false)=>Rect(id,parent);
 public static void Place(Node n,params float[] args){}
 public static void FitLabel(Node t){}
}
class AdvCalendarUIManager{
 public Node statusButton=new(){parent=new()},statusSection=new(){parent=new()},totalWealthTMP,currentCreditTMP;
 public Color normalColor,selectedColor;
 public void OnAnySectionButtonClicked(){statusSection.SetActive(false);Run.Hide(this);}
}
class Loc{public static string T(string k,params object[] a)=>k+string.Join(",",a);}
class StoreStation{public static StoreStation Instance=new();public int dayCounter=7;}
class BlessEntry{public int id,left;}
class AltarSystem{public const int BlessingThreshold=100; public static string BlessingName(int id)=>"gift"+id;public static string BlessingDesc(int id)=>"effect"+id;}
class TideRoomState{public static System.Collections.Generic.List<BlessEntry> Blessings=new();public static int SanityFishDay=7,SanityFishCount=14;}
class SanitySystem{public const int CastFreeLimit=15;public static float AberrationMul=1.5f;}
class Run{
 static Node MakeTmp(string key,Node p,string t,float size,Color c,bool bold,TextAlignmentOptions align,Node style)=>FishExtraUi.Rect(key,p);
 static void Build(AdvCalendarUIManager m,Node p)=>FishExtraUi.Rect("Card",p);
"""+s[s.index('        private const float CardW'):s.index('        private static void Build(')].replace('private static Button PageButton','private static Node PageButton').replace('RectTransform','Node').replace('TextMeshProUGUI','Node').replace('Transform parent','Node parent')+"""
 static void Check(bool v){if(!v)throw new Exception("tab regression");}
 static void Main(){
 var m=new AdvCalendarUIManager();var cert=FishExtraUi.Rect("certificate",m.statusSection);
 for(int i=0;i<10;i++){
 m.OnAnySectionButtonClicked(); Ensure(m);
 var tab=m.statusButton.parent.Find(TabId);var page=m.statusSection.parent.Find(PageId);
 Check(!page.activeSelf&&m.statusButton.parent.children.Count==1&&m.statusSection.parent.children.Count==1);
 TideRoomState.Blessings.Clear();
 if(i%2==1)foreach(int n in new[]{0,1,2,3,4,5})TideRoomState.Blessings.Add(new BlessEntry{id=n,left=n});
 m.statusSection.SetActive(true);tab.click();
 var gifts=page.Find("Blessings");var row=gifts.Find("BlessingRow");
 Check(gifts.activeSelf && gifts.Find("▶").activeSelf==(i%2==1));
 if(i%2==1){
 Check(row.children[0].text.StartsWith("gift1"));
 gifts.Find("◀").click();Check(row.children[1].text=="effect5");
 gifts.Find("▶").click();gifts.Find("▶").click();Check(row.children[1].text=="effect3");
 }else Check(row.children[0].text=="altar.blessingNone");
 Check(!m.statusSection.activeSelf&&page.activeSelf&&!page.Find("Help").activeSelf);
 Check(page.Find("sanity.page").text.Contains(i==0?"14,1,":"0,15,"));
 var q=page.Find("HelpToggle");q.click();Check(page.Find("Help").activeSelf&&!gifts.activeSelf);
 q.click();Check(!page.Find("Help").activeSelf&&gifts.activeSelf);q.click();m.OnAnySectionButtonClicked();
 Check(!page.activeSelf && m.statusSection.children.Single()==cert);
 StoreStation.Instance.dayCounter++;
 }
 Console.WriteLine("PASS 8 locales, 5 blessings, pagination and empty state, 10 open/switch/reset cycles, help toggle, daily reset, foreign status child intact");
 }}
"""
cache=root/'.build-cache'
cache.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(dir=cache) as d:
 p=Path(d)
 (p/'Test.cs').write_text(code,'utf8')
 (p/'Test.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework><UseAppHost>false</UseAppHost><NoWarn>0649</NoWarn></PropertyGroup></Project>')
 env=dict(os.environ,DOTNET_CLI_HOME=str(cache),DOTNET_NOLOGO='1',DOTNET_CLI_TELEMETRY_OPTOUT='1')
 subprocess.run(['dotnet','build','-v:q'],cwd=p,env=env,check=True)
 subprocess.run(['dotnet','bin/Debug/net10.0/Test.dll'],cwd=p,env=env,check=True)
