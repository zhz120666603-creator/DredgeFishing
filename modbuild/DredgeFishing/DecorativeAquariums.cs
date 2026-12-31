using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    // Reuse the three existing achievement portraits as original icon art.
    // Native-resolution atlas crop; independently swim isolated original fish layers.
    public static class DecorativeAquariums
    {
        internal sealed class Definition
        {
            internal readonly string Id, Kind;
            internal readonly int Cells, Capacity, Price, Col;
            internal string Name => Loc.T("aquarium." + Kind + ".name");
            internal string Mask => new string('1', Cells * Cells);
            internal Definition(string kind, int cells, int capacity, int price, int col)
            { Kind = kind; Id = "dredge_aquarium_" + kind; Cells = cells; Capacity = capacity; Price = price; Col = col; }
        }
        internal static readonly Definition[] All = {
            new Definition("coral", 2, 8, 300, 0),
            new Definition("mechanical", 3, 12, 700, 1),
            new Definition("jade", 4, 16, 1500, 2)
        };

        internal static Definition Find(string id)
        {
            foreach (var def in All) if (def.Id == id) return def;
            return null;
        }
        internal static bool IsAquariumId(string id) => Find(id) != null;

        internal static void Register(ModItemDirectory dir)
        {
            foreach (var def in All)
            {
                var current = def;
                if (!dir.Has(current.Id)) dir.Add(current.Id, () => Create(current));
            }
        }

        private static GameItem Create(Definition def)
        {
            EnsureSprites();
            var item = new GameItemElement(def.Id, "Items/itematlas", "unknown");
            item.SetName(def.Name);
            item.useSpriteFromMod = true;
            item.SetSprite(DredgeFishingMod.ModId, def.Id);
            var shape = new GridShapeBuilder(def.Cells, def.Cells);
            shape.SetData(def.Mask, def.Cells);
            item.SetShape(shape);
            item.unitValue = def.Price;
            item.EnableTag("IS_OWNED_TAG");
            item.SetGameItemType("HOUSEHOLD_GOOD");
            item.shortDescription = Loc.T("aquarium.desc", def.Capacity, def.Capacity);
            try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
            FishingTools.BuildTankWindow(item, def.Capacity, def.Name);
            AttachIcon(item, def);
            item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)(loaded =>
            {
                try {
                    EnsureSprites();
                    loaded.shortDescription = Loc.T("aquarium.desc", def.Capacity, def.Capacity);
                    FishingTools.ReloadTankState(loaded);
                    if (loaded is GameItemElement element) AttachIcon(element, def);
                }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] aquarium restore: " + e.Message); }
            }));
            return item;
        }
        private static void AttachIcon(GameItemElement item, Definition def)
        {
            try
            {
                item.ValidatePartialSprite();
                if (item.background?.image == null) return;
                item.background.image.alphaHitTestMinimumThreshold = 0f;
                var go = item.background.image.gameObject;
                var tick = go.GetComponent<AquariumIconTicker>();
                if (tick == null) tick = go.AddComponent<AquariumIconTicker>();
                tick.Icon = item.background.image;
                tick.Index = def.Col;
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] aquarium icon: " + e.Message); }
        }

        private const int IconSize = 486;
        private sealed class FishLayer
        {
            internal int X,Y,W,H;
            internal Color32[] Pixels;
            internal float AmpX,AmpY,Scale,Phase;
        }
        private sealed class IconArt
        {
            internal Texture2D Texture;
            internal Sprite Sprite;
            internal Color32[] Base, Frame;
            internal float[] Water, Plant;
            internal FishLayer[] Fish;
            internal int X0,Y0,X1,Y1;
            internal float Next;
            internal int Grid;
        }
        private static readonly IconArt[] Arts = new IconArt[3];

        internal static void EnsureSprites()
        {
            try
            {
                var loaded = ModLoader.Mods.Find(m => m.Manifest != null && m.Manifest.ID == DredgeFishingMod.ModId);
                if (loaded == null || loaded.Sprites == null) return;
                int grid = UISettings.current != null ? Mathf.Max(1, UISettings.current.gridSize) : 32;
                EnsureSprites(loaded, grid);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] aquarium atlas: " + e.Message); }
        }
        internal static void EnsureSprites(LoadedMod loaded, int grid)
        {
            if (loaded?.Sprites == null) return;
            Texture2D source = null;
            try
            {
                foreach (var def in All)
                {
                    var art = Arts[def.Col];
                    if (art == null)
                    {
                        if (source == null)
                        {
                            byte[] png = EmbeddedAssets.LoadBytes("Textures/Achievements/ach_ocean.png");
                            if (png == null) return;
                            source = new Texture2D(2,2,TextureFormat.RGBA32,false);
                            if (!ImageConversion.LoadImage(source,png,false)) return;
                        }
                        art = BuildArt(source, def.Col);
                        if (art == null) continue;
                        Arts[def.Col] = art;
                    }
                    if (art.Sprite == null || art.Grid != grid)
                    {
                        art.Grid = grid;
                        float ppu = IconSize * 100f / (def.Cells * Mathf.Max(1, grid));
                        art.Sprite = Sprite.Create(art.Texture,new Rect(0,0,IconSize,IconSize),new Vector2(.5f,.5f),ppu,0,SpriteMeshType.FullRect);
                        art.Sprite.name = def.Id;
                    }
                    loaded.Sprites[def.Id] = art.Sprite;
                }
            }
            finally { if (source != null) UnityEngine.Object.Destroy(source); }
        }

        // Atlas crop coordinates are shared with the original ach_rearing_0..2 icons.
        internal static int[] Crop(int col)
        {
            int left = col == 0 ? 0 : col == 1 ? 420 : 837;
            int right = col == 0 ? 420 : col == 1 ? 837 : 1263;
            int top = col == 2 ? 763 : 770;
            return new[]{left,top,right-left,1245-top};
        }
        internal static float Mask(float x,float y,float cx,float cy,float rx,float ry)
        {
            float dx=(x-cx)/rx,dy=(y-cy)/ry;
            float q = dx*dx+dy*dy;
            return Mathf.Clamp01((1f-q)*2.5f);
        }
        // Select the visible existing fish silhouettes in original crop pixel coordinates.
        // No new picture is generated; only original colored pixels become moving layers.
        private static int[][] FishPolygons(int col)
        {
            if(col==0)return new[]{new[]{128,205,145,190,172,190,193,193,206,164,228,165,247,177,257,187,281,194,296,207,295,216,277,224,260,226,249,240,234,255,210,255,221,233,207,230,183,248,157,249,169,220,141,221}};
            if(col==1)return new[]{new[]{116,226,135,213,158,214,173,201,169,181,187,183,207,195,223,200,242,211,244,220,235,231,222,236,204,252,190,267,179,272,178,253,160,246,142,258,119,250,140,233}};
            return new[]{
                new[]{136,162,148,166,155,185,169,182,184,177,202,188,221,198,239,208,242,222,235,231,216,233,201,244,178,244,165,237,155,229,129,224,118,217,133,205,136,193},
                new[]{281,205,287,219,282,234,297,237,306,247,303,258,307,267,291,278,279,291,259,300,246,296,235,289,217,290,203,283,200,272,211,258,226,252,244,247,260,242,272,228}
            };
        }
        internal static bool Inside(int[] p,float x,float y)
        {
            bool inside=false;
            for(int i=0,j=p.Length-2;i<p.Length;j=i,i+=2)
                if((p[i+1]>y)!=(p[j+1]>y)&&x<(p[j]-p[i])*(y-p[i+1])/(p[j+1]-p[i+1])+p[i])inside=!inside;
            return inside;
        }
        private static byte Channel(float v)=>(byte)Mathf.Clamp(Mathf.RoundToInt(v),0,255);
        private static Color32 Blend(Color32 bg,Color32 fg,float alpha)
        {
            return new Color32(Channel(bg.r+(fg.r-bg.r)*alpha),Channel(bg.g+(fg.g-bg.g)*alpha),
                Channel(bg.b+(fg.b-bg.b)*alpha),bg.a);
        }
        private static FishLayer CutFish(Color32[] source,bool[] erased,int[] polygon,int padX,int padY,int height,bool koi,
            float ampX,float ampY,float scale,float phase)
        {
            int l=IconSize,r=0,b=IconSize,t=0;
            for(int i=0;i<polygon.Length;i+=2)
            {
                int x=padX+polygon[i],y=padY+height-1-polygon[i+1];
                l=Math.Min(l,x);r=Math.Max(r,x);b=Math.Min(b,y);t=Math.Max(t,y);
            }
            var fish=new FishLayer{X=l,Y=b,W=r-l+1,H=t-b+1,AmpX=ampX,AmpY=ampY,Scale=scale,Phase=phase};
            fish.Pixels=new Color32[fish.W*fish.H];
            for(int y=b;y<=t;y++)for(int x=l;x<=r;x++)
            {
                if(!Inside(polygon,x+.5f-padX,height-1-(y+.5f-padY)))continue;
                int i=y*IconSize+x;
                Color32 c=source[i];
                if(c.a<245)continue;
                // Reject the surrounding blue/green water, retaining orange and pale translucent fins.
                erased[i]=true;
                float strength=Mathf.Clamp01((c.r-.59f*Mathf.Max(c.g,c.b)-4f)/35f);
                // Koi have pale fins tinted by the blue water; keep their original translucency.
                if(koi)strength=Mathf.Max(.30f,strength);
                if(strength<.04f)continue;
                fish.Pixels[(y-b)*fish.W+x-l]=new Color32(c.r,c.g,c.b,Channel(strength*255f));
            }
            return fish;
        }
        // Fill only the removed fish pixels, interpolating nearby original water in four directions.
        // Keep untouched surroundings, frame and alpha exactly the same.
        private static void RestoreWater(Color32[] source,Color32[] target,bool[] erased)
        {
            bool[] expanded=(bool[])erased.Clone();
            // Widen the water reconstruction just past fin edges to remove any baked-in remnants.
            for(int step=0;step<5;step++)
            {
                bool[] prev=(bool[])expanded.Clone();
                for(int y=1;y<IconSize-1;y++)for(int x=1;x<IconSize-1;x++)
                {
                    int i=y*IconSize+x;
                    if(prev[i]){expanded[i-1]=expanded[i+1]=expanded[i-IconSize]=expanded[i+IconSize]=true;}
                }
            }
            var hole=new List<int>();
            for(int y=0;y<IconSize;y++)for(int x=0;x<IconSize;x++)
            {
                int i=y*IconSize+x;
                if(!expanded[i]||source[i].a<245)continue;
                float rr=0,gg=0,bb=0,weights=0;
                for(int dir=0;dir<4;dir++)
                {
                    int dx=dir==0?-1:dir==1?1:0,dy=dir==2?-1:dir==3?1:0;
                    for(int distance=1;distance<110;distance++)
                    {
                        int sx=x+dx*distance,sy=y+dy*distance;
                        if(sx<0||sy<0||sx>=IconSize||sy>=IconSize)break;
                        int p=sy*IconSize+sx;
                        var c=source[p];
                        if(expanded[p]||c.a<245||c.r>.87f*Mathf.Max(c.g,c.b))continue;
                        float weight=1f/(distance+2);rr+=c.r*weight;gg+=c.g*weight;bb+=c.b*weight;weights+=weight;break;
                    }
                }
                if(weights>0)target[i]=new Color32(Channel(rr/weights),Channel(gg/weights),Channel(bb/weights),source[i].a);
                hole.Add(i);
            }
            // Relax the interpolated pixels in all directions; no horizontal/vertical smear stripes.
            float[] red=new float[target.Length],green=new float[target.Length],blue=new float[target.Length];
            for(int i=0;i<target.Length;i++){red[i]=target[i].r;green[i]=target[i].g;blue[i]=target[i].b;}
            for(int pass=0;pass<85;pass++)
                foreach(int i in hole)
                {
                    if(i%IconSize==0||i%IconSize==IconSize-1||i<IconSize||i>=target.Length-IconSize)continue;
                    red[i]=(red[i-1]+red[i+1]+red[i-IconSize]+red[i+IconSize])*.25f;
                    green[i]=(green[i-1]+green[i+1]+green[i-IconSize]+green[i+IconSize])*.25f;
                    blue[i]=(blue[i-1]+blue[i+1]+blue[i-IconSize]+blue[i+IconSize])*.25f;
                }
            foreach(int i in hole)
            {
                float grain=((i*37%101)-50)*.035f;
                target[i]=new Color32(Channel(red[i]+grain),Channel(green[i]+grain),Channel(blue[i]+grain),source[i].a);
            }
        }
        private static IconArt BuildArt(Texture2D src, int col)
        {
            var rect=Crop(col);
            if(src.width<rect[0]+rect[2]||src.height<rect[1]+rect[3])return null;
            int count=IconSize*IconSize,w=rect[2],h=rect[3],padX=(IconSize-w)/2,padY=(IconSize-h)/2;
            var original=src.GetPixels32();
            var source=new Color32[count];
            var art=new IconArt{Texture=new Texture2D(IconSize,IconSize,TextureFormat.RGBA32,true),Base=new Color32[count],
                Frame=new Color32[count],Water=new float[count],Plant=new float[count],
                X0=padX+15,Y0=padY+110,X1=padX+w-15,Y1=padY+h-85};
            art.Texture.name="aquarium_art_"+col;art.Texture.filterMode=FilterMode.Trilinear;art.Texture.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int i=(y+padY)*IconSize+x+padX;
                var c=original[(src.height-rect[1]-h+y)*src.width+rect[0]+x];
                source[i]=c;art.Base[i]=c;
                if(c.a<245)continue;
                float u=x/(float)w,v=y/(float)h;
                float water=col==0?Mask(u,v,.50f,.49f,.39f,.32f):
                    col==1?Mask(u,v,.43f,.49f,.26f,.31f):Mask(u,v,.50f,.48f,.33f,.28f);
                float blue=Mathf.Clamp01((Mathf.Max(c.b,c.g)-c.r)/45f);
                art.Water[i]=water*blue;
                art.Plant[i]=water*Mask(u,v,.26f,.30f,.19f,.23f)*blue;
            }
            var polygons=FishPolygons(col);var erased=new bool[count];
            art.Fish=new FishLayer[polygons.Length];
            for(int k=0;k<polygons.Length;k++)
            {
                float ampX=col==0?44f:col==1?22f:21f;
                float ampY=col==0?16f:col==1?23f:17f;
                float scale=col==0?.90f:col==1?.75f:.82f;
                art.Fish[k]=CutFish(source,erased,polygons[k],padX,padY,h,col==2,ampX,ampY,scale,k*2.9f+col*.73f);
            }
            RestoreWater(source,art.Base,erased);
            RenderFrame(art,0f);
            art.Texture.SetPixels32(art.Frame);art.Texture.Apply(true,false);
            return art;
        }
        private static void DrawFish(IconArt art,FishLayer fish,float time)
        {
            float phase=time*.88f+fish.Phase;
            float heading=Mathf.Cos(phase);
            float scaleX=fish.Scale*(.76f+.24f*Mathf.Abs(heading));
            float scaleY=fish.Scale*(1f+.025f*Mathf.Sin(time*7f+fish.Phase));
            float cx=fish.X+fish.W*.5f+fish.AmpX*Mathf.Sin(phase);
            float cy=fish.Y+fish.H*.5f+fish.AmpY*Mathf.Sin(phase*1.45f+.6f);
            int w=Math.Max(1,Mathf.RoundToInt(fish.W*scaleX)),h=Math.Max(1,Mathf.RoundToInt(fish.H*scaleY));
            int left=Mathf.RoundToInt(cx-w*.5f), bottom=Mathf.RoundToInt(cy-h*.5f);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int dx=left+x,dy=bottom+y;
                if(dx<0||dy<0||dx>=IconSize||dy>=IconSize)continue;
                int sx=Mathf.Clamp((int)(x/scaleX),0,fish.W-1),sy=Mathf.Clamp((int)(y/scaleY),0,fish.H-1);
                if(heading<0)sx=fish.W-1-sx;
                var c=fish.Pixels[sy*fish.W+sx];if(c.a==0)continue;
                int i=dy*IconSize+dx;
                var bg=art.Frame[i];
                // Guard the ornate frame and opaque water/glass boundary.
                if(bg.a<245||art.Water[i]<.06f&&bg.r>.90f*Mathf.Max(bg.g,bg.b))continue;
                art.Frame[i]=Blend(bg,c,c.a/255f);
            }
        }
        private static void RenderFrame(IconArt art,float time)
        {
            Array.Copy(art.Base,art.Frame,art.Base.Length);
            for(int y=art.Y0;y<art.Y1;y++)
            {
                float wave=Mathf.Sin(y*.044f-time*2.8f);
                float stalk=Mathf.Sin(y*.029f-time*2.2f)*3f;
                for(int x=art.X0;x<art.X1;x++)
                {
                    int i=y*IconSize+x;float light=art.Water[i],plant=art.Plant[i];
                    if(light+plant<=.001f)continue;
                    // Water moves through light/caustic brightness, not whole-icon warping.
                    var c=art.Base[i];
                    if(plant>.005f)
                    {
                        int sx=Mathf.Clamp(x-Mathf.RoundToInt(stalk*plant),0,IconSize-1);
                        var q=art.Base[y*IconSize+sx];
                        if(q.a>=245)c=Blend(c,q,plant);
                    }
                    float glint=light*(wave*.06f+Mathf.Sin(x*.035f+y*.07f+time*2.9f)*.035f);
                    art.Frame[i]=new Color32(Channel(c.r*(1+glint)),Channel(c.g*(1+glint)),Channel(c.b*(1+glint)),c.a);
                }
            }
            for(int j=0;j<6;j++)
            {
                int x=art.X0+Mathf.RoundToInt((art.X1-art.X0)*(.28f+.085f*j)+Mathf.Sin(time*2+j)*4f);
                float rise=(time*(.08f+.012f*j)+j*.19f)%1f;
                int y=art.Y0+Mathf.RoundToInt((art.Y1-art.Y0)*(.14f+.68f*rise));
                int rad=2+j%3;
                for(int dy=-rad;dy<=rad;dy++)for(int dx=-rad;dx<=rad;dx++){
                    int px=x+dx,py=y+dy;
                    if(px<0||py<0||px>=IconSize||py>=IconSize)continue;
                    int idx=py*IconSize+px;
                    float d=dx*dx+dy*dy;
                    if(d<=(rad*rad)&&d>=(rad-1)*(rad-1)&&art.Water[idx]>.25f)
                        art.Frame[idx]=Blend(art.Frame[idx],new Color32(174,245,249,255),.20f+.25f*art.Water[idx]);
                }
            }
            foreach(var fish in art.Fish)DrawFish(art,fish,time);
        }
        // Shared native-resolution texture, updated at most once per visible tier per 0.10s.
        internal static void Tick(int col, Image image)
        {
            if(col<0||col>=Arts.Length||image==null||!image.isActiveAndEnabled||image.canvasRenderer.cull)return;
            var art=Arts[col];
            if(art==null||image.sprite==null||image.sprite.texture!=art.Texture)return;
            float time=Time.unscaledTime;
            if(time<art.Next)return;
            art.Next=time+.10f;
            RenderFrame(art,time);
            art.Texture.SetPixels32(art.Frame);art.Texture.Apply(true,false);
        }
    }
    public sealed class AquariumIconTicker : MonoBehaviour
    {
        internal int Index;
        internal Image Icon;
        private void Update() { DecorativeAquariums.Tick(Index,Icon); }
    }
}
