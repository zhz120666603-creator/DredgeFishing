using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using DredgeFishing.Tank.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

// 科技鱼箱界面：默认「观赏」模式展示自研动态水体（TankSceneGraphic）与自由游动的鱼；
// 切到「管理」模式才显示 10×10 槽位网格以拖动取放鱼。右侧「缸内鱼类」清单为唯一清单面板。
// 本文件不读取、不检测、不引用任何其它模组。
public sealed class TankView : MonoBehaviour
{
    private GameGridInventory grid;
    private GameObject waterObject;
    private TankSceneGraphic water;
    // 管理界面网格区的自绘底图（v3.11.61 起复用观赏模式的深海全景底图 + 轻度压暗，无原版黑格与内圈方框；v3.11.63 起不再画网格线）。
    private GameObject manageBackdropObject;
    private readonly TankModeState mode = new TankModeState();
    private readonly Dictionary<GameItemElement, FishActor> fish = new Dictionary<GameItemElement, FishActor>();
    private readonly List<GameItemElement> removed = new List<GameItemElement>();
    private readonly Dictionary<string, SchoolTerritory> territories = new Dictionary<string, SchoolTerritory>(StringComparer.Ordinal);
    private readonly List<double[]> territoryZones = new List<double[]>();
    private Dictionary<string, List<FishActor>> schools = new Dictionary<string, List<FishActor>>(StringComparer.Ordinal);
    private readonly Dictionary<string, RosterLine> roster = new Dictionary<string, RosterLine>(StringComparer.Ordinal);
    private float nextRefresh;
    private bool released;

    // 原生槽位渲染节点（反射读取），观赏模式下整体隐藏，只留水体与布景。
    private TreeNodeRender bg;
    private TreeNodeRender insideBorder;
    private TreeNodeRender dynamicBase;
    private List<TreeNodeRender> dynamicBgs;
    private List<TreeNodeRender> dynamicR0;
    private List<TreeNodeRender> dynamicR1;
    private List<TreeNodeRender> dynamicR2;
    private List<TreeNodeRender> dynamicR3;

    // 右侧「缸内鱼类」清单面板。
    private MachineryPanelRow row;
    private MachineryPanel rosterPanel;
    // v3.11.50：鱼箱窗口里的喂食器专属槽（像原版养殖机/钓鱼佬套装专属槽一样独立占一栏，只收原版喂食机器）。
    private MachineryPanel feedPanel;
    private GameSlotInventory feedSlot;
    private MachineryButton feedBlendBtn;

    // 重入锁：避免 Bind 在开窗/读档回调里被重复进入而二次建面板。
    private bool binding;
    private MachineryButton viewBtn;
    private MachineryButton manageBtn;
    private MachineryText statusText;
    private MachineryText contentsText;
    private MachineryText totalText;
    private MachineryText hintText;
    // 管理界面的类别彩色圆角框 + 网格下方四色图例（纯运行时叠加层，不入存档）。
    private TankDecor decor;

    // ---------- v3.12.0 鱼箱生态层（全部是观赏层运行时视觉，不参与存档/存储树） ----------
    private MachineryButton feedBtn;
    private string statusMessage = "";
    private float statusMessageUntil;
    private GameObject fxLayer;
    private RectTransform fxLayerRect;
    private Sprite[] foodSprites;
    private readonly List<FoodBit> foods = new List<FoodBit>();
    private readonly List<TankFloat> floats = new List<TankFloat>();
    private readonly Dictionary<FishActor, HpBar> hpBars = new Dictionary<FishActor, HpBar>();
    private RectTransform weedRoot;
    private readonly List<WeedClump> weeds = new List<WeedClump>();
    private float weedSpawnTimer;
    private bool weedsSeeded;
    private readonly List<FishActor> livingBuffer = new List<FishActor>();
    private readonly Dictionary<string, FishActor> guardTargets = new Dictionary<string, FishActor>(StringComparer.Ordinal);
    private readonly Dictionary<FishActor, SchoolTerritory> intruders = new Dictionary<FishActor, SchoolTerritory>();

    private const int MaxWeeds = 3;

    // v3.12.1：鱼箱底栖水草改为与 tank_interior_bg.png 同画风的像素水草帧表（16 帧：1/16 嫩芽 → 长成）。
    // 运行时用 Point 过滤 RawImage + uvRect 切帧，硬边像素，不再用程序化矢量网格（会和像素背景画风不搭）。
    private const int WeedFrameCount = 16;
    private static readonly string[] WeedSheetFiles = { "tank_weed_teal.png", "tank_weed_olive.png", "tank_weed_mix.png" };
    private static readonly float[] WeedSheetAspects = { 120f / 176f, 112f / 160f, 136f / 152f };
    private static Texture2D[] weedSheetCache;

    private static Texture2D GetWeedSheet(int variant)
    {
        try
        {
            if (weedSheetCache == null) weedSheetCache = new Texture2D[WeedSheetFiles.Length];
            int idx = Mathf.Clamp(variant, 0, WeedSheetFiles.Length - 1);
            if (weedSheetCache[idx] != null) return weedSheetCache[idx];
            Texture2D tex = DredgeFishingMod.LoadUiTexture(WeedSheetFiles[idx], false);
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                tex.wrapMode = TextureWrapMode.Clamp;
                weedSheetCache[idx] = tex;
            }
            return tex;
        }
        catch { return null; }
    }

    private sealed class RosterLine
    {
        public string Name;
        public int Count;
    }

    private sealed class FoodBit
    {
        public RectTransform Rt;
        public Image Img;
        public float X, Y, RestY, FallSpeed, Size, Phase, Tilt, RestT = -1f, RestMax, Sway;
    }

    private sealed class TankFloat
    {
        public RectTransform Rt;
        public TextMeshProUGUI Txt;
        public float X, Y, Age, Life, Rise;
        public Color Color;
    }

    private sealed class HpBar
    {
        public RectTransform Rt;
        public Image Fill;
    }

    private sealed class WeedClump
    {
        public RectTransform Rt;
        public RawImage Img;
        public float X, BaseY, W, HMax, Amount = 1f, Shown = 1f, Grow, Phase;
        public bool Flip;
    }

    internal static void Attach(GameGridInventory target)
    {
        if (target == null || target.inner == null) return;

        // 同一槽位 GameObject 上已有视图：复用，不新增组件（保证永远只有一套水体和清单）。
        TankView existing = target.inner.gameObject.GetComponent<TankView>();
        if (existing != null)
        {
            existing.Bind(target);
            return;
        }

        TankView view = target.inner.gameObject.AddComponent<TankView>();
        view.grid = target;
        view.Bind(target);
    }

    // v3.11.62：鱼箱升级扩容（10→12→…→20）后由 FishingTools.EnsureTankCapacity 调用：
    // 鱼群按新缸尺寸重新生成；面板高度/图例/类别框按新尺寸重排（底图与动态层本身按画布等比自适应，无需额外处理）。
    internal static void NotifyGridResized(GameGridInventory target)
    {
        if (target == null || target.inner == null) return;
        TankView view = target.inner.gameObject.GetComponent<TankView>();
        if (view != null) view.HandleGridResized();
    }

    private void HandleGridResized()
    {
        if (released) return;
        // 观赏层鱼群的初始位置按创建时的缸尺寸算；扩容后清掉，下一帧 Refresh 会按新尺寸重新生成。
        ClearActors();
        ClearWeeds();
        weedsSeeded = false;
        weedSpawnTimer = 0f;
        nextRefresh = 0f;
        try { decor?.OnGridResized(); } catch { }
    }

    // v3.12.0：鱼箱过夜结算（TechTankAquaculture.TickBasket）后调用：夜里水草可能冒新芽，第二天观赏时能看到。
    internal static void NotifyNight(GameGridInventory target)
    {
        if (target == null || target.inner == null) return;
        TankView view = target.inner.gameObject.GetComponent<TankView>();
        if (view != null) view.HandleNightPassed();
    }

    private void HandleNightPassed()
    {
        if (released || grid == null) return;
        try
        {
            for (int i = weeds.Count - 1; i >= 0; i--)
            {
                if (weeds[i] == null || weeds[i].Rt == null) { weeds.RemoveAt(i); continue; }
                // 被啃得只剩一点的残根，过夜后清掉重新长。
                if (weeds[i].Amount <= 0.12f) RemoveWeedAt(i);
            }
            EnsureWeedRoot();
            EnsureWeedRootInView();
            float width = grid.widthPixels;
            float height = grid.heightPixels;
            // 只有缸里确实还有活鱼，夜里才会冒新水草；空缸只清残根、重置计时。
            if (width > 0f && height > 0f && weeds.Count < MaxWeeds && GridHasLivingFish() && UnityEngine.Random.value < 0.7f)
            {
                TrySpawnWeed(width, height);
            }
            weedSpawnTimer = UnityEngine.Random.Range(16f, 34f);
        }
        catch { }
    }

    private void Bind(GameGridInventory target)
    {
        if (released) return;
        if (binding) return;
        if (target == null) return;
        grid = target;
        binding = true;
        try
        {
            row = grid.handler.FindParentElement<MachineryPanelRow>();
            if (row == null)
            {
                PixelWindow window = grid.handler.FindParentWindow();
                row = window != null ? window.childElement as MachineryPanelRow : null;
            }
            BuildControls();
            ReadNativeRenderers();
            EnsureDecor();

            if (waterObject == null)
            {
                waterObject = new GameObject("Tank water", typeof(RectTransform), typeof(CanvasRenderer), typeof(TankSceneGraphic));
                waterObject.transform.SetParent(grid.inner.transform, false);
                water = waterObject.GetComponent<TankSceneGraphic>();
                water.raycastTarget = false;
                waterObject.transform.SetAsFirstSibling();
            }
            if (manageBackdropObject == null)
            {
                manageBackdropObject = new GameObject("Tank manage backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(TankGridBackdropGraphic));
                manageBackdropObject.transform.SetParent(grid.inner.transform, false);
                TankGridBackdropGraphic backdrop = manageBackdropObject.GetComponent<TankGridBackdropGraphic>();
                backdrop.raycastTarget = false;
                backdrop.color = Color.white;
                // v3.11.61：管理界面也使用观赏模式那张深海全景底图（同一份缓存贴图，缺失时自动回落程序化渐变）。
                backdrop.Backdrop = TankBackdropArtwork.Get();
                backdrop.SetMaterialDirty();
                backdrop.SetVerticesDirty();
                RectTransform brt = (RectTransform)manageBackdropObject.transform;
                brt.anchorMin = Vector2.zero;
                brt.anchorMax = Vector2.one;
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.offsetMin = Vector2.zero;
                brt.offsetMax = Vector2.zero;
                brt.localScale = Vector3.one;
                manageBackdropObject.transform.SetAsFirstSibling();
            }
            else
            {
                TankGridBackdropGraphic backdrop = manageBackdropObject.GetComponent<TankGridBackdropGraphic>();
                if (backdrop != null)
                {
                    backdrop.Backdrop = TankBackdropArtwork.Get();
                    backdrop.SetMaterialDirty();
                    backdrop.SetVerticesDirty();
                }
            }

            // 鱼箱默认进入观赏模式；放入鱼后直接开始游动。
            EnsureFxLayer();
            EnsureWeedRoot();
            mode.Open();
            ApplyModeVisibility();
            nextRefresh = 0f;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank view bind failed: " + e.Message);
            Suspend();
        }
        finally
        {
            binding = false;
        }
    }

    private void ReadNativeRenderers()
    {
        try
        {
            Type t = typeof(GameGridInventory);
            bg = t.GetField("background", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(grid) as TreeNodeRender;
            insideBorder = t.GetField("insideBorder", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(grid) as TreeNodeRender;
            dynamicBase = t.GetField("dynamicBackgroundBase", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(grid) as TreeNodeRender;
            dynamicBgs = t.GetField("dynamicBackgrounds", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(grid) as List<TreeNodeRender>;
            dynamicR0 = t.GetField("dynamicR0", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(grid) as List<TreeNodeRender>;
            dynamicR1 = t.GetField("dynamicR1", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(grid) as List<TreeNodeRender>;
            dynamicR2 = t.GetField("dynamicR2", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(grid) as List<TreeNodeRender>;
            dynamicR3 = t.GetField("dynamicR3", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(grid) as List<TreeNodeRender>;
        }
        catch { }
    }

    private void EnsureDecor()
    {
        if (grid == null) return;
        try
        {
            if (decor == null) decor = new TankDecor(grid);
            TextMeshProUGUI template = null;
            if (hintText != null && hintText.handler != null) template = hintText.handler.text;
            if (template == null && row != null && row.handler != null) template = row.handler.GetComponentInChildren<TextMeshProUGUI>(true);
            if (template == null) template = grid.handler.GetComponentInChildren<TextMeshProUGUI>(true);
            decor.EnsureBuilt(template);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank decor failed: " + e.Message);
        }
    }

    private void BuildControls()
    {
        if (rosterPanel != null || row == null) return;

        // 清理可能残留的旧「缸内鱼类」面板（快照避免边遍历边移除导致漏清）。
        List<MachineryPanel> oldPanels = new List<MachineryPanel>(row.Panels);
        foreach (MachineryPanel old in oldPanels)
        {
            if (old != null && old.role == "dredge_roster")
            {
                try { row.Detach(old); } catch { }
                if (old.handler != null) UnityEngine.Object.Destroy(old.handler.gameObject);
            }
        }

        // 喂食器槽放在清单面板之前，读档时如果旧窗口里还没有这一栏，也会在这里补建。
        EnsureFeedPanel();

        viewBtn = new MachineryButton(Loc.T("tank.view"), () => SelectManagement(false), 44, 14);
        manageBtn = new MachineryButton(Loc.T("tank.manage"), () => SelectManagement(true), 44, 14);
        // v3.12.0：喂食按钮（收藏室同款投喂；撒的是零食，不替代原版过夜正餐）。
        feedBtn = new MachineryButton(Loc.T("room.feed.btn"), () => DropFood(), 44, 14);
        MachineryStack btnRow = new MachineryStack(vertical: false, gap: 4)
            .Add(viewBtn).Add(manageBtn).Add(feedBtn);

        statusText = new MachineryText(Loc.T("tank.status.view"), 7, HorizontalAlignmentOptions.Center, false)
            .SetFillWidth(false);
        contentsText = new MachineryText(Loc.T("tank.empty"), 7, HorizontalAlignmentOptions.Center, false)
            .SetFillWidth(false).SetMinHeight(62);
        totalText = new MachineryText(Loc.T("tank.total", 0), 7, HorizontalAlignmentOptions.Center, false)
            .SetFillWidth(false);
        hintText = new MachineryText(Loc.T("tank.hint.aqua"), 6, HorizontalAlignmentOptions.Center, false)
            .SetFillWidth(false);

        MachineryStack stack = new MachineryStack(true, 5)
            .Add(btnRow).Add(statusText).Add(contentsText).Add(totalText).Add(hintText);

        rosterPanel = new MachineryPanel(Loc.T("tank.roster"), stack, "dredge_roster");
        row.Add(rosterPanel);
        try { row.handler.FindParentWindow()?.Validate(); } catch { }
    }

    // ---------- v3.11.50 喂食器专属槽（原版喂食机器） ----------

    private void EnsureFeedPanel()
    {
        if (row == null) return;
        if (feedPanel != null && feedSlot != null)
        {
            // 同一窗口重复 Bind（工厂建好后 onLoaded 再绑一次）：只补回调与过滤规则，绝不重建栏位。
            ConfigureFeedSlot(feedSlot, false);
            return;
        }
        // 先找存档里已有的喂食器栏，避免重复添加。
        if (feedPanel == null && row.Panels != null)
        {
            foreach (MachineryPanel p in row.Panels)
            {
                if (p != null && p.role == FishingTools.TankFeedPanelRole)
                {
                    feedPanel = p;
                    break;
                }
            }
        }
        bool fresh = false;
        if (feedPanel != null)
        {
            // 已有的喂食器栏：把存档里的专属槽找回来（槽本身是持久存储，喂食机不会被移除）。
            try
            {
                GridPixelElement oldCol = feedPanel.content as GridPixelElement;
                if (oldCol != null)
                {
                    List<GameSlotInventory> slots = GraphUtils.FindChildrenType<GameSlotInventory>(oldCol);
                    if (slots != null)
                    {
                        for (int i = 0; i < slots.Count; i++)
                        {
                            if (slots[i] != null && slots[i].IsTag(FishingTools.TankFeedSlotTag))
                            {
                                feedSlot = slots[i];
                                break;
                            }
                        }
                        if (feedSlot == null && slots.Count > 0) feedSlot = slots[0];
                    }
                }
            }
            catch { }
        }

        if (feedPanel == null || feedSlot == null)
        {
            fresh = true;
            // 新建专属槽：与原版 RAS 喂食器槽一致（1 格，只收 FEED_DISPENSER_TAG，空槽显示淡色喂食机图标）。
            GameSlotInventory newSlot = new GameSlotInventory();
            try { newSlot.EnableTag(FishingTools.TankFeedSlotTag); } catch { }
            newSlot.slotPriorityFunc = (GameItem _, GameInventory _, SlotMarker _) => 2;
            feedSlot = newSlot;
        }

        // 搅拌按钮不是持久存储节点，读档/重绑时一律围绕现有喂食器槽重新搭建这一栏的 UI：
        // 上格是喂食器专属槽，下格是「混合饲料」按钮（和原版循环水养殖机一样）。
        GameSlotInventory slotRef = feedSlot;
        MachineryButton blendBtn = new MachineryButton(LocHelper.GetLocalizedMechanic("mech_ras_btn_blend"));
        blendBtn.SetCallback(() => BlendFeedDispenser(slotRef));
        GridPixelElement col = new GridPixelElement(1, 2, isCentered: true);
        col.SetSpacing(0, 4);
        col.Attach(new MachineryIntake(feedSlot), 0, 0, 5, 5);
        col.Attach(blendBtn, 0, 1, 5, 5);
        feedBlendBtn = blendBtn;
        if (feedPanel == null)
        {
            feedPanel = new MachineryPanel(LocHelper.GetLocalizedMechanic("mech_ras_label_dispenser"), col, FishingTools.TankFeedPanelRole);
            row.Add(feedPanel);
        }
        else
        {
            try { feedPanel.SetContent(col); } catch { }
        }

        ConfigureFeedSlot(feedSlot, fresh);
    }

    private void ConfigureFeedSlot(GameSlotInventory slot, bool applyFade)
    {
        if (slot == null) return;
        try { slot.EnableTag(FishingTools.TankFeedSlotTag); } catch { }
        // 只允许放入已拥有的原版喂食机器（FEED_DISPENSER_TAG），其它物品/工具一律放不进去。
        slot.mayInventoryAddItemFunc = (GameItem it, GameInventory _) =>
            it != null && it.IsTag("FEED_DISPENSER_TAG") && GeneralHelper.IsItemOwned(it);
        slot.slotPriorityFunc = (GameItem _, GameInventory _, SlotMarker _) => 2;
        // 空槽淡色底图（原版养殖机的喂食器槽同款）；只在新建槽时贴一次，避免重绑时重复叠图。
        if (applyFade)
        {
            try { slot.SetBackgroundFadeSprite("Items/items_husbandry", "animal_feeder"); } catch { }
        }
        slot.onSlotAddItemEndFunc = (GameItem _, GameInventory _, SlotMarker _) => RefreshFeedSlotUi();
        slot.onSlotRemoveItemEndFunc = (GameItem _, GameInventory _, SlotMarker _) => RefreshFeedSlotUi();
        RefreshFeedSlotUi();
    }

    private void BlendFeedDispenser(GameSlotInventory slot)
    {
        try
        {
            GameItem dispenser = slot != null ? slot.childItem : null;
            if (dispenser == null || !dispenser.IsTag("FEED_DISPENSER_TAG")) return;
            MachineFeedDispenser.Blend(dispenser, MachineFeedDispenser.GetStorageGrid(dispenser));
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank blend feed: " + e.Message);
        }
    }

    private void RefreshFeedSlotUi()
    {
        try
        {
            if (feedBlendBtn != null)
            {
                GameItem dispenser = feedSlot != null ? feedSlot.childItem : null;
                feedBlendBtn.SetHidden(dispenser == null || !dispenser.IsTag("FEED_DISPENSER_TAG"));
            }
        }
        catch { }
    }

    private void SelectManagement(bool management)
    {
        if (released) return;
        if (mode.SelectManagement(management, Dragging()))
        {
            ClearActors();
            ApplyModeVisibility();
            nextRefresh = 0f;
        }
    }

    private static bool Dragging()
    {
        return ItemMouseDragHandler.current != null && ItemMouseDragHandler.current.IsDraggingItem;
    }

    // 两种模式都不再显示原版「machinery」黑格底与内圈深蓝方框（v3.11.60）：
    // 观赏模式用动态水体（深海全景底图 + 动态光效）；管理模式复用同一张深海全景底图 + 轻度压暗 + 类别彩框 + 底部图例（v3.11.63 无网格线，整片连续内景）。
    private void ApplyModeVisibility()
    {
        bool v = mode.Viewing;
        if (bg != null && bg.image != null)
        {
            // 原版 Validate() 会把 background.image 重新 enabled 并改回不透明：直接把贴图换成 1×1 全透明 sprite，双保险。
            // 管理模式保持 image.enabled=true：拖放物品进空格 / 点击网格让窗口置顶都依赖它的射线检测（透明贴图不影响射线）。
            Sprite hidden = TankCategoryStyle.HiddenSprite;
            if (bg.image.sprite != hidden) bg.image.sprite = hidden;
            bg.image.enabled = !v;
        }
        if (insideBorder != null && insideBorder.gameObject.activeSelf) insideBorder.gameObject.SetActive(false);
        if (dynamicBase != null && dynamicBase.gameObject.activeSelf) dynamicBase.gameObject.SetActive(false);
        SetListActive(dynamicBgs, false);
        SetListActive(dynamicR0, false);
        SetListActive(dynamicR1, false);
        SetListActive(dynamicR2, false);
        SetListActive(dynamicR3, false);
        if (waterObject != null) waterObject.SetActive(v);
        if (manageBackdropObject != null) manageBackdropObject.SetActive(!v);
        if (fxLayer != null && fxLayer.activeSelf != v) fxLayer.SetActive(v);
        decor?.SyncFrames(!v);
    }

    private static void SetListActive(List<TreeNodeRender> list, bool active)
    {
        if (list == null) return;
        foreach (TreeNodeRender n in list)
        {
            if (n != null && n.image != null) n.image.enabled = active;
        }
    }

    private void Refresh()
    {
        RefreshFeedSlotUi();
        removed.Clear();
        roster.Clear();
        int total = 0;

        foreach (GameItem child in grid.childItems)
        {
            GameItemElement element = child as GameItemElement;
            if (child == null || (element != null && element.IsDestroyed())) continue;

            bool isFish = AquacultureHelper.IsFish(child);
            bool isGroup = AquacultureHelper.IsGroup(child);
            if (!isFish && !isGroup) continue;

            int count = Math.Max(0, child.unitCount);
            if (isGroup)
            {
                count = count * Math.Max(0, child.GetTagReadonly("FISH_GROUP_COUNT_TAG").GetInt());
            }
            string name = child.GetDisplayName(preferCustomName: true);
            string key = child.identifier + (isGroup ? ":group" : "");
            if (!roster.TryGetValue(key, out RosterLine line))
            {
                line = new RosterLine { Name = name };
                roster[key] = line;
            }
            line.Count += count;
            total += count;
        }

        UpdateControls(total, Dragging());

        if (!mode.Viewing)
        {
            ClearActors();
            ApplyModeVisibility();
            return;
        }

        foreach (KeyValuePair<GameItemElement, FishActor> entry in fish)
        {
            if (entry.Key.IsDestroyed() || entry.Key.parentInventory != grid || !grid.childItems.Contains(entry.Key))
            {
                removed.Add(entry.Key);
            }
        }
        foreach (GameItemElement key in removed)
        {
            fish[key].Dispose();
            fish.Remove(key);
        }
        foreach (GameItem child in grid.childItems)
        {
            GameItemElement element = child as GameItemElement;
            if (element == null || element.IsDestroyed()) continue;
            if (!AquacultureHelper.IsFish(child) || AquacultureHelper.IsGroup(child)) continue;
            if (child.IsTag("DREDGE_ROE_TAG")) continue;
            // v3.12.0：箱里死掉的鱼不再直接隐藏——也生成观赏层形象，死鱼会沉到缸底、翻肚静止躺在沙面上。
            if (fish.ContainsKey(element)) continue;
            try
            {
                fish.Add(element, new FishActor(element, grid));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] fish actor failed: " + e.Message);
            }
        }
        RebuildTerritories();
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            int h = 17;
            if (!string.IsNullOrEmpty(value))
            {
                for (int i = 0; i < value.Length; i++) h = h * 31 + value[i];
            }
            return h & 0x7fffffff;
        }
    }

    // v3.11.49 领地鱼群：同种鱼共用一个鱼群锚点并成群游动，不同鱼种按数量把鱼缸分成互不重叠的领地。
    private void RebuildTerritories()
    {
        float width = grid.widthPixels;
        float height = grid.heightPixels;
        if (width <= 0f || height <= 0f || fish.Count == 0)
        {
            schools.Clear();
            territories.Clear();
            return;
        }
        Dictionary<string, List<FishActor>> bySpecies = new Dictionary<string, List<FishActor>>(StringComparer.Ordinal);
        schools = bySpecies;
        foreach (FishActor actor in fish.Values)
        {
            if (actor == null || !actor.Alive || actor.IsCorpse) continue;
            string key = string.IsNullOrEmpty(actor.SchoolKey) ? "?" : actor.SchoolKey;
            if (!bySpecies.TryGetValue(key, out List<FishActor> list))
            {
                list = new List<FishActor>();
                bySpecies[key] = list;
            }
            list.Add(actor);
        }
        if (bySpecies.Count == 0)
        {
            territories.Clear();
            return;
        }
        List<string> keys = new List<string>(bySpecies.Keys);
        keys.Sort(StringComparer.Ordinal);
        TerritoryLayout.Compute(keys.Count, width * 0.02, height * 0.03, width * 0.98, height * 0.97, territoryZones);

        Dictionary<string, SchoolTerritory> next = new Dictionary<string, SchoolTerritory>(StringComparer.Ordinal);
        for (int i = 0; i < keys.Count; i++)
        {
            string key = keys[i];
            double[] z = territoryZones[i];
            territories.TryGetValue(key, out SchoolTerritory t);
            if (t == null || !t.SameRect(z[0], z[1], z[2], z[3]))
            {
                if (t == null) t = new SchoolTerritory();
                t.Configure(key, z[0], z[1], z[2], z[3], StableHash(key));
            }
            next[key] = t;
        }
        territories.Clear();
        foreach (KeyValuePair<string, SchoolTerritory> kv in next) territories[kv.Key] = kv.Value;

        for (int i = 0; i < keys.Count; i++)
        {
            string key = keys[i];
            List<FishActor> list = bySpecies[key];
            list.Sort((a, b) => a.SeedForOrder.CompareTo(b.SeedForOrder));
            SchoolTerritory territory = territories[key];
            for (int slot = 0; slot < list.Count; slot++)
            {
                list[slot].SetSchool(territory, slot, list.Count);
            }
        }
    }

    private void UpdateControls(int total, bool dragging)
    {
        if (rosterPanel == null) return;
        string viewName = Loc.T("tank.view");
        string manageName = Loc.T("tank.manage");
        string viewLabel = dragging ? viewName : (mode.Viewing ? "[" + viewName + "]" : viewName);
        string manageLabel = dragging ? manageName : (mode.Viewing ? manageName : "[" + manageName + "]");
        SetBtn(viewBtn, viewLabel);
        SetBtn(manageBtn, manageLabel);
        if (viewBtn is SelectableElement sv) sv.SetDisabled(dragging);
        if (manageBtn is SelectableElement sm) sm.SetDisabled(dragging);
        if (feedBtn != null)
        {
            SetBtn(feedBtn, Loc.T("room.feed.btn"));
            if (feedBtn is SelectableElement sf) sf.SetDisabled(dragging);
        }

        string statusLine;
        if (dragging) statusLine = Loc.T("tank.putDown");
        else if (!string.IsNullOrEmpty(statusMessage) && Time.unscaledTime < statusMessageUntil) statusLine = statusMessage;
        else statusLine = mode.Viewing ? Loc.T("tank.status.view") : Loc.T("tank.status.manage");
        SetText(statusText, statusLine);

        StringBuilder sb = new StringBuilder();
        foreach (KeyValuePair<string, RosterLine> entry in roster)
        {
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(entry.Value.Name).Append(" × ").Append(entry.Value.Count);
        }
        SetText(contentsText, sb.Length == 0 ? Loc.T("tank.empty") : sb.ToString());
        SetText(totalText, Loc.T("tank.total", total));
    }

    private static void SetBtn(MachineryButton btn, string value)
    {
        if (btn != null && btn.text != value) btn.SetText(value);
    }

    private static void SetText(MachineryText text, string value)
    {
        if (text != null && text.GetText() != value) text.SetText(value);
    }

    private void LateUpdate()
    {
        if (released || grid == null || grid.inner == null) return;
        try
        {
            decor?.LayoutLegend(false);
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 0.2f;
                Refresh();
            }
            if (water == null) return;
            if (!mode.Viewing) return;

            float width = grid.widthPixels;
            float height = grid.heightPixels;
            if (width <= 0f || height <= 0f) return;

            Place(water.rectTransform, Vector2.zero, new Vector2(width, height), center: false);
            water.Phase = Time.unscaledTime;
            water.Shadows.Clear();

            EnsureFxLayer();
            if (fxLayerRect != null)
            {
                Place(fxLayerRect, Vector2.zero, new Vector2(width, height), center: false);
                if (fxLayerRect.GetSiblingIndex() != grid.inner.transform.childCount - 1) fxLayerRect.SetAsLastSibling();
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float now = Time.unscaledTime;
            float scale = Mathf.Max(1f, width / 160f);

            foreach (SchoolTerritory territory in territories.Values)
            {
                territory.Tick(dt, Math.Max(2.0, territory.Width * 0.028));
            }
            PrepareSchoolPlay(dt, width, height, scale);

            // v3.12.0 鱼箱生态：底部水草生长/被啃食、撒食/抢食、三五成群嬉戏、领地围攻与逃跑、死亡沉底翻肚。
            EnsureWeedsSeeded(width, height);
            UpdateWeeds(dt, width, height, now);
            UpdateFood(dt, width, height, now, scale);
            UpdateEcology(dt, width, height, scale);
            // 有成员追食、受惊、围攻或死亡，全群停止嬉戏而非把同伴留在圈里。
            foreach (var group in schools.Values)
                foreach (var actor in group)
                    if (actor.PlayBlocked) { actor.Territory?.CancelPlay(); break; }

            foreach (FishActor actor in fish.Values)
            {
                actor.Tick(dt, width, height, 1f);
                if (actor.Alive && actor.VisualWidth > 0f && !actor.IsCorpse)
                {
                    Vector2 p = actor.Position;
                    water.Shadows.Add(new Vector3(p.x / width, p.y / height, actor.VisualWidth * 0.5f / width));
                }
            }

            UpdateHpBars(width, height, scale);
            UpdateFloats(dt, width, height, scale);
            water.Tick();
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank view tick failed: " + e.Message);
            Release();
        }
    }

    private void ClearActors()
    {
        foreach (FishActor actor in fish.Values)
        {
            actor.Dispose();
        }
        fish.Clear();
        schools.Clear();
        territories.Clear();
        ClearVisualFx();
        if (water != null) water.Shadows.Clear();
    }

    private void Suspend()
    {
        if (released) return;
        released = true;
        ClearActors();
        ClearWeeds();
        if (fxLayer != null)
        {
            Destroy(fxLayer);
            fxLayer = null;
            fxLayerRect = null;
        }
        if (waterObject != null)
        {
            Destroy(waterObject);
            waterObject = null;
            water = null;
        }
        if (manageBackdropObject != null)
        {
            Destroy(manageBackdropObject);
            manageBackdropObject = null;
        }
    }

    private void Release()
    {
        Suspend();
        if (rosterPanel != null)
        {
            try { row?.Detach(rosterPanel); } catch { }
            if (rosterPanel.handler != null) Destroy(rosterPanel.handler.gameObject);
            rosterPanel = null;
        }
        viewBtn = null;
        manageBtn = null;
        feedBtn = null;
        statusText = null;
        contentsText = null;
        totalText = null;
        hintText = null;
        // 喂食器栏是鱼箱窗口的持久构件（读档后仍要保留槽里的喂食机），这里只解除引用、不拆面板。
        feedPanel = null;
        feedSlot = null;
        feedBlendBtn = null;
        if (decor != null)
        {
            decor.Dispose();
            decor = null;
        }
    }

    private void OnDestroy()
    {
        Release();
        grid = null;
    }

    // ==================== v3.12.0 鱼箱生态：喂食 / 抢食 / 嬉戏 / 领地围攻 / 死亡沉底翻肚 / 底部水草 ====================

    private void EnsureFxLayer()
    {
        if (fxLayer != null || grid == null || grid.inner == null) return;
        fxLayer = new GameObject("Tank fx", typeof(RectTransform));
        fxLayerRect = (RectTransform)fxLayer.transform;
        fxLayerRect.SetParent(grid.inner.transform, false);
        fxLayerRect.anchorMin = fxLayerRect.anchorMax = new Vector2(0f, 1f);
        fxLayerRect.pivot = new Vector2(0f, 1f);
        fxLayerRect.localScale = Vector3.one;
        fxLayerRect.localRotation = Quaternion.identity;
        fxLayerRect.anchoredPosition = Vector2.zero;
        fxLayerRect.sizeDelta = new Vector2(Mathf.Max(1, grid.widthPixels), Mathf.Max(1, grid.heightPixels));
        fxLayer.SetActive(mode.Viewing);
    }

    private void EnsureWeedRoot()
    {
        if (weedRoot != null || waterObject == null) return;
        GameObject go = new GameObject("Tank weeds", typeof(RectTransform));
        weedRoot = (RectTransform)go.transform;
        weedRoot.SetParent(waterObject.transform, false);
        weedRoot.anchorMin = Vector2.zero;
        weedRoot.anchorMax = Vector2.one;
        weedRoot.pivot = new Vector2(0.5f, 0.5f);
        weedRoot.offsetMin = Vector2.zero;
        weedRoot.offsetMax = Vector2.zero;
        weedRoot.localScale = Vector3.one;
        weedRoot.localRotation = Quaternion.identity;
        // 放在底图/布景之上、动态光效层之下：水草在鱼后面，但不会被底图挡住。
        int want = Mathf.Min(2, Mathf.Max(0, waterObject.transform.childCount - 1));
        weedRoot.SetSiblingIndex(want);
    }

    private bool HasLivingFish()
    {
        foreach (FishActor a in fish.Values)
        {
            if (a != null && a.Alive && !a.IsCorpse) return true;
        }
        return false;
    }

    private bool GridHasLivingFish()
    {
        if (grid == null || grid.childItems == null) return false;
        for (int i = 0; i < grid.childItems.Count; i++)
        {
            GameItem c = grid.childItems[i];
            if (c == null) continue;
            try
            {
                if (!AquacultureHelper.IsFish(c) || AquacultureHelper.IsGroup(c)) continue;
                if (c.IsTag("DREDGE_ROE_TAG") || AquacultureHelper.IsDead(c)) continue;
                return true;
            }
            catch { }
        }
        return false;
    }

    private void ClearVisualFx()
    {
        for (int i = 0; i < foods.Count; i++)
        {
            if (foods[i] != null && foods[i].Rt != null) Destroy(foods[i].Rt.gameObject);
        }
        foods.Clear();
        for (int i = 0; i < floats.Count; i++)
        {
            if (floats[i] != null && floats[i].Rt != null) Destroy(floats[i].Rt.gameObject);
        }
        floats.Clear();
        foreach (KeyValuePair<FishActor, HpBar> kv in hpBars)
        {
            if (kv.Value != null && kv.Value.Rt != null) Destroy(kv.Value.Rt.gameObject);
        }
        hpBars.Clear();
    }

    private void ClearWeeds()
    {
        // 整棵水草容器一起销毁，避免扩容/挂起后残留空 GameObject。
        if (weedRoot != null) Destroy(weedRoot.gameObject);
        else
        {
            for (int i = 0; i < weeds.Count; i++)
            {
                if (weeds[i] != null && weeds[i].Rt != null) Destroy(weeds[i].Rt.gameObject);
            }
        }
        weeds.Clear();
        weedRoot = null;
        weedsSeeded = false;
    }

    private void RemoveWeedAt(int index)
    {
        if (index < 0 || index >= weeds.Count) return;
        WeedClump w = weeds[index];
        if (w != null && w.Rt != null) Destroy(w.Rt.gameObject);
        weeds.RemoveAt(index);
    }

    private void ShowStatus(string message)
    {
        statusMessage = message ?? "";
        statusMessageUntil = Time.unscaledTime + 2.8f;
    }

    // 鱼箱右侧面板的「喂食」按钮：和收藏室同款投喂，但属于零食——不替代原版过夜正餐。
    private void DropFood()
    {
        if (released || grid == null || water == null) return;
        if (Dragging()) return;
        if (!mode.Viewing)
        {
            // 管理模式点「喂食」：自动切回观赏模式，直接看鱼抢食。
            mode.SelectManagement(false, false);
            ClearActors();
            ApplyModeVisibility();
            nextRefresh = 0f;
        }
        EnsureFxLayer();
        float width = grid.widthPixels;
        float height = grid.heightPixels;
        if (width <= 0f || height <= 0f) return;
        float scale = Mathf.Max(1f, width / 160f);

        int alive = 0;
        bool anyHungry = false;
        for (int i = 0; i < grid.childItems.Count; i++)
        {
            GameItem c = grid.childItems[i];
            if (c == null) continue;
            try
            {
                if (!AquacultureHelper.IsFish(c) || AquacultureHelper.IsGroup(c)) continue;
                if (c.IsTag("DREDGE_ROE_TAG") || AquacultureHelper.IsDead(c)) continue;
                alive++;
                if (TankLife.FeedsLeftToday(c) > 0) anyHungry = true;
            }
            catch { }
        }
        if (alive == 0)
        {
            ShowStatus(Loc.T("room.feed.empty"));
            return;
        }
        if (!anyHungry)
        {
            ShowStatus(Loc.T("room.feed.full"));
            return;
        }
        if (foods.Count >= 28) return;
        int n = Mathf.Clamp(8 + alive / 2, 8, 14);
        SpawnFoodPellets(n, width, height, scale);
        ShowStatus(Loc.T("room.feed.done"));
    }

    private void EnsureFoodSprites()
    {
        if (foodSprites != null) return;
        foodSprites = new Sprite[4];
        for (int i = 0; i < foodSprites.Length; i++)
        {
            try { foodSprites[i] = DredgeFishingMod.LoadUiSprite("room_fish_food_" + (i + 1) + ".png"); }
            catch { foodSprites[i] = null; }
        }
    }

    private void SpawnFoodPellets(int count, float width, float height, float scale)
    {
        if (fxLayer == null) return;
        EnsureFoodSprites();
        float ground = height * (11.5f / 160f);
        for (int i = 0; i < count; i++)
        {
            Sprite sp = null;
            if (foodSprites != null && foodSprites.Length > 0)
            {
                for (int attempt = 0; attempt < 4 && sp == null; attempt++)
                {
                    sp = foodSprites[UnityEngine.Random.Range(0, foodSprites.Length)];
                }
            }
            GameObject go = new GameObject("Tank food", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(fxLayer.transform, false);
            Image img = go.GetComponent<Image>();
            img.sprite = sp;
            img.color = Color.white;
            img.raycastTarget = false;
            img.preserveAspect = true;
            float size = UnityEngine.Random.Range(6.5f, 9.5f) * scale;
            FoodBit b = new FoodBit
            {
                Rt = rt,
                Img = img,
                X = width * UnityEngine.Random.Range(0.28f, 0.72f),
                Y = height - UnityEngine.Random.Range(3f, 14f) * scale,
                RestY = ground + UnityEngine.Random.Range(3f, 11f) * scale,
                FallSpeed = UnityEngine.Random.Range(26f, 40f) * scale,
                Size = size,
                Sway = UnityEngine.Random.Range(3f, 8f) * scale,
                Phase = UnityEngine.Random.Range(0f, 6.28f),
                RestMax = UnityEngine.Random.Range(14f, 22f)
            };
            foods.Add(b);
            Place(rt, new Vector2(b.X, -height + b.Y), new Vector2(size, size), center: true);
        }
    }

    private void RemoveFood(FoodBit bit)
    {
        if (bit == null) return;
        if (bit.Rt != null) Destroy(bit.Rt.gameObject);
        foods.Remove(bit);
    }

    private void UpdateFood(float dt, float width, float height, float now, float scale)
    {
        for (int i = foods.Count - 1; i >= 0; i--)
        {
            FoodBit b = foods[i];
            if (b == null || b.Rt == null) { foods.RemoveAt(i); continue; }
            if (b.RestT < 0f)
            {
                b.Y -= b.FallSpeed * dt;
                b.X += Mathf.Sin(now * 2.4f + b.Phase) * b.Sway * dt;
                b.X = Mathf.Clamp(b.X, 5f * scale, width - 5f * scale);
                b.Tilt = Mathf.Sin(now * 3.1f + b.Phase) * 22f;
                if (b.Y <= b.RestY) { b.Y = b.RestY; b.RestT = 0f; }
            }
            else
            {
                b.RestT += dt;
                b.Tilt = Mathf.Sin(now * 2.2f + b.Phase) * 9f;
                float fade = b.RestMax - b.RestT;
                if (fade <= 0f)
                {
                    if (b.Rt != null) Destroy(b.Rt.gameObject);
                    foods.RemoveAt(i);
                    continue;
                }
                if (fade < 3.5f && b.Img != null)
                {
                    b.Img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(fade / 3.5f));
                }
            }
            Place(b.Rt, new Vector2(b.X, -height + b.Y), new Vector2(b.Size, b.Size), center: true);
            b.Rt.localRotation = Quaternion.Euler(0f, 0f, b.Tilt);
        }
    }

    private void EnsureWeedsSeeded(float width, float height)
    {
        EnsureWeedRoot();
        EnsureWeedRootInView();
        if (weedsSeeded) return;
        weedsSeeded = true;
        weedSpawnTimer = UnityEngine.Random.Range(14f, 30f);
        if (!HasLivingFish()) return;
        bool hasGrazer = false;
        foreach (FishActor a in fish.Values)
        {
            if (a != null && a.Alive && !a.IsCorpse && a.CanGraze) { hasGrazer = true; break; }
        }
        float chance = hasGrazer ? 0.65f : 0.35f;
        if (UnityEngine.Random.value < chance)
        {
            int n = UnityEngine.Random.Range(1, 3);
            for (int i = 0; i < n; i++)
            {
                if (!TrySpawnWeed(width, height)) break;
            }
        }
    }

    private bool EnsureWeedRootInView()
    {
        if (weedRoot == null || waterObject == null) return false;
        if (weedRoot.parent != waterObject.transform) return false;
        int want = Mathf.Min(2, Mathf.Max(0, waterObject.transform.childCount - 1));
        if (weedRoot.GetSiblingIndex() != want) weedRoot.SetSiblingIndex(want);
        return true;
    }

    private bool TrySpawnWeed(float width, float height)
    {
        if (weedRoot == null || width <= 0f || height <= 0f) return false;
        if (weeds.Count >= MaxWeeds) return false;
        float scale = Mathf.Max(1f, width / 160f);
        int variant = UnityEngine.Random.Range(0, WeedSheetFiles.Length);
        Texture2D tex = GetWeedSheet(variant);
        if (tex == null) return false;
        float hMax = UnityEngine.Random.Range(21f, 31f) * scale;
        float w = hMax * WeedSheetAspects[variant];
        float ground = height * (11.5f / 160f);
        float x = width * 0.5f;
        bool ok = false;
        for (int attempt = 0; attempt < 10; attempt++)
        {
            x = UnityEngine.Random.Range(width * 0.10f + w * 0.5f, width * 0.90f - w * 0.5f);
            ok = true;
            for (int i = 0; i < weeds.Count; i++)
            {
                if (weeds[i] != null && Mathf.Abs(weeds[i].X - x) < (w + weeds[i].W) * 0.55f) { ok = false; break; }
            }
            if (ok) break;
        }
        if (!ok) return false;

        GameObject go = new GameObject("Tank weed", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(weedRoot, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.localRotation = Quaternion.identity;
        float baseY = ground - 1.8f * scale;
        bool flip = UnityEngine.Random.value < 0.5f;
        rt.localScale = new Vector3(flip ? -1f : 1f, 1f, 1f);
        rt.anchoredPosition = new Vector2(x, baseY);
        rt.sizeDelta = new Vector2(w, hMax);
        RawImage img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;
        img.color = Color.white;
        img.uvRect = new Rect(0f, 0f, 1f / WeedFrameCount, 1f);
        float phase = UnityEngine.Random.Range(0f, 6.28f);

        weeds.Add(new WeedClump
        {
            Rt = rt,
            Img = img,
            X = x,
            BaseY = baseY,
            W = w,
            HMax = hMax,
            Amount = 1f,
            Shown = 1f,
            Grow = 0f,
            Phase = phase,
            Flip = flip
        });
        try { FishAchievements.OnSeaweedGrown(); } catch { }
        return true;
    }

    private void UpdateWeeds(float dt, float width, float height, float now)
    {
        int maxWeeds = Mathf.Clamp(Mathf.RoundToInt(width / 120f), 2, 3);
        for (int i = weeds.Count - 1; i >= 0; i--)
        {
            WeedClump w = weeds[i];
            if (w == null || w.Rt == null || w.Img == null) { weeds.RemoveAt(i); continue; }
            w.Grow = Mathf.Min(1f, w.Grow + dt / 2.4f);
            // 被啃食：目标量下降后，可视帧按较慢速度一帧帧缩回去，玩家能亲眼看着水草一点点变短。
            w.Shown = Mathf.MoveTowards(w.Shown, w.Amount, dt * 0.11f);
            if (w.Amount <= 0.015f && w.Shown <= 0.03f)
            {
                RemoveWeedAt(i);
                continue;
            }
            float growEase = 1f - (1f - w.Grow) * (1f - w.Grow);
            float frac = Mathf.Clamp01(w.Shown * growEase);
            int frame = Mathf.Clamp(Mathf.RoundToInt(frac * (WeedFrameCount - 1)), 0, WeedFrameCount - 1);
            w.Img.uvRect = new Rect(frame / (float)WeedFrameCount, 0f, 1f / WeedFrameCount, 1f);
            w.Rt.anchoredPosition = new Vector2(w.X, w.BaseY);
            w.Rt.sizeDelta = new Vector2(w.W, w.HMax);
            // 绕根部轻轻摇曳；被啃得越短摆幅越小，并带一点受咬抖动。
            float sway = Mathf.Sin(now * 1.15f + w.Phase) * 1.6f + Mathf.Sin(now * 2.35f + w.Phase * 1.7f) * 0.45f;
            w.Rt.localRotation = Quaternion.Euler(0f, 0f, sway * (0.55f + 0.45f * w.Shown));
            float shiver = 1f + Mathf.Sin(now * 5.2f + w.Phase) * (1f - w.Shown) * 0.05f;
            w.Rt.localScale = new Vector3((w.Flip ? -1f : 1f) * shiver, 1f, 1f);
        }

        // 有时会在缸底冒出新水草。
        if (weedSpawnTimer > 0f) weedSpawnTimer -= dt;
        if (weedSpawnTimer <= 0f)
        {
            weedSpawnTimer = UnityEngine.Random.Range(18f, 38f);
            if (weeds.Count < maxWeeds && HasLivingFish() && UnityEngine.Random.value < 0.72f)
            {
                TrySpawnWeed(width, height);
            }
        }
    }

    private void PrepareSchoolPlay(float dt, float width, float height, float scale)
    {
        foreach (var kv in schools)
        {
            if (!territories.TryGetValue(kv.Key, out SchoolTerritory t)) continue;
            var group = kv.Value;
            if (group.Count < 3 || group.Count > 5) { t.CancelPlay(); continue; }
            double radius = 0.0, speed = double.MaxValue;
            bool eligible = true, ready = true;
            foreach (var actor in group)
            {
                if (!actor.CanJoinPlay) { eligible = false; break; }
                Vector2 d = actor.BodySize(width,height);
                radius = Math.Max(radius, Math.Sqrt(d.x*d.x+d.y*d.y)*0.5);
                speed = Math.Min(speed, actor.PlaySpeed(scale));
                ready &= actor.AtPlaySlot();
            }
            if (!eligible) { t.CancelPlay(); continue; }
            bool wasPlaying = t.Playing;
            t.PreparePlay(dt, group.Count, radius, speed, width, height, ready);
            if (t.CompletedOrbit) try { FishAchievements.OnModernSchoolCompleted(); } catch { }
            if (!wasPlaying && t.Playing)
            {
                // 按当下绕中心的角度分配队位，集合时保持环状顺序，避免横穿彼此。
                group.Sort((a,b) => t.PlayAngleOf(a.PlayX,a.PlayY).CompareTo(t.PlayAngleOf(b.PlayX,b.PlayY)));
                // 选使总集合距离最小的循环偏移（固定顺序，不交叉换位）。
                double best = double.MaxValue; int offset = 0;
                for (int k=0;k<group.Count;k++)
                {
                    double cost=0;
                    for (int i=0;i<group.Count;i++)
                    {
                        t.PlayTarget((i+k)%group.Count, out double x, out double y, out _, out _);
                        double dx=group[i].PlayX-x, dy=group[i].PlayY-y;
                        cost += dx*dx+dy*dy;
                    }
                    if(cost<best) { best=cost; offset=k; }
                }
                for(int i=0;i<group.Count;i++) group[i].PlaySlot=(i+offset)%group.Count;
            }
        }
    }

    private void UpdateEcology(float dt, float width, float height, float scale)
    {
        livingBuffer.Clear();
        foreach (FishActor actor in fish.Values)
        {
            if (actor == null || !actor.Alive) continue;
            actor.ClearMoveOverride();
            if (actor.IsCorpse) continue;
            livingBuffer.Add(actor);
        }
        if (livingBuffer.Count == 0) return;

        // ① 领地意识：草食鱼群的领地内出现孤身（没有同族同伴）的外来鱼 → 整群草食鱼围上去攻击。
        guardTargets.Clear();
        intruders.Clear();
        foreach (KeyValuePair<string, SchoolTerritory> tv in territories)
        {
            SchoolTerritory terr = tv.Value;
            if (terr == null) continue;
            bool anyHerb = false;
            for (int i = 0; i < livingBuffer.Count; i++)
            {
                FishActor m = livingBuffer[i];
                if (m.SchoolKey == tv.Key && m.IsHerbivore && m.SchoolCount >= 2) { anyHerb = true; break; }
            }
            if (!anyHerb) continue;
            FishActor intr = null;
            float margin = 4f * scale;
            for (int i = 0; i < livingBuffer.Count; i++)
            {
                FishActor a = livingBuffer[i];
                if (a.SchoolKey == tv.Key) continue;
                if (a.SchoolCount > 1) continue; // 成群结队的鱼不算“单只入侵”
                Vector2 p = a.Position;
                if (p.x < (float)terr.X0 - margin || p.x > (float)terr.X1 + margin
                    || p.y < (float)terr.Y0 - margin || p.y > (float)terr.Y1 + margin) continue;
                intr = a;
                break;
            }
            if (intr != null)
            {
                guardTargets[tv.Key] = intr;
                if (!intruders.ContainsKey(intr)) intruders[intr] = terr;
            }
        }

        // ② 逐鱼行为优先级：被围攻击逃跑 > 逃跑回领地 > 草食鱼守领地围攻 > 抢鱼食 > 啃底部水草 > 正常鱼群巡游/嬉戏。
        for (int idx = 0; idx < livingBuffer.Count; idx++)
        {
            FishActor a = livingBuffer[idx];
            if (a == null || !a.Alive || a.IsCorpse) continue;

            if (intruders.TryGetValue(a, out SchoolTerritory hterr))
            {
                a.FleeTimer = 2.8f;
                GetShelter(a, hterr, width, height, out float sx, out float sy);
                a.SteerTo(sx, sy, 1.85f);
                continue;
            }
            if (a.FleeTimer > 0f)
            {
                a.FleeTimer = Mathf.Max(0f, a.FleeTimer - dt);
                if (a.FleeTimer > 0f)
                {
                    GetShelter(a, null, width, height, out float sx, out float sy);
                    a.SteerTo(sx, sy, 1.65f);
                    continue;
                }
            }

            if (a.IsHerbivore && !string.IsNullOrEmpty(a.SchoolKey)
                && guardTargets.TryGetValue(a.SchoolKey, out FishActor intr) && intr != null && intr.Alive && !intr.IsCorpse)
            {
                Vector2 ip = intr.Position;
                Vector2 ap = a.Position;
                float dx = ip.x - ap.x;
                float dy = ip.y - ap.y;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                // 分散到入侵者四周的不同方位，围攻而不是所有鱼挤在同一个坐标。
                float theta = a.SchoolSlot * (2f * Mathf.PI / Mathf.Max(2,a.SchoolCount));
                float hx = (a.HalfWidth + intr.HalfWidth)*0.68f + 2f*scale;
                float hy = (a.HalfHeight + intr.HalfHeight)*0.85f + 3f*scale;
                a.SteerTo(ip.x + Mathf.Cos(theta)*hx, ip.y + Mathf.Sin(theta)*hy, 1.5f);
                float reach = a.HalfWidth + intr.HalfWidth + 7f * scale;
                if (dist <= reach && a.BiteCooldown <= 0f)
                {
                    a.BiteCooldown = 0.85f + (a.SeedForOrder & 7) * 0.025f;
                    BiteIntruder(a, intr, scale);
                }
                continue;
            }

            // 抢鱼食：鱼食优先，越饿（今天还没吃饱）越积极，吃完一份短暂停顿再抢下一份。
            if (a.EatPause <= 0f && foods.Count > 0 && TankLife.FeedsLeftToday(a.Item) > 0)
            {
                Vector2 ap = a.Position;
                FoodBit best = null;
                float bestD = float.MaxValue;
                for (int i = 0; i < foods.Count; i++)
                {
                    FoodBit b = foods[i];
                    if (b == null || b.Rt == null) continue;
                    float dx = b.X - ap.x;
                    float dy = b.Y - ap.y;
                    float d = dx * dx + dy * dy;
                    if (d < bestD) { bestD = d; best = b; }
                }
                if (best != null)
                {
                    a.SteerTo(best.X, best.Y, 1.55f);
                    float reachX = a.HalfWidth * 0.55f + 10f * scale;
                    float reachY = a.HalfHeight + 8f * scale;
                    if (Mathf.Abs(best.X - ap.x) <= reachX && Mathf.Abs(best.Y - ap.y) <= reachY)
                    {
                        EatFood(a, best, scale);
                    }
                    continue;
                }
            }

            // 啃底部水草：草食 / 杂食鱼会游过去一口口把水草啃短，直到啃光。
            if (a.Territory?.Playing == true) continue; // 嬉戏期间暂停啃草；抢食、逃跑、围攻仍优先。
            if (a.CanGraze && a.EatPause <= 0f && weeds.Count > 0)
            {
                Vector2 ap = a.Position;
                WeedClump best = null;
                float bestD = float.MaxValue;
                for (int i = 0; i < weeds.Count; i++)
                {
                    WeedClump w = weeds[i];
                    if (w == null || w.Rt == null || w.Amount <= 0.03f || w.Grow < 0.35f) continue;
                    float wx = w.X;
                    float wy = w.BaseY + w.HMax * 0.55f;
                    float dx = wx - ap.x;
                    float dy = wy - ap.y;
                    float d = dx * dx + dy * dy;
                    if (d < bestD) { bestD = d; best = w; }
                }
                if (best != null)
                {
                    float off = (((a.SeedForOrder & 7) - 3.5f) * 2.0f) * scale;
                    float tx = best.X + off;
                    float ty = best.BaseY + best.HMax * (0.15f + 0.85f * best.Shown) * 0.62f;
                    a.SteerTo(tx, ty, 1.2f);
                    float reachX = a.HalfWidth + best.W * 0.45f + 2f * scale;
                    float reachY = a.HalfHeight + best.HMax * 0.5f + 5f * scale;
                    if (Mathf.Abs(tx - ap.x) <= reachX && Mathf.Abs(ty - ap.y) <= reachY && a.BiteCooldown <= 0f)
                    {
                        a.BiteCooldown = UnityEngine.Random.Range(0.9f, 1.35f);
                        best.Amount = Mathf.Max(0f, best.Amount - UnityEngine.Random.Range(0.055f, 0.085f));
                        try { FishAchievements.OnSeaweedBite(); } catch { }
                    }
                    continue;
                }
            }
        }
    }

    private void GetShelter(FishActor a, SchoolTerritory threatTerr, float width, float height, out float sx, out float sy)
    {
        sx = width * 0.5f;
        sy = height * 0.5f;
        if (a != null && !string.IsNullOrEmpty(a.SchoolKey)
            && territories.TryGetValue(a.SchoolKey, out SchoolTerritory own) && own != null)
        {
            // 逃回自己的领地（有同族同伴时等于回到族群身边寻求庇护）。
            sx = (float)((own.X0 + own.X1) * 0.5);
            sy = (float)((own.Y0 + own.Y1) * 0.5);
            return;
        }
        if (a != null && threatTerr != null)
        {
            float tx = (float)((threatTerr.X0 + threatTerr.X1) * 0.5);
            sx = a.Position.x < tx ? width * 0.12f : width * 0.88f;
            sy = Mathf.Clamp(height * 0.8f, height * 0.2f, height * 0.9f);
        }
    }

    private void EatFood(FishActor actor, FoodBit bit, float scale)
    {
        RemoveFood(bit);
        float grewCm;
        int newGrade;
        if (!TankLife.TryFeed(actor.Item, out grewCm, out newGrade))
        {
            actor.SetEatPause(0.4f);
            return;
        }
        actor.SetEatPause(UnityEngine.Random.Range(0.55f, 0.95f));
        Vector2 p = actor.Position;
        float top = p.y + actor.HalfHeight + 3f * scale;
        if (newGrade >= 0)
        {
            string gradeName = Loc.GradeName(newGrade);
            SpawnFloat(Loc.T("tank.gradeUp", gradeName), new Vector2(p.x, top + 4f * scale), new Color(1f, 0.86f, 0.40f, 1f), 2.0f);
        }
        else if (grewCm > 0.01f)
        {
            SpawnFloat(Loc.T("tank.float.grow", grewCm.ToString("0.0", CultureInfo.InvariantCulture)),
                new Vector2(p.x, top), new Color(0.72f, 1f, 0.78f, 1f), 1.2f);
        }
    }

    private void BiteIntruder(FishActor attacker, FishActor prey, float scale)
    {
        if (prey == null || !prey.Alive || prey.IsCorpse) return;
        try
        {
            float maxHp = Mathf.Max(1f, prey.MaxHealth);
            float dmg = Mathf.Max(0.5f, maxHp * 0.016f);
            AquacultureHelper.ModifyHealth(prey.Item, -dmg);
            prey.OnBitten();
            try { FishAchievements.OnTerritoryBite(); } catch { }
            float hp = AquacultureHelper.GetHealth(prey.Item);
            if (hp <= 0f)
            {
                try { AquacultureHelper.OnFishDead(prey.Item); } catch { }
                prey.MarkDead();
                try { FishAchievements.OnFishDied(); } catch { }
                Vector2 p = prey.Position;
                SpawnFloat(Loc.T("tank.float.dead"), new Vector2(p.x, p.y + prey.HalfHeight + 3f * scale),
                    new Color(1f, 0.55f, 0.50f, 1f), 1.6f);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank territory bite failed: " + e.Message);
        }
    }

    private TextMeshProUGUI FindFloatTemplate()
    {
        try
        {
            if (hintText != null && hintText.handler != null && hintText.handler.text != null) return hintText.handler.text;
            if (row != null && row.handler != null) return row.handler.GetComponentInChildren<TextMeshProUGUI>(true);
            if (grid != null && grid.handler != null) return grid.handler.GetComponentInChildren<TextMeshProUGUI>(true);
        }
        catch { }
        return null;
    }

    private void SpawnFloat(string text, Vector2 pos, Color color, float life)
    {
        if (string.IsNullOrEmpty(text) || fxLayer == null) return;
        TextMeshProUGUI template = FindFloatTemplate();
        GameObject go = new GameObject("Tank float", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(fxLayer.transform, false);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        if (template != null)
        {
            if (template.font != null) t.font = template.font;
            if (template.fontSharedMaterial != null) t.fontSharedMaterial = template.fontSharedMaterial;
        }
        else if (TMP_Settings.defaultFontAsset != null)
        {
            t.font = TMP_Settings.defaultFontAsset;
        }
        t.fontSize = 8f;
        t.color = color;
        t.fontStyle = FontStyles.Bold;
        t.horizontalAlignment = HorizontalAlignmentOptions.Center;
        t.verticalAlignment = VerticalAlignmentOptions.Middle;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;
        t.enableAutoSizing = false;
        t.richText = false;
        t.raycastTarget = false;
        t.text = text;
        floats.Add(new TankFloat
        {
            Rt = rt,
            Txt = t,
            X = pos.x,
            Y = pos.y,
            Life = Mathf.Max(0.5f, life),
            Rise = 12f,
            Color = color
        });
    }

    private void UpdateFloats(float dt, float width, float height, float scale)
    {
        for (int i = floats.Count - 1; i >= 0; i--)
        {
            TankFloat f = floats[i];
            if (f == null || f.Rt == null) { floats.RemoveAt(i); continue; }
            f.Age += dt;
            if (f.Age >= f.Life)
            {
                Destroy(f.Rt.gameObject);
                floats.RemoveAt(i);
                continue;
            }
            float k = f.Age / f.Life;
            float y = f.Y + f.Rise * scale * f.Age * (1.2f - 0.5f * k);
            if (f.Txt != null)
            {
                Color c = f.Color;
                c.a = 1f - Mathf.Clamp01((k - 0.55f) / 0.45f);
                f.Txt.color = c;
            }
            Place(f.Rt, new Vector2(f.X, -height + y), new Vector2(160f * scale, 14f * scale), center: true);
        }
    }

    private HpBar CreateHpBar()
    {
        GameObject go = new GameObject("Tank hp", typeof(RectTransform), typeof(Image));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(fxLayer.transform, false);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        Image bg = go.GetComponent<Image>();
        bg.color = new Color(0.04f, 0.07f, 0.10f, 0.88f);
        bg.raycastTarget = false;
        GameObject fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        RectTransform fillRt = (RectTransform)fillGo.transform;
        fillRt.SetParent(rt, false);
        fillRt.anchorMin = fillRt.anchorMax = new Vector2(0f, 1f);
        fillRt.pivot = new Vector2(0f, 1f);
        fillRt.anchoredPosition = new Vector2(0.6f, -0.6f);
        Image fill = fillGo.GetComponent<Image>();
        fill.color = new Color(0.46f, 0.90f, 0.46f, 1f);
        fill.raycastTarget = false;
        return new HpBar { Rt = rt, Fill = fill };
    }

    private void UpdateHpBars(float width, float height, float scale)
    {
        List<FishActor> stale = null;
        foreach (KeyValuePair<FishActor, HpBar> kv in hpBars)
        {
            if (kv.Key == null || !kv.Key.Alive || kv.Key.IsCorpse)
            {
                if (stale == null) stale = new List<FishActor>();
                stale.Add(kv.Key);
            }
        }
        if (stale != null)
        {
            for (int i = 0; i < stale.Count; i++)
            {
                if (hpBars.TryGetValue(stale[i], out HpBar bar) && bar != null && bar.Rt != null) Destroy(bar.Rt.gameObject);
                hpBars.Remove(stale[i]);
            }
        }
        foreach (FishActor actor in fish.Values)
        {
            if (actor == null || !actor.Alive || actor.IsCorpse) continue;
            float frac = actor.HealthFraction;
            if (frac >= 0.999f)
            {
                if (hpBars.TryGetValue(actor, out HpBar hidden) && hidden != null && hidden.Rt != null && hidden.Rt.gameObject.activeSelf)
                {
                    hidden.Rt.gameObject.SetActive(false);
                }
                continue;
            }
            if (!hpBars.TryGetValue(actor, out HpBar bar) || bar == null || bar.Rt == null)
            {
                bar = CreateHpBar();
                hpBars[actor] = bar;
            }
            if (!bar.Rt.gameObject.activeSelf) bar.Rt.gameObject.SetActive(true);
            float barW = 26f * scale;
            float barH = 3.4f * scale;
            Vector2 p = actor.Position;
            float y = p.y + actor.HalfHeight + 5.5f * scale;
            Place(bar.Rt, new Vector2(p.x, -height + y), new Vector2(barW, barH), center: true);
            bar.Fill.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.5f, (barW - 1.2f * scale) * frac), Mathf.Max(0.5f, barH - 1.2f * scale));
            bar.Fill.color = Color.Lerp(new Color(0.94f, 0.30f, 0.24f, 1f), new Color(0.46f, 0.90f, 0.46f, 1f),
                Mathf.Clamp01((frac - 0.12f) / 0.55f));
        }
    }

    internal static void Place(RectTransform rect, Vector2 position, Vector2 size, bool center)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = center ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}