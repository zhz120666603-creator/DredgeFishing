from pathlib import Path
import subprocess,tempfile,sys
root=Path(__file__).resolve().parents[1]
source=Path(sys.argv[1]) if len(sys.argv)>1 else root/'DredgeFishing/ScavengingPanelFix.cs'
s=source.read_text(encoding='utf-8-sig')
s=s[:s.index('    /// <summary>',s.index('private static bool HasDigit'))]+'}\n'
stub=r'''
using System;
using System.Collections.Generic;
using System.Linq;
namespace HarmonyLib {public class HarmonyPatch:Attribute {public HarmonyPatch(Type t,string n){} }public static class AccessTools {public static System.Reflection.FieldInfo Field(string name)=>typeof(UnityEngine.Events.UnityEventBase).GetNestedType("InvokableCallList",System.Reflection.BindingFlags.NonPublic).GetField("m_RuntimeCalls",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);}}
namespace UnityEngine {
 public class Object {}
 public class Component:Object {public GameObject gameObject; public Transform transform=>gameObject.transform; public string name=>gameObject.name; public T GetComponent<T>() where T:Component=>gameObject.GetComponent<T>(); public T[] GetComponentsInChildren<T>(bool include=false) where T:Component=>gameObject.GetComponentsInChildren<T>(include);}
 public class Transform:Component {public Transform parent;public List<Transform> children=new(); public (float y,float x) position; public void SetAsLastSibling(){} public Transform Find(string path){Transform t=this;foreach(var name in path.Split('/')) {t=t.children.Find(x=>x.name==name); if(t==null)return null;}return t;}}
 public class GameObject:Object {public string name; public Transform transform; public bool activeInHierarchy=true; private List<Component> components=new();public GameObject(string n,GameObject parent=null){name=n;transform=AddComponent<Transform>();if(parent!=null){transform.parent=parent.transform;parent.transform.children.Add(transform);}} public void SetActive(bool v){activeInHierarchy=v;} public T AddComponent<T>() where T:Component,new(){var c=new T{gameObject=this};components.Add(c);return c;} public T GetComponent<T>() where T:Component=>components.OfType<T>().FirstOrDefault(); public T GetComponentInParent<T>() where T:Component=>GetComponent<T>()??transform.parent?.gameObject.GetComponentInParent<T>(); public T[] GetComponentsInChildren<T>(bool include=false) where T:Component=>components.OfType<T>().Concat(transform.children.SelectMany(x=>x.gameObject.GetComponentsInChildren<T>(include))).ToArray();}
 public class Canvas:Component{} public class CanvasGroup:Component{public bool interactable=true,blocksRaycasts=true; public float alpha=1;}
 public static class Debug{public static void LogWarning(object o){}}
}
namespace UnityEngine.Events {
 public delegate void UnityAction(); public enum UnityEventCallState{Off,EditorAndRuntime,RuntimeOnly}
 public class UnityEventBase {
  class InvokableCallList {internal List<UnityAction> m_RuntimeCalls=new();}
  private InvokableCallList m_Calls=new();
  public List<(object target,string method,UnityEventCallState state,UnityAction call)> Persistent=new();
  public int GetPersistentEventCount()=>Persistent.Count;
  public object GetPersistentTarget(int i)=>Persistent[i].target;
  public string GetPersistentMethodName(int i)=>Persistent[i].method;
  public UnityEventCallState GetPersistentListenerState(int i)=>Persistent[i].state;
  public int RuntimeCount=>m_Calls.m_RuntimeCalls.Count;
  public void AddListener(UnityAction call)=>m_Calls.m_RuntimeCalls.Add(call);
  public void RemoveListener(UnityAction call)=>m_Calls.m_RuntimeCalls.RemoveAll(c=>c==call);
  public void RemoveAllListeners()=>m_Calls.m_RuntimeCalls.Clear();
  public void Invoke(){var calls=Persistent.Where(x=>x.target!=null&&x.state!=UnityEventCallState.Off).Select(x=>x.call).Concat(m_Calls.m_RuntimeCalls).ToArray();foreach(var c in calls)c();}
 }
}
namespace UnityEngine.UI {using UnityEngine;using UnityEngine.Events;public class GraphicRaycaster:Component{} public class Graphic:Component{public bool raycastTarget=true;}public class Text:Component{public string text="";}public class Button:Component{public class ButtonClickedEvent:UnityEventBase{} public ButtonClickedEvent onClick=new();public bool interactable=true;public Graphic targetGraphic;}}
namespace TMPro {public class TextMeshProUGUI:UnityEngine.Component {public string text="";}}
class PlayerStore{public static PlayerStore Instance=new();public Health healthData=new();public class Health{public bool isWoundedFresh=false;}}
static class LocHelper{public static string GetLocalizedMechanic(string key,params object[] args)=>key;}
static class ScavHelper{public static int GetScavTimeLeft()=>MapUIManager.Instance.left;public static double GetMinorWoundChance()=>0;public static double GetMajorWoundChance()=>0;}
class DumpingGroundLocation {public void Arrive(){}}
class MapUIManager{
 public static MapUIManager Instance;public UnityEngine.GameObject UIScavengingPanel;
 public TMPro.TextMeshProUGUI scavTimeRemainingTMP,minorWoundChanceTMP,majorWoundChanceTMP;
 public int left=5,scavClicks,leaveClicks;
 public void ScavengeButtonClick(){scavClicks++;if(left>0)left--;UpdateScavUI();}
 public void LeaveScavenging(){leaveClicks++;}
 public void UpdateScavUI(){Program.Refresh(this);}
}
class Program{
 static UnityEngine.UI.Button Btn(UnityEngine.GameObject p,string n)=>new UnityEngine.GameObject(n,p).AddComponent<UnityEngine.UI.Button>();
 public static void Refresh(MapUIManager m)=>typeof(DredgeFishing.ScavengingPanelFix).GetMethod("Ensure",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static).Invoke(null,new object[]{m});
 static (MapUIManager, UnityEngine.GameObject, UnityEngine.UI.Button, UnityEngine.UI.Button) Scene(){var root=new UnityEngine.GameObject("_ULScavenging");var panel=new UnityEngine.GameObject("Panel",root);var sc=Btn(panel,"ScavButton");var ret=Btn(panel,"ReturnButton");var map=new MapUIManager{UIScavengingPanel=root};MapUIManager.Instance=map;return(map,panel,sc,ret);}
 static int failures;
 static void Check(bool ok,string msg){if(!ok){Console.WriteLine("FAIL "+msg);failures++;}}
 public static int Main(){
  var (m,p,s,r)=Scene();
  var recycling=Btn(p,"btn_recycling_station"); int recycle=0;recycling.onClick.AddListener(()=>recycle++);recycling.interactable=false;
  for(int i=0;i<20;i++)Refresh(m);
  Check(recycling.onClick.RuntimeCount==1,"foreign button gained listener");
  Check(!recycling.interactable,"foreign disabled state overwritten");
  // Invoke only after counts checked to keep faulty version from exploding the test.
  if(recycling.onClick.RuntimeCount<25)recycling.onClick.Invoke();
  Check(recycle==1&&m.scavClicks==0,"recycling also scavenged");
  Check(s.onClick.RuntimeCount==1,"native fallback duplicated");
  Check(r.onClick.RuntimeCount==1,"return fallback duplicated");
  int previous=m.scavClicks;int left=m.left;
  if(s.onClick.RuntimeCount<25)s.onClick.Invoke();
  Check(m.scavClicks==previous+1&&m.left==left-1,"one native click did not consume exactly one attempt");
  if(r.onClick.RuntimeCount<60)r.onClick.Invoke();Check(m.leaveClicks==1,"return fired multiple times");
  var (m2,p2,s2,r2)=Scene();s2.onClick.Persistent.Add((m2,"ScavengeButtonClick",UnityEngine.Events.UnityEventCallState.RuntimeOnly,m2.ScavengeButtonClick));
  r2.onClick.AddListener(m2.LeaveScavenging);r2.interactable=false;
  for(int i=0;i<5;i++)Refresh(m2);s2.onClick.Invoke();r2.onClick.Invoke();
  Check(m2.scavClicks==1&&s2.onClick.RuntimeCount==0,"native persistent listener duplicated");
  Check(m2.leaveClicks==1&&r2.onClick.RuntimeCount==1&&!r2.interactable,"runtime listener/disabled state overwritten");
  var (m3,p3,s3,r3)=Scene();Refresh(m3);Refresh(m3);s3.onClick.RemoveAllListeners();Refresh(m3);
  Check(s3.onClick.RuntimeCount==1,"removed fallback did not recover");
  int other=0;s3.onClick.AddListener(()=>other++);Refresh(m3);s3.onClick.Invoke();Check(other==1&&m3.scavClicks==0,"foreign replacement plus fallback");
  var (m4,p4,s4,r4)=Scene();s4.onClick.Persistent.Add((null,"ScavengeButtonClick",UnityEngine.Events.UnityEventCallState.Off,()=>{}));Refresh(m4);
  Check(s4.onClick.RuntimeCount==0,"disabled persistent listener resurrected");
  var (m5,p5,s5,r5)=Scene();m5.left=0;Refresh(m5);s5.onClick.Invoke();
  Check(m5.left==0&&m5.scavClicks==1,"exhausted attempts changed or duplicated");
  var (m6,p6,s6,r6)=Scene();m6.UIScavengingPanel=p6;Refresh(m6);Check(s6.onClick.RuntimeCount==1&&r6.onClick.RuntimeCount==1,"direct native panel not supported");
  Console.WriteLine(failures==0?"PASS all scavenging binding regressions":"FAILURES "+failures);return failures==0?0:1;
 }
}
'''
cache=root/'.build-cache';cache.mkdir(exist_ok=True)
with tempfile.TemporaryDirectory(prefix='scav-bind-',dir=cache) as d:
 d=Path(d);(d/'Source.cs').write_text(s,encoding='utf8');(d/'Stubs.cs').write_text(stub,encoding='utf8')
 (d/'Tests.csproj').write_text('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><UseAppHost>false</UseAppHost><TargetFramework>net10.0</TargetFramework><UseSharedCompilation>false</UseSharedCompilation></PropertyGroup></Project>',encoding='utf8')
 subprocess.run(['dotnet','build',str(d/'Tests.csproj'),'-c','Release','-v:q'],check=True)
 subprocess.run(['dotnet',str(d/'bin/Release/net10.0/Tests.dll')],check=True)
