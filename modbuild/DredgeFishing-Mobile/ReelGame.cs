using System;
using UnityEngine;
using UnityEngine.UI;
using HarmonyLib;

namespace DredgeFishing
{
    internal sealed class ReelGame : MonoBehaviour
    {
        static ReelGame active;
        static int closed = -1;
        internal static bool Blocks => active != null || closed == Time.frameCount || (FishShowcaseController.ActiveCount>0 && GalaxyFishingUI.IsAtGalaxyLocation());
        Action<bool,bool> complete;
        RectTransform needle, hook, pull, cancel, panel, pad;
        Text padText;
        Image padFace;
        Rect safe;
        Vector2 resolution;
        bool mobile;
        Image face;
        Text status, action;
        RawImage ring;
        bool lowering;
        Texture2D dial, mask, ribbon, dot;
        RectTransform line;
        AudioSource sound;
        static readonly AudioClip[] cues=new AudioClip[4];
        AudioSource effects;
        float angle, depth=1f, feedback, lockout;
        int frame;
        bool started, hit;
        static readonly Color ivory = new Color32(247,234,209,255);
        static readonly Color brass = new Color32(174,139,99,255);
        static readonly Color ink = new Color32(7,13,19,250);
        static readonly Color mint = new Color32(115,187,125,255);
        static readonly Color red = new Color32(232,79,67,255);
        // Local tuning: the reference data does not specify an encounter rate.
        const int TrophyOdds=20;
        int gold=-1;
        bool trophy;
        static readonly int[] centers={84,164,255,326};
        bool InGold(float a) => gold>=0 && Mathf.Abs(Mathf.DeltaAngle(a,gold))<=4;
        static bool Green(float a) => Mathf.Abs(Mathf.DeltaAngle(a,84)) <= 8 ||
            Mathf.Abs(Mathf.DeltaAngle(a,164)) <= 8 || Mathf.Abs(Mathf.DeltaAngle(a,255)) <= 8 ||
            Mathf.Abs(Mathf.DeltaAngle(a,326)) <= 8;

        Func<bool> onFirstMiss;
        bool Interrupted()
        {
            var check = onFirstMiss;
            onFirstMiss = null;
            if (check == null || !check()) return false;
            // The attack already notified the player and ended this cast.
            complete = null;
            Finish(false);
            return true;
        }

        internal static void Begin(FishRecord fish, Func<bool> checkMiss, Action<bool,bool> done)
        {
            var go = new GameObject("GalaxyReel",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var game = go.AddComponent<ReelGame>();
            active = game;
            game.frame = Time.frameCount;
            game.complete = done;
            game.onFirstMiss = checkMiss;
            if(UnityEngine.Random.Range(0,TrophyOdds)==0)
                game.gold=centers[UnityEngine.Random.Range(0,centers.Length)];
            try { game.Build(fish); }
            catch(Exception e) { Debug.LogWarning("[DredgeFishing] reel: "+e); game.Finish(true); }
        }

        static RectTransform Node(Transform parent,float x,float y,float w,float h)
        {
            var rt = new GameObject("Reel",typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent,false);
            rt.sizeDelta = new Vector2(w,h);
            rt.anchoredPosition = new Vector2(x,y);
            return rt;
        }
        static Image Box(Transform p,float x,float y,float w,float h,Color c)
        {
            var i=Node(p,x,y,w,h).gameObject.AddComponent<Image>();
            i.color=c; i.raycastTarget=false;
            return i;
        }
        static Text Label(Transform p,float x,float y,float w,int size,string value)
        {
            var t=Node(p,x,y,w,size+12).gameObject.AddComponent<Text>();
            t.font=Loc.UiFont(); t.fontSize=size; t.text=value; t.color=ivory;
            t.alignment=TextAnchor.MiddleCenter; t.raycastTarget=false;
            t.resizeTextForBestFit=true; t.resizeTextMinSize=10; t.resizeTextMaxSize=size;
            return t;
        }
        void Disc(Transform p,float x,float y,float d,Color c)
        {
            var img=Node(p,x,y,d,d).gameObject.AddComponent<RawImage>();
            img.texture=dot;img.color=c;img.raycastTarget=false;
        }
        internal static AudioClip ReadCue(string name)
        {
            byte[] bytes=EmbeddedAssets.LoadAudioBytes(name+".wav");
            // The four embedded clips use standard 44-byte PCM headers.
            if(bytes==null || bytes.Length<=44 || BitConverter.ToInt16(bytes,20)!=1 ||
               BitConverter.ToInt16(bytes,34)!=16 || BitConverter.ToInt32(bytes,36)!=0x61746164 ||
               BitConverter.ToInt32(bytes,40)!=bytes.Length-44) throw new FormatException(name);
            int channels=BitConverter.ToInt16(bytes,22), rate=BitConverter.ToInt32(bytes,24);
            if((channels!=1 && channels!=2) || rate<8000 || rate>96000) throw new FormatException(name);
            float[] pcm=new float[(bytes.Length-44)/2];
            for(int i=0;i<pcm.Length;i++) pcm[i]=BitConverter.ToInt16(bytes,44+i*2)/32768f;
            var clip=AudioClip.Create(name,pcm.Length/channels,channels,rate,false);
            if(clip.SetData(pcm,0)) return clip;
            Destroy(clip); throw new FormatException(name);
        }
        internal static AudioSource NewSource(GameObject owner)
        {
            var source=owner.AddComponent<AudioSource>();
            source.playOnAwake=false;source.spatialBlend=0;
            var player=EmporiumAudioPlayer.Instance;
            if(player!=null && player.audioButton3!=null) {
                source.outputAudioMixerGroup=player.audioButton3.outputAudioMixerGroup;
                source.volume=player.audioButton3.volume;
                source.mute=player.audioButton3.mute;
            }
            return source;
        }
        void InitSound()
        {
            string[] names={"reel_loop","reel_end","reel_hit","reel_miss"};
            for(int id=0;id<names.Length;id++) {
                if(cues[id]!=null) continue;
                try { cues[id]=ReadCue(names[id]); }
                catch(Exception e) { Debug.LogWarning("[DredgeFishing] "+names[id]+" "+e.Message); }
            }
            sound=NewSource(gameObject);
            sound.clip=cues[0]; sound.loop=true; sound.volume*=.54f;
        }
        void Cue(int id)
        {
            if(cues[id]==null || sound==null) return;
            if(id==0) { sound.Play(); return; }
            if(effects==null) effects=NewSource(new GameObject("Reel one-shots"));
            effects.pitch=Mathf.Lerp(.95f,1.05f,Mathf.Repeat(Time.unscaledTime*17.13f,1));
            effects.PlayOneShot(cues[id],.8f);
        }
        void ReleaseAudio(bool landed)
        {
            if(sound!=null) sound.Stop();
            if(landed) Cue(1);
            if(effects!=null) { Destroy(effects.gameObject,1.1f); effects=null; }
        }
        void DrawRing()
        {
            var pixels=new Color32[280*280];
            for(int j=0;j<pixels.Length;j++) {
                float x=j%280-139.5f,y=j/280-139.5f,r=Mathf.Sqrt(x*x+y*y);
                float a=Mathf.Repeat(Mathf.Atan2(x,y)*Mathf.Rad2Deg,360);
                if(r>138) continue;
                Color c=Color.black;
                if(r>135.5f || (r>=97 && r<100)) c=ivory;
                else if(r>=107 && r<=127) c=InGold(a)?new Color32(255,201,40,255):Green(a)?mint:new Color32(105,55,49,255);

                pixels[j]=c;
            }
            dial.SetPixels32(pixels); dial.Apply();
        }
        void Build(FishRecord fish)
        {
            mobile=Application.isMobilePlatform;
            var canvas=GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay; canvas.sortingOrder=27100;
            var scaler=GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=.5f;
            var shield=Box(transform,0,0,0,0,Color.clear);
            shield.rectTransform.anchorMin=Vector2.zero; shield.rectTransform.anchorMax=Vector2.one;
            shield.raycastTarget=true; shield.gameObject.AddComponent<TreeNodeRender>();
            // Reference panel: 420 x 188, dial centre (137,94). Units below are scaled by 1.6.
            var p=Node(transform,336,0,672,301);
            p.anchorMin=p.anchorMax=new Vector2(0,.5f);
            var bg=p.gameObject.AddComponent<RawImage>();
            bg.raycastTarget=false;
            ribbon=new Texture2D(672,301,TextureFormat.RGBA32,false);
            var strip=new Color32[672*301];
            for(int i=0;i<strip.Length;i++) {
                int x=i%672,y=i/672;
                int edge=Math.Min(y,300-y);
                float fade=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(582,670,x));
                Color c=Color.black;
                if(edge<13) {
                    float grain=Mathf.PerlinNoise(x*.014f,y*.34f);
                    c=Color.Lerp(new Color(.13f,.077f,.05f),new Color(.42f,.31f,.22f),grain);
                    if(edge<2) c=brass;
                    else if(edge>8) c=new Color32(42,29,16,255);
                    fade*=Mathf.Clamp01((632+grain*15-x)/20);
                } else if(y==270 || y==271 || y==213 || y==214) c=new Color(.76f,.71f,.65f);
                c.a=fade;strip[i]=c;
            }
            ribbon.SetPixels32(strip);ribbon.Apply();bg.texture=ribbon;
            dot=new Texture2D(32,32,TextureFormat.RGBA32,false);
            var dots=new Color32[1024];
            for(int i=0;i<dots.Length;i++){
                float x=i%32-15.5f,y=i/32-15.5f;
                dots[i]=new Color(1,1,1,Mathf.Clamp01(16-Mathf.Sqrt(x*x+y*y)));
            }
            dot.SetPixels32(dots);dot.Apply();
            // Fishing gauge and dial dimensions follow the supplied view and fish configuration.
            Box(p,-279,-7,1,235,brass);
            for(int k=0;k<9;k++) Box(p,-280,110-k*26,4,1,ivory);
            Box(p,-295,110,54,4,new Color(.33f,.65f,.84f));
            Box(p,-295,105,47,4,new Color(.1f,.23f,.32f));
            Box(p,-307,-125,58,2,brass);
            for(int k=0;k<12;k++) Box(p,-295,-126-k,24-k*2,1,ivory);
            line=Box(p,-295,120,1.6f,242,ivory).rectTransform;
            line.pivot=new Vector2(.5f,1);
            Disc(p,-292,126,21,brass);Disc(p,-292,126,11,Color.black);
            hook=Node(p,-295,-122,1,1);
            Disc(hook,0,0,14,Color.white);Disc(hook,0,0,5,Color.black);
            for(int k=0;k<7;k++) Box(hook,0,-6-k,2+k*1.5f,1,Color.white);
            var wheel=Node(p,-117,0,274,274);
            dial=new Texture2D(280,280,TextureFormat.RGBA32,false);
            DrawRing();
            ring=wheel.gameObject.AddComponent<RawImage>();ring.texture=dial;ring.raycastTarget=false;ring.color=new Color(.67f,.52f,.5f);
            var sprite=DredgeFishingMod.LoadItemSprite(fish);
            if(sprite!=null) {
                var pic=Node(wheel,0,0,149,143).gameObject.AddComponent<RawImage>();pic.raycastTarget=false;
                var rect=sprite.textureRect;
                int w=(int)rect.width,h=(int)rect.height;
                pic.rectTransform.sizeDelta=new Vector2(w,h)*(114f/Math.Max(w,h));
                if(sprite.texture.isReadable) {
                    var data=sprite.texture.GetPixels((int)rect.x,(int)rect.y,w,h);
                    for(int k=0;k<data.Length;k++) data[k]=new Color(1,1,1,data[k].a);
                    mask=new Texture2D(w,h,TextureFormat.RGBA32,false); mask.SetPixels(data);mask.Apply();
                    pic.texture=mask;
                } else {
                    pic.texture=sprite.texture;
                    pic.uvRect=new Rect(rect.x/sprite.texture.width,rect.y/sprite.texture.height,rect.width/sprite.texture.width,rect.height/sprite.texture.height);
                }
            }
            needle=Node(wheel,0,0,1,1);
            Box(needle,0,119,10.39f,50,ivory);
            Box(needle,0,119,5,47,Color.black);
            Box(needle,0,141,15,15,ivory).transform.localRotation=Quaternion.Euler(0,0,45);
            Disc(needle,0,141,10,Color.black);
            Box(needle,0,97,12,12,ivory).transform.localRotation=Quaternion.Euler(0,0,45);
            var title=Label(p,166,93,250,32,Loc.T("gf.reelTitle"));
            title.alignment=TextAnchor.MiddleLeft; title.color=Color.white;title.fontStyle=FontStyle.Bold;
            status=Label(p,166,37,250,20,"");
            status.alignment=TextAnchor.MiddleLeft;status.color=Color.white;status.fontStyle=FontStyle.Bold;
            pull=Box(p,135,-95,189,48,Color.white).rectTransform;
            face=Box(pull,0,0,185,44,new Color(.19f,.19f,.19f));
            action=Label(pull,mobile?0:-22,0,130,24,Loc.T("gf.reelStart"));
            action.color=Color.white;action.fontStyle=FontStyle.Bold;
            if(!mobile) {
                var cap=Box(pull,71,0,24,24,Color.white);
                Label(cap.transform,0,0,23,18,"F").color=Color.black;
            }
            cancel=Node(p,303,108,60,60);
            InitSound();
            GalaxyFishingUI.ShowReelMenu(false);
            if(mobile) {
                panel=p;
                shield.color=new Color(.01f,.035f,.06f,.68f);
                cancel.SetParent(transform,false);
                cancel.sizeDelta=new Vector2(116,116);
                Box(cancel,0,0,91,91,brass);
                Box(cancel,0,0,86,86,ink);
                Label(cancel,0,0,80,56,"×");
                pad=Box(transform,0,0,1,1,brass).rectTransform;
                padFace=Box(pad,0,0,1,1,ink);
                padText=Label(pad,0,0,440,53,action.text);
                LayoutTouch();
            }
        }
        void LayoutTouch()
        {
            safe=Screen.safeArea;
            resolution=new Vector2(Screen.width,Screen.height);
            Rect area=safe.width>0 && safe.height>0?safe:new Rect(Vector2.zero,resolution);
            float scale=Mathf.Sqrt(resolution.x*resolution.y/(1920f*1080f));
            Vector2 center=(area.center-resolution*.5f)/scale;
            float w=area.width/scale,h=area.height/scale;
            float bar=Mathf.Min(192,h*.20f);
            pad.sizeDelta=new Vector2(w*.91f,bar);
            padFace.rectTransform.sizeDelta=pad.sizeDelta-new Vector2(8,8);
            pad.anchoredPosition=center+new Vector2(0,-h*.355f);
            cancel.anchoredPosition=center+new Vector2(w*.5f-76,h*.5f-76);
            panel.anchorMin=panel.anchorMax=new Vector2(.5f,.5f);
            panel.anchoredPosition=center+new Vector2(0,h*.10f);
            panel.localScale=Vector3.one*Mathf.Min(2.05f,Mathf.Min(w*.93f/670f,h*.50f/302f));
        }
        bool TouchDown(out Vector2 point)
        {
            point=Input.mousePosition;
            if(!mobile || Input.touchCount==0) return Input.GetMouseButtonDown(0);
            if(Input.touchCount!=1) return false;
            var touch=Input.GetTouch(0);
            point=touch.position;
            return touch.phase==TouchPhase.Began;
        }
        void Update()
        {
            if(complete==null || Time.frameCount==frame) return;
            if(!GalaxyFishingUI.IsAtGalaxyLocation()) { complete=null; Destroy(gameObject); return; }
            if(AltarUI.BlocksGalaxy) return;
            if(mobile && (safe!=Screen.safeArea || resolution.x!=Screen.width || resolution.y!=Screen.height)) LayoutTouch();
            Vector2 point;
            bool tap=TouchDown(out point);
            if(Input.GetKeyDown(KeyCode.Escape) || (mobile && tap && RectTransformUtility.RectangleContainsScreenPoint(cancel,point))) {
                FishExtraRuntime.ConsumeBack(); Finish(false); return;
            }
            float dt=Mathf.Min(.1f,Time.unscaledDeltaTime);
            feedback-=dt; lockout-=dt;
            bool hover=(!mobile || tap) && (RectTransformUtility.RectangleContainsScreenPoint(pull,point)
                || (mobile && RectTransformUtility.RectangleContainsScreenPoint(pad,point)));
            bool pressed=Input.GetKeyDown(KeyCode.F)||Input.GetKeyDown(KeyCode.Space)||(tap && hover);
            if(!lowering) {
                face.color=hover?new Color(.49f,.21f,.17f):new Color(.32f,.14f,.12f);
                if(mobile) padFace.color=new Color(.32f,.14f,.12f);
                if(!pressed) return;
                lowering=true; Cue(0);
                action.text=Loc.T("gf.reelPull");
                if(mobile) padText.text=action.text;
                ring.color=Color.white;
            }
            bool strike=started && lockout<=0 && pressed;
            if(strike) {
                Cue(Green(angle)?2:3);
                if(InGold(angle)) { trophy=true; Finish(true); return; }
                if(!Green(angle) && Interrupted()) return;
                if(gold>=0 && !Green(angle)) { gold=-1; DrawRing(); }
            }
            started=true;
            if(started) {
                if(strike) {
                    hit=Green(angle); feedback=.38f; lockout=hit?.24f:1.0f;
                    depth=Mathf.Clamp01(depth+(hit?-.215f:.115f));
                    status.text=Loc.T(hit?"gf.reelHit":"gf.reelMiss");
                }
                depth-=dt/12f;
                if(depth<=0) { Finish(true); return; }
                angle=Mathf.Repeat(angle+dt*120,360);
                needle.localRotation=Quaternion.Euler(0,0,-angle);
            }
            hook.anchoredPosition=new Vector2(-295,108-depth*230.0f);
            line.sizeDelta=new Vector2(1.6f,12+depth*230.0f);
            ring.color=feedback>0?(hit?new Color(.48f,1,.58f):new Color(1,.26f,.23f)):Color.white;
            if(feedback<=0) status.text="";
            status.color=feedback>0?(hit?mint:red):ivory;
            face.color=feedback>0?(hit?new Color(.08f,.37f,.26f):new Color(.44f,.12f,.09f)):(hover?new Color(.28f,.28f,.28f):new Color(.19f,.19f,.19f));
            if(mobile) padFace.color=feedback>0?face.color:(started && InGold(angle)?new Color(.61f,.39f,.04f):started && Green(angle)?new Color(.05f,.32f,.24f):new Color(.06f,.14f,.19f));
        }
        void Finish(bool ok)
        {
            var done=complete;complete=null;closed=Time.frameCount;active=null;
            ReleaseAudio(ok); GalaxyFishingUI.ShowReelMenu(true);gameObject.SetActive(false);Destroy(gameObject);done?.Invoke(ok,ok && trophy);
        }
        void OnDestroy() { ReleaseAudio(false); if(active==this && dial!=null) GalaxyFishingUI.ShowReelMenu(true); if(dot!=null) Destroy(dot); if(ribbon!=null) Destroy(ribbon); if(dial!=null) Destroy(dial); if(mask!=null) Destroy(mask); if(active==this) active=null; }

        // Inventory owns the only copy. Start native dragging after the reel click is released.
    }
}
