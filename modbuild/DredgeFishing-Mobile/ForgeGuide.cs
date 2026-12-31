using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static DredgeFishing.GuideEntries;

namespace DredgeFishing
{
    // Read-only guide for live recipes. Never creates inventory objects or writes save data.
    public sealed class ForgeGuide : MonoBehaviour
    {
        const int W=1306,H=844, PerPage=9;
        static ForgeGuide live;
        internal static bool Visible => live != null;
        
        static readonly int[] starts={0,2,12,18,1};
        static readonly string[] labelKeys={"tab.intro","tab.curio","tab.armory","tab.box","tab.farm"};
        // These recipe selectors are internal design identifiers, never rendered to users.
        static readonly string[] types={"全部用途","观测","切割","供能","支撑","覆膜","牵引","传动","黏合"};
        static readonly string[] typeKeys={"guide.catalog.all","machine.use.observe","machine.use.cut","machine.use.energy","machine.use.support","machine.use.membrane","machine.use.traction","machine.use.drive","machine.use.adhesive"};
        static readonly string[] recipeIds={"dredge_craft_v2_kaleidoscope","dredge_craft_v2_paper_cutter","dredge_craft_v2_line_reel","dredge_craft_v2_palm_lamp","dredge_craft_v2_doorbell","dredge_craft_v2_shadow_screen","dredge_craft_v2_net_clasp","dredge_craft_v2_rain_bag","dredge_craft_v2_sleeper_shield","dredge_craft_v2_abyss_crown","dredge_craft_v2_octomouth_bow","dredge_craft_v2_frost_sprayer","dredge_craft_v2_resonant_saw","dredge_craft_v2_twin_spear","dredge_craft_v2_living_lockpick","dredge_craft_v2_eye_probe","dredge_old_sealed_box"};
        static readonly string[] machineIds={DredgeMaterials.CurioMachineId,DredgeMaterials.ArmoryMachineId,DredgeMaterials.BoxPressMachineId};
        static readonly Sprite[] machineImages=new Sprite[3];
        const int Ink=0x243d38,Paper=0xf0e4c5,Rust=0x844629,Dim=0x705635,Dark=0x101e23,Gold=0xe5c181,
            Light=0xf3ead5,Muted=0xbad2ce,ButtonBg=0x21363b,Teal=0x28514c,Rule=0xb8a47a;
        static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        RectTransform panel,cards,popup,tip;
        InputField search;
        float tooltipTimeout;
        bool dismissTouch;
        float scrollReady;
        bool catalog,farm;
        string query="";
        int page,offset,type,lastPage;
        int screenW,screenH;
        readonly List<string[]> results=new List<string[]>();
        static string L(string key,params object[] args)=>Loc.T("guide."+key,args);
        static string ItemText(string id,string field)
        {
            string key=id==GuideGift.Id?"forgebook."+(field=="flavor"?"story":field):"item."+id+"."+field;
            string value=Loc.T(key);
            return value==key?"":value;
        }
        static string ItemName(string id)=>ItemText(id,"name");
        static string MachineName(int i)=>ItemName(machineIds[i]);
        static string MaterialId(string[] r)=>"dredge_mat_spec_"+r[11].Substring("dredge_".Length);
        static string MaterialName(string[] r)=>ItemName(MaterialId(r));
        static string FishName(string[] r)=>Loc.T("fish."+r[11]+".name");
        static string TypeName(int i)=>Loc.T(typeKeys[i]);
        static string TypeName(string type)=>TypeName(Math.Max(0,Array.IndexOf(types,type)));
        static string RecipeName(int i)=>ItemName(recipeIds[i]);
        static string Name(int p)=>p==0?L("intro.name"):p==1?L("farm.name"):RecipeName(p-2);
        static string RecipeDesc(int i)=>i==16?L("box.desc"):ItemText(recipeIds[i],"desc");
        static string MaterialUses(string[] r)
        {
            var terms=new List<string>();
            foreach(string name in r[10].Split('、')){
                int idx=Array.FindIndex(Recipes,rec=>rec[0]==name);
                if(idx>=0)terms.Add(RecipeName(idx));
            }
            return string.Join(" / ",terms.ToArray());
        }

        public static void Open()
        {
            if(live!=null)return;
            try {
                Canvas c=DredgeUI.CreateCanvas("Dredge.ForgeGuide",31000,out _);
                live=c.gameObject.AddComponent<ForgeGuide>();
                live.Scale();
                DredgeUI.FullBackdrop(c.transform,C(Dark));
                live.Render();
            } catch(Exception ex) { Debug.LogError("[DredgeFishing] manual: "+ex); Close(); }
        }
        public static void Close()
        {
            if(live==null)return;
            if(Input.GetKeyDown(KeyCode.Escape)) FishExtraRuntime.ConsumeBack();
            var go=live.gameObject; live=null;
            go.SetActive(false); Destroy(go);
        }
        void Scale()
        {
            screenW=Screen.width; screenH=Screen.height;
            CanvasScaler scaler=GetComponent<CanvasScaler>();
            scaler.referenceResolution=new Vector2(W,H);
            scaler.matchWidthOrHeight=screenW*H>screenH*W?1:0;
        }
        void Update()
        {
            if(screenW!=Screen.width||screenH!=Screen.height)Scale();
            if(tip!=null && dismissTouch && (Time.unscaledTime>tooltipTimeout || Input.GetMouseButtonDown(0) || (Input.touchCount>0 && Input.GetTouch(0).phase==TouchPhase.Began)))Clear(ref tip);
            if(Input.GetKeyDown(KeyCode.Escape)){
                FishExtraRuntime.ConsumeBack();
                if(popup!=null)Clear(ref popup);
                else if(search!=null&&search.isFocused)search.DeactivateInputField();
                else Close();
                return;
            }
            if(popup!=null||(search!=null&&search.isFocused))return;
            int delta=Input.GetKeyDown(KeyCode.RightArrow)?1:Input.GetKeyDown(KeyCode.LeftArrow)?-1:0;
            if (delta==0 && Time.unscaledTime>=scrollReady)
            {
                float wheel=Input.mouseScrollDelta.y;
                if (Mathf.Abs(wheel)>.01f) {delta=wheel>0?-1:1;scrollReady=Time.unscaledTime+.16f;}
            }
            if(delta!=0){Rustle();Step(delta);}
        }
        AudioClip pageClip;
        AudioSource pageSource;
        void Rustle(){
            try { if(!pageClip)pageClip=ReelGame.ReadCue("guide_leaf");
            if(!pageSource)pageSource=ReelGame.NewSource(gameObject);
            if(pageClip && pageSource)pageSource.PlayOneShot(pageClip,.57f); } catch (Exception e) { Debug.LogWarning(e.Message); }
        }
        void OnDestroy(){if(pageClip)Destroy(pageClip);}
        void Step(int d)
        {
            if(!catalog)Go(page+d);
            else {offset=Mathf.Clamp(offset+d,0,lastPage); DrawCards();}
        }
        void Go(int n){page=(n+19)%19;catalog=false;Render();}
        void All(string filter=null)
        {
            if(filter!=null){type=Math.Max(0,Array.IndexOf(types,filter));query="";farm=false;offset=0;}
            catalog=true; Render();
        }
        static void Clear(ref RectTransform rt)
        {
            if(rt!=null){rt.gameObject.SetActive(false);Destroy(rt.gameObject);}
            rt=null;
        }
        // All offsets below use the 1306 x 844 reference spread, even in sublayers.
        RectTransform Layer(string id) => DredgeUI.Local(transform,id,0,0,W,H);
        RectTransform Rect(Transform parent,int x,int y,int w,int h,string name)
            =>DredgeUI.Local(parent??panel,name,x+(w-W)*0.5f,(H-h)*0.5f-y,w,h);
        Image Box(int x,int y,int w,int h,int color,Transform parent=null)
        {
            var a=Rect(parent,x,y,w,h,"paper").gameObject.AddComponent<Image>();
            a.color=C(color); a.raycastTarget=false;return a;
        }
        Text T(string text,int x,int y,int w,int h,int size=17,int color=Ink,bool bold=false,bool center=false,Transform parent=null)
        {
            if (!bold)
            {
                size += size <= 16 ? 3 : 2;
                if (color == Muted) color = 0xe2f1ed;
                if (color == Dim) color = 0x543b22;
                bold = true;
            }
            Text t=DredgeUI.TxtLocal(parent??panel,"label",text,x+(w-W)*0.5f,(H-h)*0.5f-y,w,h,size,C(color),
                center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft,bold,true);
            DredgeUI.BestFit(t,Math.Max(10,size-7),size);
            return t;
        }
        void Btn(string s,int x,int y,int w,int h,Action action,bool active=false,bool paper=false,Transform parent=null,int size=16)
        {
            int bg=paper?(active?Teal:0xf7edcf):(active?Gold:ButtonBg);
            Box(x,y,w,h,paper?Rule:active?Gold:0x526c6d,parent);
            var face=Box(x+1,y+1,w-2,h-2,bg,parent);face.raycastTarget=true;
            var b=face.gameObject.AddComponent<Button>();b.targetGraphic=face;
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            var colors=b.colors;colors.highlightedColor=new Color(.86f,.91f,.88f);colors.pressedColor=new Color(.68f,.74f,.77f);
            colors.fadeDuration=.05f;b.colors=colors;
            b.onClick.AddListener(()=>{Rustle();Clear(ref tip);action();});
            T(s,x+4,y+1,w-8,h-2,size,(active!=paper)?Ink:Light,false,true,parent);
        }
        static void Hook(UnityEngine.EventSystems.EventTrigger tr,EventTriggerType kind,Action f)
        {
            var e=new UnityEngine.EventSystems.EventTrigger.Entry{eventID=kind};e.callback.AddListener(_=>f());tr.triggers.Add(e);
        }
        void Hint(string itemId,int x,int y,int w,int h,Transform parent=null,int underline=0)
        {
            string item=ItemName(itemId);
            string effect=ItemText(itemId,"desc");
            string flavor=ItemText(itemId,"flavor");
            if(string.IsNullOrEmpty(effect)&&string.IsNullOrEmpty(flavor))return;
            var target=Box(x,y,w,h,Dark,parent);target.color=Color.clear;target.raycastTarget=true;
            var trigger=target.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            Action show=()=>{
                Clear(ref tip);tip=Layer("details"); dismissTouch=false;
                if(underline>0)
                    for(int pos=0;pos<Math.Min(w,underline);pos+=5)Box(x+pos,y+h-4,2,2,catalog?Gold:Ink,tip);
                const int tw=374,th=184;
                int a=Mathf.Clamp(x,10,W-tw-10),b=y+h+th+16<H?y+h+7:Math.Max(4,y-th-7);
                for(int i=5;i>0;i--)
                    Box(a-i,b+3-i,tw+2*i,th+2*i,Dark,tip).color=new Color(0f,0f,0f,.064f);
                Box(a,b,tw,th,0xb7985d,tip);
                Box(a+2,b+2,tw-4,th-4,0x122328,tip);
                T(item,a+18,b+11,338,34,18,0xffcf81,true,false,tip);
                int rule=effect.Length>70?126:103;
                T(effect,a+18,b+45,338,string.IsNullOrEmpty(flavor)?th-52:rule-49,15,0xf0eddb,false,false,tip);
                if(!string.IsNullOrEmpty(flavor)){
                    Box(a+18,b+rule,338,1,0x6f674f,tip);
                    T(flavor,a+18,b+rule+4,338,th-rule-11,15,0xc6ccc0,false,false,tip);
                }
            };
            Hook(trigger,EventTriggerType.PointerEnter,()=>{if(!Application.isMobilePlatform && Input.touchCount==0)show();});
            Hook(trigger,EventTriggerType.PointerExit,()=>{if(!dismissTouch)Clear(ref tip);});
            Hook(trigger,EventTriggerType.PointerClick,()=>{
                show();
                dismissTouch=Application.isMobilePlatform || Input.touchCount>0;
                tooltipTimeout=Time.unscaledTime+6f;
            });
        }
        void Art(string id,int x,int y,int w,int h,Transform parent=null,Sprite sprite=null)
        {
            // Guide plates show the full cutout without the inventory cell constraints.
            if(sprite==null && id!=null && (id.StartsWith("dredge_mat_spec_",StringComparison.Ordinal) ||
                id.StartsWith("dredge_craft_v2_",StringComparison.Ordinal)))
                sprite=DredgeFishingMod.LoadUiSprite("guide_"+id+".png");
            if(sprite==null&&id!=null)sprite=id=="merchant_icon"?DredgeFishingMod.LoadUiSprite("merchant_icon.png"):
                DredgeFishingMod.LoadItemSprite(new FishRecord{Id=id});
            if(sprite==null)return;
            var img=Box(x,y,w,h,0xffffff,parent);img.sprite=sprite;img.preserveAspect=true;
        }
        static Sprite Machine(int n)
        {
            if(machineImages[n]!=null)return machineImages[n];
            var actual=DredgeFishingMod.LoadItemSprite(new FishRecord{Id=machineIds[n]});
            if(actual!=null){machineImages[n]=actual;return actual;}
            using(var stream=typeof(ForgeGuide).Assembly.GetManifestResourceStream("DredgeFishing.Guide.Machines.png"))
            using(var mem=new MemoryStream()){
                if(stream==null)return null;
                stream.CopyTo(mem);
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!ImageConversion.LoadImage(tex,mem.ToArray(),false)){Destroy(tex);return null;}
                tex.wrapMode=TextureWrapMode.Clamp;
                int w=tex.width/3;
                for(int i=0;i<3;i++){
                    int column=i==0?1:i==1?0:2;
                    machineImages[i]=Sprite.Create(tex,new UnityEngine.Rect(w*column,0,w,tex.height),
                        new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
                }
            }
            return machineImages[n];
        }
        void Render()
        {
            Clear(ref popup);Clear(ref tip);Clear(ref cards);Clear(ref panel);search=null;
            panel=Layer("spread");
            T(catalog?L("catalog"):L("title"),33,8,700,45,25,Light,true);
            Btn(L("catalog.short"),1003,10,99,41,()=>All(),catalog);
            Btn(Loc.T("guide.open"),1109,10,99,41,()=>Go(page),!catalog);
            Btn(L("close"),1215,10,58,41,Close);
            if(catalog)Catalog();else {Hint(GuideGift.Id,33,8,490,45);Book();}
            T(L("footer"),34,807,1200,31,15,Muted);
        }
        void Book()
        {
            int selected=page==0?0:page==1?4:page<=11?1:page<18?2:3;
            for(int i=0;i<5;i++){int n=starts[i];Btn(L(labelKeys[i]),45+86*i,73,80,44,()=>Go(n),selected==i);}
            Box(33,116,1240,631,0x66432f);Box(42,125,1222,613,Paper);
            for(int i=0;i<14;i++){
                int x=653-i*2; var col=Color.Lerp(C(0xb4a17c),C(Paper),i/13f);
                Box(x-2,125,2,613,Paper).color=col;Box(653+i*2,125,2,613,Paper).color=col;
            }
            Box(653,125,1,613,Rule);
            for(int i=0;i<2;i++){
                int x=86+612*i;
                T(i==0?Loc.T("merchant.name")+"  /  "+L(labelKeys[selected]):page<2?L("instructions"):L("recipes"),x,142,460,34,16,Dim);
                T((page*2+i+1).ToString("00"),x+492,142,35,34,16,Dim);
                Box(x,177,523,2,Dim);
            }
            if(page==0)Intro();else if(page==1)Farm();else Recipe(page-2);
            Btn("◀  "+L("prev"),33,751,163,55,()=>Step(-1),false,false,null,19);
            Btn((page+1)+" / 19    "+Name(page)+"    ▼",502,751,302,55,PagePicker);
            Btn(L("next")+"  ▶",1110,751,163,55,()=>Step(1),false,false,null,19);
        }
        void Overlay(string title,int y,int h)
        {
            Clear(ref popup);popup=Layer("choose");
            var veil=Box(0,0,W,H,Dark,popup);veil.color=new Color(0,0,0,.73f);veil.raycastTarget=true;
            var b=veil.gameObject.AddComponent<Button>();b.targetGraphic=veil;b.onClick.AddListener(()=>{Rustle();Clear(ref popup);});
            Box(231,y,844,h,Rule,popup);
            var fill=Box(233,y+2,840,h-4,Dark,popup);fill.raycastTarget=true;
            T(title,258,y+9,460,41,20,Light,true,false,popup);
            Btn(L("back"),967,y+10,85,41,()=>{Rustle();Clear(ref popup);},false,false,popup);
        }
        void PagePicker()
        {
            Clear(ref tip);
            if(!Application.isMobilePlatform) {
                Clear(ref popup);popup=Layer("page-list");
                var outside=Box(0,0,W,H,Dark,popup);outside.color=Color.clear;outside.raycastTarget=true;
                var close=outside.gameObject.AddComponent<Button>();close.targetGraphic=outside;
                close.onClick.AddListener(()=>{Rustle();Clear(ref popup);});
                Box(501,102,304,649,0x526c6d,popup);
                for(int i=0;i<19;i++){
                    int n=i,y=103+i*34;
                    var row=Box(502,y,302,34,i==page?0x526c6d:ButtonBg,popup);row.raycastTarget=true;
                    var select=row.gameObject.AddComponent<Button>();select.targetGraphic=row;
                    select.navigation=new Navigation{mode=Navigation.Mode.None};
                    select.onClick.AddListener(()=>{Rustle();Go(n);});
                    T((i+1)+" / 19    "+Name(i),515,y,277,34,16,i==page?Gold:Light,false,false,popup);
                }
                return;
            }
            Overlay(L("jump"),187,470);
            for(int i=0;i<19;i++){int n=i;Btn((i+1)+"  "+Name(i),256+267*(i%3),252+56*(i/3),257,49,()=>Go(n),i==page,false,popup);}
        }
        void Intro()
        {
            Art("merchant_icon",97,193,60,58);T(L("intro.title"),177,191,430,61,28,Ink,true);
            T(L("intro.step1",DredgeMerchant.NodeCost),86,257,525,34);
            T(L("intro.step2"),86,289,525,34);
            T(L("intro.step3"),86,321,525,34);
            T(L("intro.prices"),86,361,500,40,19,Rust,true);
            for(int i=0;i<3;i++){
                int y=407+72*i,n=starts[i+1];
                T(MachineName(i),86,y,320,60,18,Ink,true);Hint(machineIds[i],86,y+12,320,36,null,Math.Min(320,MachineName(i).Length*18));
                T(DredgeMaterials.MachineOf(machineIds[i]).Value.ToString(),464,y,72,60,17,Rust,true);
                Btn(L("intro.view"),544,y+10,67,41,()=>Go(n),false,true,null,15);Box(86,y+68,523,1,Rule);
            }
            T(L("intro.size"),86,640,520,45);
            Art(GuideGift.Id,707,193,65,58);T(L("title"),790,190,432,62,27,Ink,true);
            Hint(GuideGift.Id,707,193,65,58);
            Hint(GuideGift.Id,790,198,432,46,null,Math.Min(432,L("title").Length*18));
            T(L("intro.first",RecipeName(3)),698,257,522,42,19,Rust,true);
            Hint(recipeIds[3],698,257,522,42);
            T(L("intro.harvest"),698,294,522,39);
            Part(Fish[75],335);Part(Fish[12],414);
            T(L("intro.lamp1",MachineName(0),RecipeName(3)),698,500,520,32);
            T(L("intro.lamp2",MaterialName(Fish[75]),MaterialName(Fish[12])),698,532,520,32);
            T(L("intro.lamp3"),698,564,520,32);
            Btn(L("intro.recipe"),698,601,145,43,()=>Go(5),false,true);
            Note(L("intro.note"));
        }
        void Note(string s)
        {
            Box(698,657,523,52,0xe3d5af);Box(698,657,4,52,Rust);
            T(s,714,659,496,48,16);
        }
        void Part(string[] r,int y,string key=null,bool specific=false)
        {
            Art(MaterialId(r),698,y+4,82,66);Hint(MaterialId(r),698,y+4,82,66);
            T(MaterialName(r),795,y+3,168,35,18,Ink,true);
            T(FishName(r)+" · "+(r[5]==""?L("kill"):L("killOrFarm",r[5])),795,y+35,177,36,15,Dim);
            Hint(MaterialId(r),795,y,168,36,null,Math.Min(168,MaterialName(r).Length*18));
            Art(r[11],980,y+6,111,62);Hint(MaterialId(r),980,y+6,111,62);
            if(key!=null)Btn(L("all"),1113,y+13,105,43,()=>All(key),false,true);
            else if(specific)T("× 1",1151,y+10,60,48,17,Rust,true);
            Box(698,y+76,523,1,Rule);
        }

        void Farm()
        {
            T(L("farm.name"),86,186,523,48,27,Ink,true);T(L("farm.collect"),698,186,523,48,27,Ink,true);
            T(L("farm.rule1"),86,236,523,51);
            T(L("farm.rule2"),698,236,523,51);
            int idx=0;
            for(int nights=1;nights<=7;nights++) foreach(var r in Fish){
                if(r[5]!=nights.ToString())continue;
                int x=86+612*(idx/8),y=294+54*(idx%8);idx++;
                Art(MaterialId(r),x,y+2,80,48);Hint(MaterialId(r),x,y+2,80,48);
                Art(r[11],x+244,y+3,73,45);Hint(MaterialId(r),x+244,y+3,73,45);
                T(MaterialName(r),x+88,y,155,51,17,Ink,true);
                T(FishName(r),x+321,y,136,51,16,Dim);
                T(L("nights",r[5]),x+459,y,61,51,16,Rust,true);
                Box(x,y+52,523,1,Rule);Hint(MaterialId(r),x+88,y+6,152,38,null,Math.Min(152,MaterialName(r).Length*17));
            }
        }
        void Recipe(int id)
        {
            var rec=Recipes[id];int g=id<10?0:id<16?1:2;
            T(MachineName(g),86,187,520,47,28,Ink,true);
            Art(null,245,230,204,204,null,Machine(g));Hint(machineIds[g],86,187,520,44,null,Math.Min(520,MachineName(g).Length*28));
            Hint(machineIds[g],245,232,204,202);
            T(L("machine.rule"),86,435,520,34,16,Dim,false,true);
            T("1. "+(g==2?L("box.step1"):L("machine.step1")),86,474,523,34);
            T("2. "+(g==2?L("box.step2"):id<8?L("machine.step2"):L("machine.stepSpecific")),86,508,523,34);
            T("3. "+(g==2?L("box.step3"):L("machine.step3")),86,542,523,34);
            T(RecipeName(id),698,186,330,54,28,Ink,true);
            Hint(recipeIds[id],698,186,330,54,null,Math.Min(330,RecipeName(id).Length*28));
            Art(recipeIds[id],1043,186,176,111);
            Hint(recipeIds[id],1043,186,176,111);
            T(RecipeDesc(id),698,241,331,69);
            if(g==2){
                T(L("box.example",MaterialName(Fish[75]),MaterialName(Fish[12])),86,590,523,40);
                Btn(L("farm.view"),86,642,176,46,()=>Go(1),false,true);
                T(L("box.loot"),698,311,522,37,20,Rust,true);
                string[] loot={L("box.common"),L("box.fine"),L("box.rare"),L("box.legend")};
                for(int i=0;i<4;i++)T(loot[i],698,351+39*i,520,36);
                for(int i=0;i<2;i++){
                    int x=698+262*i; Art(recipeIds[8+i],x,534,88,74);
                    T(RecipeName(8+i),x+90,540,154,63,18,Ink,true);Hint(recipeIds[8+i],x,530,247,80);
                }
                Note(L("box.note"));
                return;
            }
            for(int j=0;j<(g==0?10:6);j++){
                int targetPage=(g==0?2:12)+j,columns=g==0?4:3,span=528/columns;
                Btn(Name(targetPage),86+j%columns*span,584+j/columns*46,span-6,41,()=>Go(targetPage),page==targetPage,true,null,15);
            }
            int y=323;
            foreach(string key in rec[1].Split(' ')){
                if(int.TryParse(key,out int number)){Part(Fish[number-1],y,null,true);y+=102;}
                else{
                    T(L("recipe.material",TypeName(key)),698,y,520,36,17,Rust,true);
                    Part(Array.Find(Fish,x=>x[4]==key),y+37,key);y+=148;
                }
            }
            Note(id<8?L("recipe.curio"):id<10?L("recipe.collectible"):id==10||id==13||id==15?L("recipe.trade"):L("recipe.tool"));
        }
        void Catalog()
        {
            T(L("catalog.hint"),34,56,1200,34,16,Muted);
            var bg=Box(34,100,444,46,ButtonBg);bg.raycastTarget=true;
            var input=bg.gameObject.AddComponent<InputField>();
            Text body=T("",44,100,424,46,17,Light);
            body.resizeTextForBestFit=false;body.horizontalOverflow=HorizontalWrapMode.Overflow;
            body.transform.SetParent(bg.transform,false);body.rectTransform.anchoredPosition=Vector2.zero;
            Text prompt=T(L("catalog.search"),44,100,424,46,17,Muted);
            prompt.transform.SetParent(bg.transform,false);prompt.rectTransform.anchoredPosition=Vector2.zero;
            input.targetGraphic=bg;input.textComponent=body;input.placeholder=prompt;input.characterLimit=42;
            input.text=query;search=input;
            input.onValueChanged.AddListener(v=>{query=v;offset=0;DrawCards();});
            Btn(TypeName(type)+"  ▼",494,100,182,46,TypePicker);
            Btn(L("catalog.farm"),693,100,167,46,()=>{farm=!farm;offset=0;Render();},farm);
            Btn(L("catalog.reset"),881,100,90,46,()=>All(""));
            Btn(L("catalog.back"),1087,100,185,46,()=>Go(page));
            DrawCards();
        }
        void TypePicker()
        {
            Overlay(L("catalog.type"),282,273);
            for(int i=0;i<types.Length;i++){
                int n=i;Btn(TypeName(i),258+i%3*265,355+i/3*59,254,47,()=>{type=n;offset=0;Render();},n==type,false,popup);
            }
        }
        void DrawCards()
        {
            Clear(ref cards);Clear(ref tip);
            cards=Layer("material cards");
            results.Clear();string term=query.Trim();
            foreach(var r in Fish){
                if(farm&&r[5]==""||type>0&&r[4]!=types[type])continue;
                if(term.Length!=0&&!Array.Exists(r,s=>s.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)&&
                   (FishName(r)+" "+MaterialName(r)+" "+TypeName(r[4])+" "+MaterialUses(r)).IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
                results.Add(r);
            }
            lastPage=Math.Max(0,(results.Count-1)/PerPage);offset=Mathf.Clamp(offset,0,lastPage);
            for(int i=0;i<PerPage&&offset*PerPage+i<results.Count;i++)
                Card(results[offset*PerPage+i],34+(i%3)*416,161+(i/3)*196);
            if(results.Count==0)T(L("catalog.empty"),34,365,1230,70,22,Light,false,true,cards);
            Btn(L("prev"),34,757,104,44,()=>Step(-1),false,false,cards);
            T(L("catalog.count",results.Count)+"     "+(offset+1)+" / "+(lastPage+1),417,757,472,44,18,Light,false,true,cards);
            Btn(L("next"),1168,757,104,44,()=>Step(1),false,false,cards);
        }
        void Card(string[] r,int x,int y)
        {
            Box(x,y,405,186,0x192f35,cards);Box(x,y,405,2,0x548380,cards);
            Art(MaterialId(r),x+9,y+8,66,65,cards);Hint(MaterialId(r),x+9,y+8,66,65,cards);
            Art(r[11],x+78,y+9,66,63,cards);Hint(MaterialId(r),x+78,y+9,66,63,cards);
            T(r[0]+"   "+FishName(r),x+151,y+6,173,30,15,Muted,false,false,cards);
            T(MaterialName(r),x+151,y+35,171,36,21,Gold,true,false,cards);
            int row=0,col=0;
            foreach(char c in r[8]){
                if(c=='/'){row++;col=0;continue;}
                Box(x+335+col*14,y+14+row*14,12,12,c=='1'?Gold:0x31494d,cards);col++;
            }
            string appearanceKey="guide.appearance."+r[11];
            string appearance=Loc.T(appearanceKey);
            T(appearance==appearanceKey?L("catalog.component",MaterialUses(r)):appearance,x+12,y+75,382,46,15,Light,false,false,cards);
            T(L("catalog.stats",TypeName(r[4]),r[3],r[6],r[7],r[5]==""?L("catalog.killOnly"):L("catalog.every",r[5])),x+12,y+118,382,31,15,Muted,false,false,cards);
            Hint(MaterialId(r),x+151,y+35,171,36,cards,Math.Min(188,MaterialName(r).Length*21));
            Hint(MaterialId(r),x+325,y+6,74,65,cards);
            string[] made=r[10].Split('、');
            int width=385/made.Length;
            for(int j=0;j<made.Length;j++){
                string n=made[j];int target=Array.FindIndex(Recipes,rec=>rec[0]==n)+2;
                Btn(target>=2?Name(target):"",x+10+j*width,y+149,width-3,31,()=>{if(target>=2)Go(target);},false,false,cards,14);
            }
        }
    }
}
