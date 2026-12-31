using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// 「暗涌图鉴」——仿原版鉴定指南书的 PaperUI 书本。
    /// 跨页：每页左右各一条鱼（#编号 + 名字 / 鱼图 / 活跃时段 + 已捕获次数 / 介绍 / 基础价值 + 历史最大记录 / 畸变品种缩略图）。
    /// 未获得：只显示问号；获得后：显示真实信息。不显示地点/近海/工具这类本 mod 没有的字段。
    /// </summary>
    public static class CodexBook
    {
        public const string BookId = "dredge_codex";
        public const string ItemId = "dredge_codex";
        public const string FullId = DredgeFishingMod.ModId + ":" + BookId;
        public const string BgSprite = "dredge_codex_bg";
        public const string SlotSprite = "dredge_codex_slot";
        public const string ItemSprite = "dredge_codex";
        // 显示名/简介走本地化（暗涌图鉴 / Dredge Codex），物品 id 不变。
        public static string ItemName { get { return Loc.T("codex.name"); } }
        public static string ItemDesc { get { return Loc.T("codex.desc"); } }

        // 物品占格：2 格宽 × 3 格高（6 格，mask 按行展开宽 2）。
        public const int W = 2;
        public const int H = 3;
        public const string Mask = "111111";

        // 图鉴解锁 / 捕获记录按存档保存：以字符串 tag 写在图鉴书物品自己身上，随物品进存档。
        // 格式： "fishId,count,maxCm;fishId,count,maxCm;..."（maxCm 用 InvariantCulture）。
        public const string DexTag = "DREDGE_DEX_TAG";

        // 设计坐标（= 背景贴图 dredge_codex_bg.png 的 1400x880 像素），显示时整体缩到 1240x780（放大到接近全屏）。
        const float DesignW = 1400f;
        const float DesignH = 880f;
        const float DisplayW = 1240f;
        const float DisplayH = 780f;
        const float PageLeftX = 24f;
        const float PageRightX = 710f;
        const float SideOffsetX = 43f;   // 页内左边距
        const float SideWidth = 580f;    // 页内内容宽

        // 配色（棱彩星图：深空玻璃 + 全息彩虹，与背景贴图一致）
        const string HexInk = "#F2F6FF";         // 主文字（鱼名 / 数值）
        const string HexDimInk = "#9AB8F2";      // 小标签 / 单位
        const string HexGold = "#FFE39A";        // 活跃时段
        const string HexDesc = "#DCE8FF";        // 介绍正文
        const string HexSil = "#40509E";         // 未解锁鱼影（深空玻璃上的阴影色）
        const string HexAbName = "#D5DDFF";      // 畸变变种名
        const string HexNum = "#8FF0FF";         // 编号冰青
        const string HexLocked = "#7C8CC6";      // 玻璃底上的未解锁灰蓝
        const string HexLockedNavy = "#8F9FD8";  // 深底介绍区的未解锁淡蓝
        const string HexCountLabel = "#2B2F7A";  // 亮色彩虹胶囊上的标签（深靛蓝）
        const string HexCountNum = "#0B0F32";    // 亮色彩虹胶囊上的次数（近黑靛蓝）
        const string HexPageNum = "#FFE7A6";     // 底部页码（暖金白）

        public class CodexEntry
        {
            public int Number;
            public FishRecord Main;
            public List<FishRecord> Variants = new List<FishRecord>();
        }

        static readonly List<CodexEntry> _entries = new List<CodexEntry>();
        static bool _prepared;

        static readonly int[] Slots1 = { 1 };
        static readonly int[] Slots2 = { 0, 2 };
        static readonly int[] Slots3 = { 0, 1, 2 };

        public static int FishPageCount { get { return (_entries.Count + 1) / 2; } }
        public static int PageCount { get { return FishPageCount + 1; } } // 最后一页是残页拼图页

        // ---------------------------------------------------------------- setup

        /// <summary>整理图鉴条目：103 条普通鱼按 FishData 顺序编号，畸变变种挂到对应基础鱼名下；无基础鱼的畸变单独成条。</summary>
        public static void Prepare()
        {
            if (_prepared) return;
            _prepared = true;
            _entries.Clear();

            Regex abRegex = new Regex(@"^(.+)_ab_\d+$", RegexOptions.Compiled);
            HashSet<string> baseIds = new HashSet<string>();
            foreach (FishRecord f in FishData.All)
            {
                if (!f.Aberration && !baseIds.Contains(f.Id)) baseIds.Add(f.Id);
            }

            Dictionary<string, List<FishRecord>> byBase = new Dictionary<string, List<FishRecord>>();
            List<FishRecord> orphans = new List<FishRecord>();
            foreach (FishRecord f in FishData.All)
            {
                if (!f.Aberration) continue;
                Match m = abRegex.Match(f.Id);
                string baseId = m.Success ? m.Groups[1].Value : null;
                if (baseId != null && baseIds.Contains(baseId))
                {
                    List<FishRecord> list;
                    if (!byBase.TryGetValue(baseId, out list))
                    {
                        list = new List<FishRecord>();
                        byBase[baseId] = list;
                    }
                    list.Add(f);
                }
                else
                {
                    orphans.Add(f);
                }
            }

            int number = 0;
            foreach (FishRecord f in FishData.All)
            {
                if (f.Aberration) continue;
                CodexEntry e = new CodexEntry { Number = ++number, Main = f };
                List<FishRecord> vars;
                if (byBase.TryGetValue(f.Id, out vars))
                {
                    vars.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
                    e.Variants.AddRange(vars);
                }
                _entries.Add(e);
            }
            foreach (FishRecord f in orphans)
            {
                _entries.Add(new CodexEntry { Number = ++number, Main = f });
            }

            Debug.Log("[DredgeFishing] codex prepared: entries=" + _entries.Count + " pages=" + PageCount);
        }

        /// <summary>注册 PaperUI 书本数据 + 自己的图鉴物品工厂（可在 ModItemDirectory 初始化时或之后调用，幂等）。</summary>
        public static void Register(ModItemDirectory dir)
        {
            Prepare();
            RegisterBook();
            if (dir != null)
            {
                _dir = dir;
                GuideGift.Register(dir);
                if (!dir.Has(ItemId))
                {
                    dir.Add(ItemId, () => CreateItem());
                }
            }
        }

        static ModItemDirectory _dir;

        /// <summary>确保图鉴物品工厂已挂到 ModItemDirectory（书数据也一并补注册）。进存档/新游戏时调用一次。</summary>
        public static void EnsureItemRegistered()
        {
            try
            {
                Prepare();
                RegisterBook();
                // v3.11.24：同一进程里“回主菜单 → 再开新档 / 再读档”时，游戏不会重置 DirectoryMaster，
                // 新场景里的 ModItemDirectory 会因“重复目录”被丢弃（不登记、不初始化），DirectoryMaster
                // 里仍然只有上一个场景那份已登记的目录。此前这里拿到新场景的未登记目录后调用 dir.Add，
                // 会先把已登记目录里的 dredge_codex 工厂 Remove 掉，再塞进查不到的新目录 → 物品退化成
                // 问号占位（名字显示成 dredge_codex）。所以先看登记在册的目录里还有没有工厂，有就什么都不做；
                // 真的缺了才补，并且补回当初那份已登记目录（即使它所属场景已卸载，factoryDictionary 仍是登记在册的那份）。
                Func<GameItem> existing = null;
                try { existing = DirectoryMaster.GetFactory<GameItem>(ItemId); } catch { }
                if (existing != null) { GuideGift.Register(_dir); return; }

                ModItemDirectory dir = _dir;
                if (ReferenceEquals(dir, null) || dir.factoryDictionary == null)
                {
                    dir = UnityEngine.Object.FindObjectOfType<ModItemDirectory>();
                    if (dir == null || dir.factoryDictionary == null) return;
                    _dir = dir;
                }
                GuideGift.Register(dir);
                if (!dir.Has(ItemId)) dir.Add(ItemId, () => CreateItem());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] codex item register failed: " + e.Message);
            }
        }

        static void RegisterBook()
        {
            try
            {
                // 若注册表里的书条目被清掉（例如运行期卸载/重载 mod），需要重新注册。
                PaperBookRegistry.Entry entry = PaperBookRegistry.Get(FullId);
                if (entry == null || entry.data == null)
                {
                    PaperBookData data = BuildBookData();
                    entry = PaperBookRegistry.Register(DredgeFishingMod.ModId, data);
                    _hookedEntry = null;
                }
                if (entry != null && !ReferenceEquals(_hookedEntry, entry))
                {
                    PaperBookRegistry.OnOpened(FullId, OnBookOpened);
                    _hookedEntry = entry;
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] codex book register failed: " + e);
            }
        }

        static PaperBookRegistry.Entry _hookedEntry;

        // ---------------------------------------------------------------- book data

        static PaperBookData BuildBookData()
        {
            PaperBookData data = new PaperBookData
            {
                id = BookId,
                title = ItemName,
                background = BgSprite,
                designWidth = DesignW,
                designHeight = DesignH,
                width = DisplayW,
                height = DisplayH,
                posX = 0f,
                posY = 0f,
                sounds = true,
                draggable = true,
                zoomable = true,
                item = null
            };

            List<PaperElementData> tpl = new List<PaperElementData>();
            AddSide(tpl, "L_", PageLeftX);
            AddSide(tpl, "R_", PageRightX);
            data.templates.Add(new PaperTemplateData { id = "codex_spread", elements = tpl });

            for (int p = 0; p < FishPageCount; p++)
            {
                data.pages.Add(new PaperPageData
                {
                    name = "Page " + (p + 1),
                    template = "codex_spread",
                    slots = new Dictionary<string, string>()
                });
            }
            data.pages.Add(new PaperPageData
            {
                name = Loc.T("codex.trail.page"),
                elements = BuildTrailElements(),
                slots = new Dictionary<string, string>()
            });

            data.chrome = PaperStarters.DefaultChrome(new Vector2(DesignW, DesignH), DisplayW / DesignW);
            foreach (PaperElementData el in data.chrome)
            {
                if (el.action == "page_indicator")
                {
                    el.fontSize = 26f;
                    el.color = HexPageNum;
                    continue;
                }
                // 棱彩图标按钮：显式指定 mod 自带贴图（默认 paper_buttons_* 在 mod 书里解析不到，会退化成蓝色方块）
                if (el.action == "close" || el.action == "zoom" || el.action == "flip_left" || el.action == "flip_right")
                {
                    const float Btn = 40f;
                    float cx = el.x + el.w * 0.5f;
                    float cy = el.y + el.h * 0.5f;
                    if (el.action == "close" || el.action == "zoom")
                    {
                        // 右上角两枚按钮：右缘对齐、顶边对齐
                        el.x = (el.x + el.w) - Btn;
                        el.y = 5.5f;
                    }
                    else
                    {
                        // 底部左右翻页箭头：保持原中心点
                        el.x = cx - Btn * 0.5f;
                        el.y = cy - Btn * 0.5f;
                    }
                    el.w = Btn;
                    el.h = Btn;
                    el.sprite = "dredge_codex_btn_" + el.action;
                    el.hoverSprite = el.sprite + "_hi";
                }
            }
            return data;
        }

        static PaperElementData Txt(string id, float x, float y, float w, float h, float fontSize, string style, string color, string align, string valign, bool wrap)
        {
            return new PaperElementData
            {
                type = "text",
                id = id,
                x = x,
                y = y,
                w = w,
                h = h,
                text = "",
                style = style,
                fontSize = fontSize,
                color = color,
                align = align,
                valign = valign,
                wrap = wrap
            };
        }

        static PaperElementData Img(string id, float x, float y, float w, float h, string sprite, string fit,
            bool silhouette = false, string color = null)
        {
            return new PaperElementData
            {
                type = "image",
                id = id,
                x = x,
                y = y,
                w = w,
                h = h,
                sprite = sprite ?? "",
                fit = fit,
                silhouette = silhouette,
                color = color
            };
        }

        /// <summary>一页里左（或右）半边的所有元素。坐标与 build_codex_assets.py 中的版式常量一一对应。</summary>
        static void AddSide(List<PaperElementData> tpl, string p, float PX)
        {
            float x0 = PX + SideOffsetX;      // 内容左缘
            float x1 = x0 + SideWidth;        // 内容右缘

            // 编号 + 名字（居中：编号小号暖金棕 + 名字大号粗体；底下有手绘风横线）
            tpl.Add(Txt(p + "title", x0, 18f, SideWidth, 56f, 38f, "meta_header", HexInk, "center", "middle", false));

            // 鱼图：已解锁显示原色贴图；未解锁显示同一条鱼的剪影（仿《渔帆暗涌》图鉴的黑色鱼影）
            tpl.Add(Img(p + "img", x0 + 26f, 98f, 528f, 244f, null, "fit"));
            tpl.Add(Img(p + "sil", x0 + 26f, 98f, 528f, 244f, null, "fit", true, HexSil));

            // 深蓝横幅：左=活跃时段，右=浅色条「捕获次数 N」（浅色条宽 252，左侧留出菱形）
            tpl.Add(Txt(p + "time", x0 + 20f, 369f, 280f, 34f, 22f, "meta_header", HexGold, "left", "middle", false));
            tpl.Add(Txt(p + "count", x1 - 252f + 38f, 369f, 208f, 34f, 25f, "meta_header", HexInk, "left", "middle", false));

            // 介绍
            tpl.Add(Txt(p + "desc", x0 + 22f, 410f, 536f, 80f, 19f, "body", HexDesc, "left", "top", true));

            // 两张浅色信息卡：基础价值 / 历史最大记录（小标签 + 细分隔线 + 大数值带小单位）
            tpl.Add(Txt(p + "valLabel", x0 + 16f, 512f, 250f, 22f, 15f, "label", HexDimInk, "left", "middle", false));
            tpl.Add(Txt(p + "val", x0 + 16f, 542f, 252f, 52f, 32f, "meta_header", HexInk, "left", "middle", false));
            tpl.Add(Txt(p + "recLabel", x1 - 282f + 16f, 512f, 250f, 22f, 15f, "label", HexDimInk, "left", "middle", false));
            tpl.Add(Txt(p + "rec", x1 - 282f + 16f, 542f, 252f, 52f, 32f, "meta_header", HexInk, "left", "middle", false));

            // 畸变品种：两侧细线夹标题 + 3 个缩略图槽位（1 个放中间，2 个放两侧，3 个铺满）
            tpl.Add(Txt(p + "abLabel", x0, 600f, SideWidth, 32f, 21f, "meta_header", HexInk, "center", "middle", false));
            for (int k = 0; k < 3; k++)
            {
                float bx = x0 + 26f + k * 184f;
                float by = 636f;
                tpl.Add(Img(p + "ab" + k + "box", bx, by, 152f, 152f, SlotSprite, "stretch"));
                tpl.Add(Img(p + "ab" + k + "img", bx + 8f, by + 8f, 136f, 136f, null, "fit"));
                tpl.Add(Img(p + "ab" + k + "sil", bx + 8f, by + 8f, 136f, 136f, null, "fit", true, HexSil));
                tpl.Add(Txt(p + "ab" + k + "name", bx - 16f, 790f, 184f, 24f, 18f, "body", HexAbName, "center", "middle", false));
            }
        }

        // ---------------------------------------------------------------- item

        public static GameItem CreateItem()
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();

                GameItemElement item = new GameItemElement(ItemId, "Items/itematlas", "unknown");
                item.SetName(ItemName);
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, ItemSprite);
                item.SetShape(NewCanonicalShape());
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

                item.shortDescription = ItemDesc;
                item.unitValue = 50L;
                item.EnableTag("DOCUMENT");
                item.SetGameItemType("DOCUMENT");
                item.EnableTag("IMPORTANT_TAG");
                item.EnableTag("GUIDE_PAPER_TAG");
                item.EnableTag("IS_OWNED_TAG");
                try { BookHelper.InitPaperGuide(item); } catch { }
                AttachBehavior(item, true);
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                return item;
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] codex item create failed: " + e);
                return null;
            }
        }

        /// <summary>
        /// 给图鉴物品挂上激活 / 翻书回调（v3.11.1 起读档后会重复调用一次，避免其它模组克隆 / 重建物品时
        /// 丢掉 lambda 回调导致图鉴无法打开）。bindNoteTarget 只在工厂创建时绑定一次即可。
        /// </summary>
        static void AttachBehavior(GameItem item, bool bindNoteTarget)
        {
            if (item == null) return;
            // v3.11.7：图鉴要像原版可拖动物品一样左键长按拖动、双击打开。
            // activateDefault=true 会让原版 ItemDefaultActivateHandler 在按下瞬间抢走激活（导致单击就开书且拖不动）。
            try { item.activateDefault = false; } catch { }
            try { item.EnableTag("IS_OWNED_TAG"); } catch { }
            try { item.EnableTag("GUIDE_PAPER_TAG"); } catch { }
            item.canActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => HealthData.CanRead();
            item.mayActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => HealthData.CanRead();
            item.onActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) =>
            {
                OpenBook();
            };
            if (!bindNoteTarget) return;
            // v3.11.0：把线索纸条拖到图鉴上 → 消耗纸条并解锁最后一页对应残页。
            Func<GameItem, GameItem, bool> canNoteTarget = (dragged, target) =>
            {
                try
                {
                    if (target == null || target.identifier != ItemId) return false;
                    int idx;
                    return LoreNotes.IsNote(dragged, out idx) && !LoreNotes.IsUnlocked(idx);
                }
                catch { return false; }
            };
            Action<GameItem, GameItem> onNoteTarget = (dragged, target) =>
            {
                try
                {
                    int idx;
                    if (!LoreNotes.IsNote(dragged, out idx)) return;
                    if (LoreNotes.IsUnlocked(idx)) return;
                    if (LoreNotes.AbsorbNote(dragged))
                    {
                        try
                        {
                            StoreUIManager.Instance.Notify(Loc.T("note.absorbed", LoreNotes.UnlockedCount, LoreNotes.Count));
                            AudioManager.Instance.Play2("click_vintage");
                        }
                        catch { }
                    }
                }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] note absorb failed: " + e.Message); }
            };
            item.canItemTargetThisFunc = canNoteTarget;
            item.mayItemTargetThisFunc = canNoteTarget;
            item.onItemTargetThisFunc = onNoteTarget;
        }

        internal static GridShapeBuilder NewCanonicalShape()
        {
            GridShapeBuilder shape = new GridShapeBuilder(W, H);
            shape.SetData(Mask, W);
            return shape;
        }

        // 旧存档里 1×1 的图鉴书（v2.12.0 及以前）需要识别出来替换成 2×3 新书。
        static bool IsCanonicalShape(GameItem item)
        {
            try
            {
                GridShape sh = item != null ? item.shape : null;
                if (sh == null || sh.width != W || sh.height != H) return false;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        if (sh.GetLocal(x, y) != 1) return false;
                return true;
            }
            catch { return false; }
        }

        // ---------------------------------------------------------------- opening & filling

        /// <summary>把当前存档里所有图鉴书物品的激活回调重新挂一遍（防回调丢失）。</summary>
        public static void RebindLoadedBooks()
        {
            try
            {
                List<GameItem> books = FindBookItems();
                for (int i = 0; i < books.Count; i++)
                {
                    if (books[i] != null) AttachBehavior(books[i], false);
                }
            }
            catch { }
        }

        /// <summary>销毁上一个场景 / 上一次打开的 PaperUI，强制下次在本次场景的 Canvas 层上重建。</summary>
        public static void ResetOpenUI()
        {
            try
            {
                PaperBookRegistry.Entry entry = PaperBookRegistry.Get(FullId);
                if (entry == null) return;
                PaperUI old = entry.open;
                entry.open = null;
                if (old != null)
                {
                    try { if (old.IsAlive) old.Close(); } catch { }
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] codex reset ui failed: " + e.Message); }
        }

        static bool UiOnCurrentPaperLayer(PaperUI ui)
        {
            try
            {
                if (ui == null || !ui.IsAlive) return false;
                CustomUIManager mgr = CustomUIManager.Instance;
                if (mgr == null) return true;
                // 场景里没有 paper 锚点时走常驻 overlay 层，跨场景仍有效，不按场景锚点判定。
                if (!CustomUIManager.HasLayer("paper")) return true;
                RectTransform expected = mgr.GetLayerRoot("paper");
                if (expected == null) return true;
                Transform root = ui.Root.transform;
                return root == expected || root.IsChildOf(expected);
            }
            catch { return true; }
        }

        /// <summary>
        /// 图鉴激活入口（v3.11.1 起统一走这里）：
        /// 1) 每次打开前确保书数据已注册、物品回调已重挂；
        /// 2) 若 PaperUI 还挂在旧场景 / 旧 Canvas 层上，销毁后重建；
        /// 3) 首次打开失败时清掉坏的 entry.open 再重试，并把结果写入日志便于排查。
        /// </summary>
        public static void OpenBook()
        {
            try
            {
                RegisterBook();
                RebindLoadedBooks();
                PaperBookRegistry.Entry entry = PaperBookRegistry.Get(FullId);
                if (entry != null && entry.open != null && entry.open.IsAlive && !UiOnCurrentPaperLayer(entry.open))
                {
                    Debug.Log("[DredgeFishing] codex UI was on a stale canvas, rebuilding");
                    try { entry.open.Close(); } catch { }
                    entry.open = null;
                }
                PaperUI ui = PaperBookRegistry.Open(FullId);
                if (ui == null || !ui.IsAlive)
                {
                    Debug.LogWarning("[DredgeFishing] codex open returned null/dead UI, retrying from fresh registration");
                    RegisterBook();
                    entry = PaperBookRegistry.Get(FullId);
                    if (entry != null) entry.open = null;
                    ui = PaperBookRegistry.Open(FullId);
                }
                if (ui == null || !ui.IsAlive)
                {
                    Debug.LogWarning("[DredgeFishing] codex open FAILED: UI unavailable");
                    return;
                }
                OnBookOpened(ui);
                ui.Show();
                // 若旧 UI 被销毁后新建，首帧 Root 可能尚未激活，再 Show 一次确保置顶。
                try { if (ui.IsAlive && !ui.Root.activeSelf) ui.Show(); } catch { }
                try { CodexSideTabs.Attach(ui); } catch { }
                Debug.Log("[DredgeFishing] codex opened ok");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] codex open failed: " + e);
            }
        }

        static void OnBookOpened(PaperUI ui)
        {
            try
            {
                ui.PageShown -= PageShownHandler;
                ui.PageShown += PageShownHandler;
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] codex bind failed: " + e);
            }
        }

        static void PageShownHandler(PaperUI ui, int page)
        {
            try { FillPage(ui, page); }
            catch (Exception e) { Debug.LogError("[DredgeFishing] codex fill failed: " + e); }
            try { CodexSideTabs.EnsureAttached(ui); } catch { }
        }

        static void FillPage(PaperUI ui, int page)
        {
            if (page >= FishPageCount)
            {
                try { FillTrailPage(ui); }
                catch (Exception e) { Debug.LogError("[DredgeFishing] codex trail page fill failed: " + e); }
                return;
            }
            for (int side = 0; side < 2; side++)
            {
                string p = side == 0 ? "L_" : "R_";
                int idx = page * 2 + side;
                if (idx < 0 || idx >= _entries.Count)
                {
                    HideSide(ui, p);
                }
                else
                {
                    FillSide(ui, p, _entries[idx]);
                }
            }
        }

        // 最后一页：只占右侧单页的 7 块撕开的残页，空位只显示剪影；解锁后显示旧纸材质 + 文字。
        // 碎片尺寸 = build_ui_art.py 中的 TRAIL_SIZES（围绕右页 x 740..1340 / y 78..700 不规则拼接）。
        static readonly float[,] TrailRects =
        {
            { 740f,  84f, 294f, 186f },
            { 1040f, 78f, 302f, 190f },
            { 738f, 264f, 206f, 186f },
            { 944f, 262f, 196f, 194f },
            { 1140f, 264f, 200f, 188f },
            { 742f, 452f, 294f, 244f },
            { 1040f, 450f, 300f, 250f },
        };

        static List<PaperElementData> BuildTrailElements()
        {
            List<PaperElementData> list = new List<PaperElementData>();
            // v3.11.7：先盖一张不透明的右页星空底板，遮住底图（dredge_codex_bg.png）上属于普通鱼页的
            // 鱼框 / 信息卡 / 占位方框线；否则残页之间的缝隙会把这些彩色线框透出来。
            list.Add(Img("T_backdrop", 720f, 32f, 660f, 816f, "dredge_trail_blank", "stretch"));
            // 左页：夜间灵鱼的图鉴介绍（对应背景左页的画框 / 横幅 / 两张信息卡）
            list.Add(Txt("T_sp_title", 67f, 10f, 580f, 40f, 32f, "meta_header", HexInk, "center", "middle", false));
            list.Add(Txt("T_sp_tag", 67f, 48f, 580f, 22f, 14f, "label", HexDimInk, "center", "middle", false));
            list.Add(Img("T_sp_glow", 237f, 98f, 240f, 240f, "dredge_spirit_glow", "fit"));
            list.Add(Img("T_sp_fish", 203f, 102f, 308f, 228f, "dredge_spirit_fish", "fit"));
            // 未捕获时只显示灵鱼剪影（仿鱼类图鉴的未解锁剪影）
            list.Add(Img("T_sp_fish_sil", 203f, 102f, 308f, 228f, "dredge_spirit_fish", "fit", true, HexSil));
            list.Add(Txt("T_sp_desc", 86f, 404f, 556f, 80f, 15f, "body", HexDesc, "left", "top", true));
            list.Add(Txt("T_sp_condLabel", 82f, 510f, 250f, 20f, 14f, "label", HexDimInk, "left", "middle", false));
            list.Add(Txt("T_sp_cond", 82f, 538f, 260f, 50f, 19f, "meta_header", HexInk, "left", "middle", true));
            list.Add(Txt("T_sp_durLabel", 410f, 510f, 230f, 20f, 14f, "label", HexDimInk, "left", "middle", false));
            list.Add(Txt("T_sp_dur", 410f, 538f, 230f, 50f, 30f, "meta_header", HexInk, "left", "middle", false));
            list.Add(Txt("T_sp_effect", 76f, 624f, 562f, 84f, 17f, "body", HexDesc, "center", "top", true));
            // 捕获次数：写在描述面板右上角的粉色横幅胶囊里（避开左侧菱形装饰）
            list.Add(Txt("T_sp_caught", 432f, 369f, 208f, 28f, 16f, "meta_header", HexCountNum, "center", "middle", false));
            // 右页：残页拼合（7 块残页只占单页）
            // 全部内容限制在右页（PageRightX 710 + 内容宽 580 → x 740..1340）
            list.Add(Txt("T_head", 740f, 14f, 600f, 48f, 30f, "meta_header", HexGold, "center", "middle", false));
            list.Add(Txt("T_sub", 740f, 742f, 600f, 40f, 19f, "body", HexDimInk, "center", "middle", false));
            for (int i = 0; i < LoreNotes.Count && i < TrailRects.GetLength(0); i++)
            {
                float x = TrailRects[i, 0], y = TrailRects[i, 1], w = TrailRects[i, 2], h = TrailRects[i, 3];
                string frag = "dredge_trail_frag_" + i;
                list.Add(Img("T_f" + i + "_img", x, y, w, h, frag, "stretch"));
                list.Add(Img("T_f" + i + "_sil", x, y, w, h, frag, "stretch", true, HexSil));
                list.Add(Txt("T_f" + i + "_txt", x + 18f, y + 14f, w - 36f, h - 28f, 16f, "body", "#271810", "left", "top", true));
            }
            return list;
        }

        static void FillTrailPage(PaperUI ui)
        {
            // 左页：灵鱼介绍（未捕获时和普通鱼页一样只显示问号与剪影，不泄露任何信息）
            int spiritCaught = TideRoomState.SpiritCaught;
            bool spiritUnlocked = spiritCaught > 0;
            string locked = "<color=" + HexLocked + ">" + Loc.T("common.locked") + "</color>";
            string lockedNavy = "<color=" + HexLockedNavy + ">" + Loc.T("common.locked") + "</color>";
            ui.SetText("T_sp_title", spiritUnlocked ? Loc.T("codex.spirit.title") : locked);
            ui.SetText("T_sp_tag", spiritUnlocked ? Loc.T("codex.spirit.tag") : "");
            ui.SetText("T_sp_desc", spiritUnlocked ? Loc.T("codex.spirit.desc") : lockedNavy);
            ui.SetText("T_sp_condLabel", spiritUnlocked ? Loc.T("codex.spirit.condLabel") : "");
            ui.SetText("T_sp_cond", spiritUnlocked ? Loc.T("codex.spirit.cond") : "");
            ui.SetText("T_sp_durLabel", spiritUnlocked ? Loc.T("codex.spirit.durLabel") : "");
            ui.SetText("T_sp_dur", spiritUnlocked ? Loc.T("codex.spirit.dur") : "");
            ui.SetText("T_sp_effect", spiritUnlocked ? Loc.T("codex.spirit.effect") : "");
            ui.SetText("T_sp_caught", spiritUnlocked ? Loc.T("codex.spirit.caught", spiritCaught) : "");
            ui.SetVisible("T_sp_tag", spiritUnlocked);
            ui.SetVisible("T_sp_condLabel", spiritUnlocked);
            ui.SetVisible("T_sp_cond", spiritUnlocked);
            ui.SetVisible("T_sp_durLabel", spiritUnlocked);
            ui.SetVisible("T_sp_dur", spiritUnlocked);
            ui.SetVisible("T_sp_effect", spiritUnlocked);
            ui.SetVisible("T_sp_caught", spiritUnlocked);
            ui.SetVisible("T_sp_glow", spiritUnlocked);
            ui.SetVisible("T_sp_fish", spiritUnlocked);
            ui.SetVisible("T_sp_fish_sil", !spiritUnlocked);
            if (spiritUnlocked)
            {
                ui.SetSprite("T_sp_fish", "dredge_spirit_fish");
                CenterFit(ui, "T_sp_glow", 237f, 98f, 240f, 240f);
                CenterFit(ui, "T_sp_fish", 203f, 102f, 308f, 228f);
            }
            else
            {
                ui.SetSprite("T_sp_fish_sil", "dredge_spirit_fish");
                CenterFit(ui, "T_sp_fish_sil", 203f, 102f, 308f, 228f);
            }

            // 右页：残页拼合
            ui.SetText("T_head", Loc.T("codex.trail.title"));
            ui.SetText("T_sub", Loc.T("codex.trail.hint", LoreNotes.UnlockedCount, LoreNotes.Count));
            for (int i = 0; i < LoreNotes.Count; i++)
            {
                bool on = LoreNotes.IsUnlocked(i);
                string idImg = "T_f" + i + "_img";
                string idSil = "T_f" + i + "_sil";
                string idTxt = "T_f" + i + "_txt";
                ui.SetVisible(idImg, on);
                ui.SetVisible(idSil, !on);
                ui.SetVisible(idTxt, on);
                string frag = "dredge_trail_frag_" + i;
                if (on)
                {
                    ui.SetSprite(idImg, frag);
                    ui.SetText(idTxt, Loc.T("note." + i + ".text"));
                }
                else
                {
                    ui.SetSprite(idSil, frag);
                    ui.SetText(idTxt, "");
                }
            }
        }

        static void HideSide(PaperUI ui, string p)
        {
            ui.SetVisible(p + "img", false);
            ui.SetVisible(p + "sil", false);
            ui.SetVisible(p + "title", false);
            ui.SetVisible(p + "time", false);
            ui.SetVisible(p + "count", false);
            ui.SetVisible(p + "desc", false);
            ui.SetVisible(p + "valLabel", false);
            ui.SetVisible(p + "val", false);
            ui.SetVisible(p + "recLabel", false);
            ui.SetVisible(p + "rec", false);
            ui.SetVisible(p + "abLabel", false);
            for (int k = 0; k < 3; k++)
            {
                ui.SetVisible(p + "ab" + k + "box", false);
                ui.SetVisible(p + "ab" + k + "img", false);
                ui.SetVisible(p + "ab" + k + "sil", false);
                ui.SetVisible(p + "ab" + k + "name", false);
            }
        }

        static void FillSide(PaperUI ui, string p, CodexEntry e)
        {
            FishRecord f = e.Main;
            DexRecord rec = FindRecord(f.Id);
            bool unlocked = rec != null;
            int count = rec != null ? rec.count : 0;
            float maxCm = rec != null ? rec.maxCm : 0f;
            float x0 = (p == "L_" ? PageLeftX : PageRightX) + SideOffsetX;   // 内容左缘（与 AddSide 一致）

            string locked = "<color=" + HexLocked + ">" + Loc.T("common.locked") + "</color>";
            // 标题：小号暖金棕编号 + 大号名字
            string numTag = "<size=23><color=" + HexNum + ">#" + e.Number + "</color></size>   ";
            ui.SetVisible(p + "title", true);
            ui.SetText(p + "title", numTag + (unlocked ? TrophyName(rec, Loc.FishName(f)) : locked));

            // 鱼图：已解锁显示原色贴图；未解锁显示同一条鱼的剪影（仿《渔帆暗涌》图鉴）
            ui.SetVisible(p + "img", unlocked);
            ui.SetVisible(p + "sil", !unlocked);
            if (unlocked) ui.SetSprite(p + "img", f.Sprite);
            else ui.SetSprite(p + "sil", f.Sprite);
            CenterFit(ui, p + "img", x0 + 26f, 98f, 528f, 244f);
            CenterFit(ui, p + "sil", x0 + 26f, 98f, 528f, 244f);

            // 横幅：活跃时段 + 捕获次数（小标签 + 大数字）
            string catches = Loc.T("codex.catches");
            ui.SetText(p + "time", Loc.ActiveCodexLabel(f.Active));
            ui.SetText(p + "count", unlocked
                ? "<size=16><color=" + HexCountLabel + ">" + catches + "</color></size>    <size=25><color=" + HexCountNum + ">" + count + "</color></size>"
                : "<size=16><color=" + HexCountLabel + ">" + catches + "</color></size>    <size=22><color=" + HexCountLabel + ">" + Loc.T("common.locked") + "</color></size>");

            // 介绍
            string fishDesc = Loc.FishDesc(f);
            ui.SetText(p + "desc", unlocked
                ? (string.IsNullOrEmpty(fishDesc) ? Loc.T("common.locked") : fishDesc)
                : "<color=" + HexLockedNavy + ">" + Loc.T("common.locked") + "</color>");

            // 信息卡：标签 + 大数值（单位/小字缩小）
            ui.SetText(p + "valLabel", Loc.T("codex.value"));
            ui.SetText(p + "val", unlocked
                ? f.Value.ToString("N0") + "<size=17><color=" + HexDimInk + "> " + Loc.T("codex.credits") + "</color></size>"
                : locked);
            ui.SetText(p + "recLabel", Loc.T("codex.record") + (rec != null && rec.trophyCount > 0 ? "  ·  " + Loc.T("gf.trophy") + " ×" + rec.trophyCount : ""));
            if (!unlocked)
                ui.SetText(p + "rec", locked);
            else if (maxCm > 0f)
                ui.SetText(p + "rec", FormatQuantity(maxCm));
            else
                ui.SetText(p + "rec", "<size=22><color=" + HexLocked + ">" + Loc.T("codex.noRecord") + "</color></size>");

            // 畸变品种
            int n = Mathf.Min(3, e.Variants.Count);
            int[] map = n >= 3 ? Slots3 : (n == 2 ? Slots2 : (n == 1 ? Slots1 : null));
            ui.SetText(p + "abLabel", n > 0 ? Loc.T("codex.aberrationLabel") : "<color=" + HexLocked + ">" + Loc.T("codex.noAberration") + "</color>");
            for (int k = 0; k < 3; k++)
            {
                int vi = -1;
                if (map != null)
                {
                    for (int j = 0; j < map.Length; j++)
                    {
                        if (map[j] == k) { vi = j; break; }
                    }
                }
                bool show = vi >= 0;
                ui.SetVisible(p + "ab" + k + "box", show);
                if (!show)
                {
                    ui.SetVisible(p + "ab" + k + "img", false);
                    ui.SetVisible(p + "ab" + k + "sil", false);
                    ui.SetVisible(p + "ab" + k + "name", false);
                    continue;
                }
                FishRecord v = e.Variants[vi];
                bool vUnlocked = IsUnlocked(v.Id);
                ui.SetVisible(p + "ab" + k + "img", vUnlocked);
                ui.SetVisible(p + "ab" + k + "sil", !vUnlocked);
                if (vUnlocked) ui.SetSprite(p + "ab" + k + "img", v.Sprite);
                else ui.SetSprite(p + "ab" + k + "sil", v.Sprite);
                float bx = x0 + 26f + k * 184f;
                CenterFit(ui, p + "ab" + k + "img", bx + 8f, 636f + 8f, 136f, 136f);
                CenterFit(ui, p + "ab" + k + "sil", bx + 8f, 636f + 8f, 136f, 136f);
                ui.SetVisible(p + "ab" + k + "name", true);
                var vr = FindRecord(v.Id);
                ui.SetText(p + "ab" + k + "name", vUnlocked ? TrophyName(vr, Loc.FishName(v)) +
                    (vr != null && vr.trophyCount > 0 ? "  " + (vr.maxTrophy ? "" : Loc.T("gf.trophy")) + "×" + vr.trophyCount : "") : locked);
            }
        }

        // PaperUI.SetRect 把元素 pivot 定为左上 (0,1)，而 Unity Image.preserveAspect 是按 pivot 对齐缩放后的图，
        // 于是鱼图在框里变成“左上对齐”，右边/下边留出大片空白。这里把鱼图元素的 pivot 改回中心（框的位置和
        // 大小不变），preserveAspect 就会在框内水平、垂直都居中。每次 ui.SetSprite 之后都要重设（它会重写 rect）。
        static void CenterFit(PaperUI ui, string id, float x, float y, float w, float h)
        {
            try
            {
                CustomUIElement el = ui.Get(id);
                RectTransform rt = el != null ? el.Rect : null;
                if (rt == null) return;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
                rt.sizeDelta = new Vector2(w, h);
            }
            catch { }
        }

        // 大数字 + 缩小单位（cm / m），与信息卡字体层级一致
        static string FormatQuantity(float cm)
        {
            string unit = "17";
            if (cm >= 100f)
                return (cm / 100f).ToString("0.00") + "<size=" + unit + "><color=" + HexDimInk + "> m</color></size>";
            return cm.ToString("0.00") + "<size=" + unit + "><color=" + HexDimInk + "> cm</color></size>";
        }

// ---------------------------------------------------------------- dex records（按存档：存在图鉴书的 DexTag 上）

        // 当前存档的图鉴记录：从「暗涌图鉴」物品自己的 DexTag 读入，改动后再写回同一本书 → 随存档保存、不串档。
        static readonly List<DexRecord> _dex = new List<DexRecord>();
        static bool _dexLoaded;

        public static bool IsUnlocked(string fishId)
        {
            return FindRecord(fishId) != null;
        }

        public static DexRecord FindRecord(string fishId)
        {
            if (string.IsNullOrEmpty(fishId)) return null;
            for (int i = 0; i < _dex.Count; i++)
            {
                DexRecord r = _dex[i];
                if (r != null && r.id == fishId) return r;
            }
            return null;
        }

        /// <summary>该鱼在当前存档里累计捕获次数（0 = 还没钓到过）。</summary>
        public static int CountOf(string fishId)
        {
            DexRecord r = FindRecord(fishId);
            return r != null ? Mathf.Max(0, r.count) : 0;
        }

        /// <summary>钓起/孵化后登记：累计次数 +1，历史最大体长取最大值；结果立即写进当前存档的图鉴书。</summary>
        internal static int TrophyTotal
        {
            get
            {
                if (!_dexLoaded) RefreshFromBook();
                long total = 0;
                foreach (var entry in _dex) total += entry.trophyCount;
                return (int)System.Math.Min(total, int.MaxValue);
            }
        }

        static string TrophyName(DexRecord record, string name)
        {
            return record != null && record.maxTrophy ? "[" + Loc.T("gf.trophy") + "] " + name : name;
        }

        public static void RecordCatch(string fishId, float cm, bool trophy = false)
        {
            try
            {
                if (string.IsNullOrEmpty(fishId)) return;
                if (!_dexLoaded) RefreshFromBook();
                DexRecord r = FindRecord(fishId);
                if (r == null)
                {
                    r = new DexRecord { id = fishId, count = 0, maxCm = 0f };
                    _dex.Add(r);
                }
                if (r.count < int.MaxValue) r.count++;
                if (trophy && r.trophyCount < r.count) r.trophyCount++;
                cm = Mathf.Round(cm * 100f) / 100f;
                if (cm > r.maxCm) { r.maxCm = cm; r.maxTrophy = trophy; }
                FlushDexToBook();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] codex record failed: " + e.Message);
            }
        }

        /// <summary>新游戏开始：清空内存里的图鉴记录（不能把上一个存档的记录带过来）。</summary>
        public static void ResetDex()
        {
            _dex.Clear();
            _dexLoaded = true;
        }

        /// <summary>读档完成后：从本存档里的图鉴书（DexTag）读入记录；没有书 / 没有记录 = 空图鉴。</summary>
        public static void RefreshFromBook()
        {
            _dex.Clear();
            _dexLoaded = true;
            try
            {
                List<GameItem> books = FindBookItems();
                if (books.Count == 0) return;
                GameItem book = books[0];
                if (book == null || !book.IsTag(DexTag)) return;
                ParseDex(book.GetTagReadonly(DexTag).GetString());
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] codex load failed: " + e.Message);
            }
        }

        static string SerializeDex()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _dex.Count; i++)
            {
                DexRecord r = _dex[i];
                if (r == null || string.IsNullOrEmpty(r.id)) continue;
                if (r.count <= 0 && r.maxCm <= 0f) continue;
                sb.Append(r.id).Append(',')
                  .Append(r.count.ToString(CultureInfo.InvariantCulture)).Append(',')
                  .Append(r.maxCm.ToString("0.##", CultureInfo.InvariantCulture))
                  .Append(',').Append(r.trophyCount).Append(',').Append(r.maxTrophy ? 1 : 0).Append(';');
            }
            return sb.ToString();
        }

        static void ParseDex(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            string[] parts = raw.Split(';');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (string.IsNullOrEmpty(part)) continue;
                string[] f = part.Split(',');
                if (f.Length < 3 || string.IsNullOrEmpty(f[0])) continue;
                int count;
                float cm;
                int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out count);
                float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out cm);
                if (count <= 0 && cm <= 0f) continue;
                if (FindRecord(f[0]) != null) continue;
                int trophies = 0;
                if (f.Length >= 4) int.TryParse(f[3], out trophies);
                trophies = Mathf.Clamp(trophies, 0, Mathf.Max(0,count));
                _dex.Add(new DexRecord { id = f[0], trophyCount = trophies, maxTrophy = trophies > 0 && f.Length >= 5 && f[4]=="1", count = Mathf.Max(0, count), maxCm = Mathf.Max(0f, cm) });
            }
        }

        /// <summary>把内存里的记录写回当前存档的图鉴书（DexTag；随物品进存档，下次 SaveGame 时落盘）。</summary>
        static bool FlushDexToBook()
        {
            try
            {
                List<GameItem> books = FindBookItems();
                if (books.Count == 0) return false;
                string data = SerializeDex();
                for (int i = 0; i < books.Count; i++)
                {
                    GameItem book = books[i];
                    if (book == null) continue;
                    string cur = book.IsTag(DexTag) ? book.GetTagReadonly(DexTag).GetString() : null;
                    // 没写过 tag 且当前也没有任何记录 → 不用写（避免开局给书时触发一次无意义的 ValidateShapeState）。
                    if (string.Equals(cur ?? "", data ?? "")) continue;
                    if (string.IsNullOrEmpty(cur) && string.IsNullOrEmpty(data)) continue;
                    book.ModifyTag(DexTag, state =>
                    {
                        if (string.IsNullOrEmpty(data)) state.Disable().SetString("");
                        else state.Enable().SetString(data);
                    });
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] codex save failed: " + e.Message);
                return false;
            }
        }

        // ---------------------------------------------------------------- book lookup / gifting

        /// <summary>当前存档里所有的「暗涌图鉴」物品（主背包/后排/柜台/展示柜/文档格/垃圾桶/隐藏格/夜间窗口/售货机 + 隐藏 stash）。</summary>
        static List<GameItem> FindBookItems()
        {
            List<GameItem> result = new List<GameItem>();
            try
            {
                EmporiumEntry ee = EmporiumEntry.Instance;
                if (ee != null)
                {
                    List<GameItem> all = ee.GetAllItems();
                    if (all != null)
                    {
                        for (int i = 0; i < all.Count; i++)
                        {
                            GameItem it = all[i];
                            if (it != null && it.identifier == ItemId && !result.Contains(it)) result.Add(it);
                        }
                    }
                }
            }
            catch { }
            // 说明：HiddenStashHelper（垃圾场暗格暂存）不在这里静态引用：
            // 游戏 ModSecurity 会拒绝反射调用（reflection-external），所以这里不碰它。
            // 代价仅是“图鉴书放在垃圾场暗格时”不会被扫描到（极端情况才可能多送一本），其余逻辑不受影响。
            return result;
        }

        /// <summary>进存档/新游戏时调用：没有图鉴书就送 1 本到玩家主背包（背包满时按原版溢出链放到后排/展示柜/柜台）。</summary>
        public static void EnsureGifted()
        {
            try
            {
                if (EmporiumEntry.Instance == null || PlayerStore.Instance == null) return;

                // 旧版 1×1 图鉴书（v2.12.0 及以前）：形状已随存档固化、无法就地扩容 → 回收后补发 2×3 新书。
                List<GameItem> books = FindBookItems();
                bool hasValid = false;
                for (int i = 0; i < books.Count; i++)
                {
                    GameItem b = books[i];
                    if (b == null) continue;
                    if (IsCanonicalShape(b)) { hasValid = true; continue; }
                    try { b.Destroy(); } catch { }
                }
                if (hasValid) return;

                GameItem item = DirectoryMaster.Item(ItemId);
                if (item == null)
                {
                    Debug.LogWarning("[DredgeFishing] codex gift skipped: item factory returned null");
                    return;
                }
                try { GeneralHelper.SetItemOwned(item, true); } catch { }
                GraphUtils.EmporiumTryAdd(EmporiumEntry.Instance.invElement, item);
                bool placed = item.parentInventory != null;
                Debug.Log("[DredgeFishing] codex gifted: " + (placed ? "main inventory" : "FAILED (all inventories full)"));
                if (placed)
                {
                    // 把内存里的记录（如果有）写进新书。
                    FlushDexToBook();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] codex gift failed: " + e.Message);
            }
        }
        /// <summary>读档时提前把书页建好再隐藏，避免玩家第一次点开时卡顿（同时静音“拿起/放下”音效）。</summary>
        public static void Prebuild()
        {
            try
            {
                // 关键修复（v3.11.1）：上一个场景残留的 PaperUI 可能还活在常驻 overlay 层上，
                // PaperBookRegistry 会复用这块“活着的”旧 UI，导致新场景里被压在 Canvas 后面 / 贴图失效，
                // 表现就是「第一天能打开，之后怎么点都没反应」。读档时一律销毁重建。
                ResetOpenUI();
                RebindLoadedBooks();
                PaperUIManager mgr = PaperUIManager.Instance;
                AudioSource pick = mgr != null ? mgr.audioSourcePickup : null;
                AudioSource drop = mgr != null ? mgr.audioSourceDrop : null;
                bool prevPick = pick != null && pick.mute;
                bool prevDrop = drop != null && drop.mute;
                if (pick != null) pick.mute = true;
                if (drop != null) drop.mute = true;
                try
                {
                    PaperUI ui = PaperBookRegistry.Open(FullId);
                    if (ui != null && ui.IsAlive) { ui.Hide(); Debug.Log("[DredgeFishing] codex prebuilt ok"); }
                    else Debug.LogWarning("[DredgeFishing] codex prebuild returned no UI");
                }
                finally
                {
                    if (pick != null) pick.mute = prevPick;
                    if (drop != null) drop.mute = prevDrop;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] codex prebuild skipped: " + e.Message);
            }
        }
    }

    // ---------------------------------------------------------------- v3.11.7 图鉴交互补丁

    internal static class CodexPatchUtil
    {
        public static bool IsCodexBook(GameItem item)
        {
            try { return item != null && (item.identifier == CodexBook.ItemId || item.identifier == GuideGift.Id); }
            catch { return false; }
        }

        public static bool IsCodexUi(PaperUI ui)
        {
            try
            {
                if (ui == null) return false;
                string id = ui.Id;
                return id == CodexBook.FullId || id == CodexBook.BookId
                    || (id != null && id.EndsWith(":" + CodexBook.BookId, StringComparison.Ordinal));
            }
            catch { return false; }
        }
    }

    // 图鉴：仅双击打开（不管玩家的单击交互 / 单击激活设置），且不被 ItemDefaultActivateHandler 抢走按压。
    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction")]
    internal static class CodexDoubleClickOpenPatch
    {
        private static bool Prefix(GameItem newItem)
        {
            try
            {
                if (!CodexPatchUtil.IsCodexBook(newItem)) return true;
                if (newItem.MayActivateSlotItem() && newItem.CanActivateSlotItem())
                    newItem.ActivateSlotItem();
                return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] codex double click failed: " + e.Message);
                return true;
            }
        }
    }

    // 图鉴：屏蔽所有单击路径（interact / activate 都不触发），避免单击开书或进查看窗口。
    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "ClickAction")]
    internal static class CodexSingleClickSuppressPatch
    {
        private static bool Prefix(GameItem newItem)
        {
            return !CodexPatchUtil.IsCodexBook(newItem);
        }
    }

    // 图鉴：翻页到头后循环（第 1 页左翻到最后一页、最后一页右翻回第 1 页）。
    [HarmonyPatch(typeof(PaperUI), "FlipTo")]
    internal static class CodexLoopFlipPatch
    {
        private static void Prefix(PaperUI __instance, ref int page)
        {
            try
            {
                if (!CodexPatchUtil.IsCodexUi(__instance)) return;
                int n = __instance.PageCount;
                if (n <= 1) return;
                if (page < 0) page = n - 1;
                else if (page >= n) page = 0;
            }
            catch { }
        }
    }

    // PaperUI.ShowPage 会在第一页 / 最后一页把对应翻页按钮 SetActive(false)；对图鉴来说要一直可点（循环）。
    [HarmonyPatch(typeof(PaperUI), "ShowPage")]
    internal static class CodexLoopButtonsPatch
    {
        private static void Postfix(PaperUI __instance)
        {
            try
            {
                if (!CodexPatchUtil.IsCodexUi(__instance)) return;
                CustomUIElement l = __instance.Get("flip_left");
                if (l != null && l.root != null) l.root.SetActive(true);
                CustomUIElement r = __instance.Get("flip_right");
                if (r != null && r.root != null) r.root.SetActive(true);
            }
            catch { }
        }
    }
}