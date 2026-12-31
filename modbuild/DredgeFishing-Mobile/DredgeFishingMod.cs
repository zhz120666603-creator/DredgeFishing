using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DredgeFishing
{
    [Serializable]
    public class FishOverride
    {
        public string id;
        public long value;
        public int weight;
    }

    [Serializable]
    public class DexRecord
    {
        public string id;
        public int count;
        public float maxCm;
        public int trophyCount;
        public bool maxTrophy;
    }

    [Serializable]
    public class FishingConfig
    {
        // Chance that a cast yields a species egg instead of a fish.
        public float roeChance = 0.20f;

        // Chance that hatching an egg produces an aberration (the "gold" SSR).
        public float aberrationHatchChance = 0.05f;

        public float valueMultiplier = 1.0f;
        public float weightMultiplier = 1.0f;

        // Egg sell value as a ratio of the base fish value.
        public float roeValueRatio = 0.25f;

        // （旧版 toolDropChance 字段已移除：垃圾场不再掉落鱼竿 / 鱼箱，工具只由每周一的 NPC 出售。）

        // 每件工具每级提供的加成百分比（鱼竿=大体型，鱼篓=稀有/畸变）。
        public const int DefaultToolBonusPerLevel = 3;
        public int toolBonusPerLevel = DefaultToolBonusPerLevel;

        // 退休水产养殖户上门时是否上架工具并收购鱼。
        public bool enableFarmerShop = true;

        // 钓鱼时钓出「海底宝箱」与「深海金钥」的概率（0~1，默认 5% / 5%；旧配置里缺这个字段时同样用默认值）。
        public const float DefaultChestChance = 0.05f;
        public float chestChance = DefaultChestChance;
        public float chestKeyChance = 0.05f;

        // 银河钓场抛竿时钩到原版杂物（垃圾 / 废金属 / 玻璃碎片 / 空酒瓶 / 金属螺丝 / 普通电子零件）的概率。
        // 默认 3%（在「稀有」同级的基础略作上调）；旧配置里缺这个字段时同样用默认值。
        public float vanillaJunkChance = 0.03f;

        // 银河钓场抛竿时钓到海草（草料，2×2 海草 / 1×2 小海草）的总概率（0~1，默认 8%），
        // 在石祭坛判定之后、原版杂物与鱼卵/鱼判定之前抽取。旧配置缺这个字段时回落到 8%。
        public float seaweedChance = 0.08f;

        // 银河钓场抛竿时钓出「特殊藏品」（深空遗珍）的总概率（0~1，默认 0.5%，在宝箱 / 金钥判定之后抽取）。
        // 旧配置里缺这个字段时同样用默认值。
        public float treasureChance = 0.005f;

        // 海底宝箱里另出「特殊藏品」的概率 = treasureChance × 本系数（默认 0.8，即比直接钓到略低一点）。
        // 每只宝箱最多出 1 件遗物。旧配置里缺这个字段（反序列化成 0）时同样回落到 0.8。
        public float chestRelicChanceRatio = 0.8f;

        // 科技鱼箱的缸底内景主题：coral(珊瑚花园，默认) / creek(浅沙溪谷) / grotto(幽蓝岩窟) / relics(深空遗迹)。
        public string tankScene = "coral";

        public FishOverride[] fishOverrides;

        // 说明：图鉴解锁与捕获记录（次数 / 历史最大体长）已改为「按存档」保存——写在图鉴书物品自己的
        // DREDGE_DEX_TAG 上（见 CodexBook.DexTag），随存档走，不再放全局 fishing_config.json。
        // 旧版的 discoveredFish / dex 两个字段已移除（旧配置文件里的同名字段会被 JsonUtility 忽略）。
    }

    public class RoeInfo
    {
        public string RoeId;
        public string RoeName;
        public string BaseFishId;
        public string BaseName;
        public int Weight;
        public long Value;
        public bool IsFry;
        public List<string> AberrationIds = new List<string>();
    }

    public class DredgeFishingMod : IMod
    {
        public const string ModId = "dredge_fishing";
        public const string LocationId = "galaxy_fishing";
        internal static AfterhourEventDefinition TideBulletinDef;
        public const string BgTextureKey = "galaxy_fishing_bg";
        // v3.11.44 受精鱼卵：与未受精卵共用物品 id（<fishId>_roe），靠下述 tag 区分变体。
        // 不用原版 FISH_FERTILIZED_TAG：原版会把受精卵移出 FOOD（无法点击孵化）并禁止拖拽，本模组鱼卵保持可点击使用。
        public const string RoeFertilizedTag = "DREDGE_ROE_FERTILIZED_TAG";
        public const float RoeFertilizedChance = 0.5f;       // 钓鱼/宝箱获得鱼卵时，受精与未受精各 50%
        public const float RoeFertilizedAberrationMul = 1.5f; // 受精卵孵化时畸变概率 ×1.5

        public static DredgeFishingMod Instance;
        public static FishingConfig Config;

        private static void RegisterEconomyOptions()
        {
            var cfg = ModHelper.GetConfig(ModId);
            string section = Loc.T("balance.title");
            var price = cfg.Define("fishPrice", 100, section, () => Loc.T("balance.price"), 25, 500, () => Loc.T("balance.price.tip")+"\n"+Loc.T("balance.fair"));
            var odds = cfg.Define("highGrade", 5.5f, section, () => Loc.T("balance.odds"), 0f, 100f, () => Loc.T("balance.odds.tip")+"\n"+Loc.T("balance.fair"));
            var conversion = cfg.Define("fishBaseConversion", 0, section, () => Loc.T("balance.convert"), 0, FishPricing.MaxManualConversion, () => Loc.T("balance.convert.tip")+"\n"+Loc.T("balance.fair"));
            var meat = cfg.Define("fishMeat", 100, section, () => Loc.T("balance.meat"), 25, 200, () => Loc.T("balance.meat.tip")+"\n"+Loc.T("balance.fair"));
            var bonus = cfg.Define("rareMeat", 3, section, () => Loc.T("balance.bonus"), 0, 15, () => Loc.T("balance.bonus.tip")+"\n"+Loc.T("balance.fair"));
            FishPricing.PricePercent = price.Value;
            FishPricing.BaseConversion = Mathf.Clamp(conversion.Value, 0, FishPricing.MaxManualConversion);
            conversion.OnChanged += v => { FishPricing.BaseConversion = Mathf.Clamp(v, 0, FishPricing.MaxManualConversion); RefreshOwnedFish(); };
            FishPricing.MeatPercent = meat.Value;
            FishPricing.RarePoints = bonus.Value;
            FishPricing.HighGradeOdds = GradeOdds(odds.Value);
            odds.OnChanged += v => FishPricing.HighGradeOdds = GradeOdds(v);
            price.OnChanged += v => { FishPricing.PricePercent = v; RefreshOwnedFish(); };
            meat.OnChanged += v => { FishPricing.MeatPercent = v; RefreshOwnedFish(); };
            bonus.OnChanged += v => { FishPricing.RarePoints = v; RefreshOwnedFish(); };
        }

        private static int GradeOdds(float percent) =>
            float.IsNaN(percent) ? 550 : Mathf.RoundToInt(Mathf.Clamp(percent, 0f, 100f) * 100f);

        private static void RefreshOwnedFish()
        {
            var store = EmporiumEntry.Instance;
            if (store == null) return;
            var items = store.GetAllOwnedItems();
            if (items == null) return;
            foreach (var item in items)
                if (item != null && item.IsTag("FISH_ITEM_TAG")) RefreshFishInfo(item);
        }

        [HarmonyLib.HarmonyPatch(typeof(ModConfigWindow), nameof(ModConfigWindow.Open))]
        internal static class EconomyLabels
        {
            private static void Postfix(LoadedMod __0, CustomUIWindow __result)
            {
                if (__result == null || __0?.Manifest?.ID != ModId) return;
                // Independent native action: never part of the economy Apply/Reset controls.
                try { TideRoomEntry.AddResetSetting(__result); }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] room entry reset setting failed: " + e.Message); }
                foreach (var key in new[] { "fishPrice", "highGrade", "fishMeat", "rareMeat" })
                {
                    var slider = __result.Get(key);
                    var label = __result.Get("label_" + key);
                    if (slider == null || label == null) continue;
                    string title = label.GetText();
                    Action<float> show = v => label.SetText(title + "  " + (key == "rareMeat" ? "+" : "") +
                        v.ToString(key == "highGrade" ? "0.##" : "0") + "%");
                    slider.OnSlider(show);
                    show(slider.GetFloat());
                    __result.Get("reset")?.OnClick(() => show(slider.GetFloat()));
                }
            }
        }

        // 本 mod 的全部鱼卵 / 胎生幼体（供海底宝箱战利品池使用）。
        public static IReadOnlyList<RoeInfo> RoeList { get { return _roeList; } }

        private bool _registered;

        // Last UISettings.gridSize the item sprites were rescaled for. -1 = not done.
        private static int _ppuAppliedGrid = -1;

        private static readonly List<RoeInfo> _roeList = new List<RoeInfo>();
        private static readonly Dictionary<string, RoeInfo> _roeByRoeId = new Dictionary<string, RoeInfo>();
        // 现实中胎生/卵胎生（幼体母体内发育）：产物图标为幼体，名称用“幼体”而非“鱼卵”。
        private static readonly HashSet<string> LiveBearingIds = new HashSet<string>
        {
            "dredge_sawfish", "dredge_hammerhead_shark", "dredge_eagle_shark",
            "dredge_sleeper_shark", "dredge_goblin_shark", "dredge_blacktip_reef_shark",
            "dredge_bronze_whaler", "dredge_frilled_shark", "dredge_devil_ray",
            "dredge_stingray", "dredge_coelacanth"
        };
        // 普通鱼 id -> 其畸变形态 id 列表（鱼篓“稀有/畸变”加成与孵化共用）。
        private static readonly Dictionary<string, List<string>> _abByBase =
            new Dictionary<string, List<string>>();

        public void Init(ModManifest manifest)
        {
            Instance = this;

            // v3.9：全部贴图 / 本地化已内嵌进 DLL；在 Init 阶段直接灌入 LoadedMod（早于原版 LoadModAssets），
            // 这样单 DLL 分发（没有散装 Textures/Localization 目录）也能正常显示。
            EmbeddedAssets.EnsureLoaded();
            // [mobile] 散装贴图由移植版 AOT ModLoader 自己加载；HybridCLR 下热更 MonoBehaviour watcher 不可靠，不挂。

            // v2.13：按游戏当前语言本地化（mod 列表简介、鱼名/描述、界面文案）。
            Loc.Init(manifest);

            string folder = ResolveModFolder();
            Config = LoadConfig();
            ApplyConfig(Config);
            RegisterEconomyOptions();
            BuildRoeTable();
            CodexBook.Prepare();
            RegisterAllSpecies();
            EnsureSpritePPU();
            EnsureBackgroundSprite();

            ModHook.OnModItemDirectoryInit += OnItemDirectoryInit;
            ModHook.OnGameLoadedInit += OnGameLoadedInit;
            ModHook.OnGameLoadedLate += OnGameLoadedLate;
            ModHook.OnNewGameStarted += OnNewGameStarted;
            ModHook.OnAfterhourArriveLate += OnAfterhourArriveLateGlobal;
            ModHook.OnAfterhourLeaveLate += OnAfterhourLeaveLateGlobal;
            ModHook.OnShutterClosedLate += OnShutterClosedLateGlobal;
            // v3.11.56：游戏写存档前把收藏室状态刷进图鉴书 ROOM_TAG（并同步 ModData 备份），避免鱼缸数据漏存。
            ModHook.OnGameSaving += OnGameSavingGlobal;
            TryRegisterImmediate();

            // 退休水产养殖户（每周一上门，既收购鱼也出售鱼竿 / 鱼箱；工具无其它获取途径）。
            FishingTools.HookFarmer();

            // v3.22.0：王尔德网络节点「深渊标本商」+ 电话联系 + 次日上门店铺。
            try { DredgeMerchant.Install(); }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] merchant install failed: " + e.Message); }

            AfterhourLocation.Register(new GalaxyFishingLocation());

            // v3.11.7：快速交通界面卡片下方展示的是该地点的进行中夜间事件；
            // 给银河钓场挂一条每日刷新的「潮汐预报」公告，让卡片始终有内容（不影响任何数值）。
            try
            {
                TideBulletinDef = new AfterhourEventDefinition
                {
                    id = "dredge_tide_bulletin",
                    locationId = LocationId,
                    source = ModId,
                    title = () => Loc.T("tide.news.title"),
                    description = () =>
                    {
                        StoreEvent tev = TideEvents.BuildNewsEvent();
                        return tev != null ? tev.newsDescription : "";
                    },
                    durationDays = 1,
                    dailyChancePercent = 100f
                };
                AfterhourEvents.Register(TideBulletinDef);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide bulletin event register failed: " + e.Message);
            }

            Debug.Log("[DredgeFishing] initialized. fish=" + FishData.All.Length +
                      " eggs=" + _roeList.Count +
                      " roeChance=" + Config.roeChance +
                      " hatchAberration=" + Config.aberrationHatchChance +
                      " folder=" + folder);
        }

        public void OnEnable() { }

        public void OnDisable()
        {
            ModHook.OnModItemDirectoryInit -= OnItemDirectoryInit;
            ModHook.OnGameLoadedInit -= OnGameLoadedInit;
            ModHook.OnGameLoadedLate -= OnGameLoadedLate;
            ModHook.OnNewGameStarted -= OnNewGameStarted;
            ModHook.OnAfterhourArriveLate -= OnAfterhourArriveLateGlobal;
            ModHook.OnAfterhourLeaveLate -= OnAfterhourLeaveLateGlobal;
            ModHook.OnShutterClosedLate -= OnShutterClosedLateGlobal;
            ModHook.OnGameSaving -= OnGameSavingGlobal;
            try { AfterhourLocation.RemoveSource(ModId); } catch { }
            try { AfterhourEvents.RemoveSource(ModId); } catch { }
            try { FishingTools.Unhook(); } catch { }
            try { DredgeMerchant.Unhook(); } catch { }
            try { CloseV322Uis(); } catch { }
            TideRoomUI.CloseIfAny();
            AltarUI.CloseIfAny();
            try { AchievementToast.Clear(); } catch { }
            try { AchievementWindow.Close(); } catch { }
            try { ForgeGuide.Close(); } catch { }
        }

        private static void OnShutterClosedLateGlobal()
        {
            try { SpiritFish.OnShutterClosedLate(); } catch { }
        }

        // v3.11.56：原版每次写存档（自动存档/手动存档）前，把收藏室鱼缸与祭坛状态同步到本次原版存档。
        private static void OnGameSavingGlobal()
        {
            try { TideRoomState.Save(); } catch { }
        }

        // 到达别的地点时兜底关掉银河钓场的信用点 HUD（万一没走 Return / Leave），
        // 同时关闭潮汐收藏室（它是当铺主界面的全屏界面，不该出现在夜间外出里）。
        private static void OnAfterhourArriveLateGlobal(string locationId)
        {
            try { CloseV322Uis(); } catch { }
            try { SeaChests.EnsureAfterhourChestRules(); } catch { }
            TideRoomUI.CloseIfAny();
            AltarUI.CloseIfAny();
            if (locationId != LocationId)
            {
                GalaxyFishingLocation.DestroyCreditHudIfAny();
                // v3.36.0：到了别的地点，银河钓场界面绝对不能跟着出现（残留就立即销毁）。
                try { GalaxyFishingUI.CloseIfAny(); } catch { }
            }
            // 已离开当铺：立即藏起墙上的潮汐收藏室鱼入口（不能出现在银河钓场等钓鱼场景）。
            TideRoomEntry.RefreshVisibilityImmediate();
        }

        // 回到当铺店内：立即恢复墙上的鱼入口。
        private static void OnAfterhourLeaveLateGlobal(string locationId)
        {
            TideRoomEntry.RefreshVisibilityImmediate();
        }

        // 关闭 v3.22.0 新增的界面（选鱼列表、萃取机面板等）。
        private static void CloseV322Uis()
        {
            try { if (DredgePickUI.IsOpen) DredgePickUI.CloseIfAny(); } catch { }
            try { MutagenExtractorUI.CloseIfAny(); } catch { }
        }

        // Pitfall #10/#14 / recipe 12: scene UI objects are destroyed when returning to
        // the main menu or loading another save. Drop cached references so the next
        // location open rebuilds them instead of touching destroyed Unity objects.
        private void OnGameLoadedInit()
        {
            EmbeddedAssets.EnsureLoaded();
            CloseV322Uis();
            TideRoomUI.CloseIfAny();
            AltarUI.CloseIfAny();
            try { AchievementToast.Clear(); } catch { }
            try { AchievementWindow.Close(); } catch { }
            try { ForgeGuide.Close(); } catch { }
            // v3.13.0：读档完成前锁住收藏室存档写入，避免加载途中用空内存覆盖图鉴书标签/备份。
            try { TideRoomState.PrepareForLoad(); } catch { }
            // 每周商人按 dayCounter 去重；换存档/读档时必须清零，否则同一天数的另一个存档会漏刷 NPC。
            FishingTools.ResetDailyGuards();
            GalaxyFishingLocation.ResetRuntimeRefs();
            // UISettings and mod textures are ready by the time a save/game loads;
            // rescale before the inventory builds so existing saved fish also look right.
            EnsureSpritePPU();
            EnsureBackgroundSprite();
            // 图鉴物品工厂（在 PaperUI 书数据已注册的前提下，确保物品也一定可创建）。
            CodexBook.EnsureItemRegistered();
            // v3.22.0：特殊商人工厂 / 已解锁玩家的电话簿号码。
            try { DredgeMerchant.EnsureRegistered(); } catch { }
        }

        // 存档全部载入完毕（背包解码之后）：读回本存档图鉴书的记录、补发「暗涌图鉴」并预建书页。
        private void OnGameLoadedLate()
        {
            TideRoomEntry.EnsureCreated();
            CodexBook.EnsureItemRegistered();
            CodexBook.RefreshFromBook();
            // v3.11.56：先读回潮汐收藏室状态（优先找带有 ROOM_TAG 的那本图鉴书），再走 EnsureGifted，
            // 避免图鉴书被判定不规范而销毁补发时，鱼缸里的鱼跟着旧书一起丢了。
            TideRoomState.LoadFromBook();
            CodexBook.EnsureGifted();
            // v3.13.0：若旧图鉴书被回收补发了新书，把刚恢复的收藏室状态同步写进新书。
            try { TideRoomState.SyncToBooksAfterGift(); } catch { }
            // v3.15.0：图鉴已就绪后，用图鉴捕获次数补算旧存档的成就（不弹窗），随后正常解锁都会弹提示。
            try { FishAchievements.OnSaveLoaded(); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] achievements load failed: " + e.Message); }
            CodexBook.Prebuild();
            // 拍卖/售价平衡调整：旧存档里已有的宝箱与特殊藏品按新价格刷新。
            SeaChests.RefreshPrices();
            SpecialTreasures.RefreshPrices();
            LoreNotes.LoadFromBook();
            try { TideEvents.EnsureSchedule(); }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] tide schedule init failed: " + e.Message); }
            TideRoomEntry.EnsureCreated();
            // 预热海底宝箱战利品池（除机器与背包外的全部物品），避免开箱瞬间卡顿。
            SeaChests.WarmPool();
            // v3.22.0：读档完毕（PlayerStore 已就绪）再确保已解锁玩家的电话簿里有特殊商人，
            // 并给读档/克隆出来的畸变药剂、萃取机重新挂上双击回调。
            try { DredgeMutagen.RebindOwned(); } catch { }
            try { DredgeMaterials.RebindOwned(); } catch { }
            try { PurgeRemovedDisplayTanks(); } catch { }
            try { DredgeMerchant.EnsureRegistered(); } catch { }
        }

        /// <summary>v3.42.0：旧存档里残留的展示鱼缸（dredge_tank_*）已不再注册，读档后直接清除，避免变成无用问号物品。</summary>
        private static void PurgeRemovedDisplayTanks()
        {
            EmporiumEntry emp = EmporiumEntry.Instance;
            if (emp == null) return;
            List<GameItem> all = emp.GetAllOwnedItems();
            if (all == null) return;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                GameItem it = all[i];
                if (it == null) continue;
                string id = it.identifier ?? "";
                if (!id.StartsWith("dredge_tank_", StringComparison.Ordinal)) continue;
                try { it.Destroy(); } catch { }
            }
        }

        // 新游戏开始（初始物品发放完毕）：清空上一个存档的图鉴记录、赠送「暗涌图鉴」并预建书页。
        private void OnNewGameStarted(string scenarioId)
        {
            TideRoomEntry.EnsureCreated();
            CloseV322Uis();
            TideRoomUI.CloseIfAny();
            try { AchievementToast.Clear(); } catch { }
            try { AchievementWindow.Close(); } catch { }
            try { ForgeGuide.Close(); } catch { }
            FishingTools.ResetDailyGuards();
            try { DredgeMerchant.EnsureRegistered(); } catch { }
            CodexBook.EnsureItemRegistered();
            CodexBook.ResetDex();
            CodexBook.EnsureGifted();
            CodexBook.Prebuild();
            TideRoomState.ResetForNewGame();
            try { TideRoomState.MarkNewGameReady(); } catch { }
            LoreNotes.ResetForNewGame();
            TideRoomEntry.EnsureCreated();
            SeaChests.WarmPool();
        }

        // ---------- egg table ----------

        private void BuildRoeTable()
        {
            _roeList.Clear();
            _roeByRoeId.Clear();

            // One egg per normal (non-aberration) species.
            foreach (FishRecord f in FishData.All)
            {
                if (f.Aberration) continue;

                bool fry = LiveBearingIds.Contains(f.Id);
                RoeInfo info = new RoeInfo
                {
                    RoeId = f.Id + "_roe",
                    RoeName = Loc.RoeName(f, fry),
                    BaseFishId = f.Id,
                    BaseName = f.Name,
                    Weight = f.Weight,
                    IsFry = fry,
                    Value = Math.Max(1L, (long)Math.Round(f.Value * Config.roeValueRatio))
                };
                _roeList.Add(info);
                _roeByRoeId[info.RoeId] = info;
            }

            // Attach every aberration variant (id ends with _ab_<n>) to its base.
            Regex abRegex = new Regex(@"^(.+)_ab_\d+$", RegexOptions.Compiled);
            foreach (FishRecord f in FishData.All)
            {
                if (!f.Aberration) continue;
                Match m = abRegex.Match(f.Id);
                if (m.Success)
                {
                    string baseId = m.Groups[1].Value;
                    RoeInfo info = _roeList.FirstOrDefault(r => r.BaseFishId == baseId);
                    if (info != null)
                    {
                        info.AberrationIds.Add(f.Id);
                    }
                }
            }

            _abByBase.Clear();
            foreach (RoeInfo r in _roeList)
            {
                if (r.AberrationIds.Count > 0)
                    _abByBase[r.BaseFishId] = r.AberrationIds;
            }
        }

        // ---------- item registration ----------

        private void OnItemDirectoryInit(ModItemDirectory directory)
        {
            // 绝不能让异常穿出 ModHook 回调：原版 ModItemDirectory.InitDirectory 不吞异常，
            // 一旦中断会让整个物品目录只剩半成品，新开档时 AddAlwayItems 找不到原版初始物品，
            // 直接表现为「开局送的东西全都不见了」。这里兜底并逐阶段容错。
            try
            {
                // 此时 LoadedMod 已加入 ModLoader.Mods、LoadModAssets 也跑完了；把内嵌贴图灌进 Sprites 字典。
                EmbeddedAssets.EnsureLoaded();
                Register(directory);
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] OnItemDirectoryInit failed: " + e);
            }
        }

        private void TryRegisterImmediate()
        {
            try
            {
                ModItemDirectory dir = UnityEngine.Object.FindObjectOfType<ModItemDirectory>();
                // factoryDictionary is public and only non-null after the directory's
                // Awake/InitDirectory has run (which also fires OnModItemDirectoryInit).
                if (dir != null && dir.factoryDictionary != null)
                {
                    Register(dir);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] immediate register failed: " + e.Message);
            }
        }

        private void Register(ModItemDirectory dir)
        {
            if (_registered || dir == null) return;

            Stage("fish", () =>
            {
                foreach (FishRecord f in FishData.All)
                {
                    if (dir.Has(f.Id)) continue;
                    FishRecord rec = f;
                    dir.Add(f.Id, () => CreateFish(rec));
                }
            });

            Stage("roe", () =>
            {
                if (_roeList == null) return;
                foreach (RoeInfo roe in _roeList)
                {
                    if (dir.Has(roe.RoeId)) continue;
                    RoeInfo captured = roe;
                    dir.Add(roe.RoeId, () => CreateRoe(captured));
                }
            });

            // v3.11.45：卵生鱼的鱼苗物品 <fishId>_fry（1×1 幼年形态；放入原版养殖水箱后过夜长成成鱼）。
            Stage("fry", () =>
            {
                if (_roeList == null) return;
                foreach (RoeInfo roe in _roeList)
                {
                    if (roe.IsFry) continue; // 胎生鱼没有卵期，_roe 本身就是幼体
                    // v3.11.54：鱼苗物品 id 统一为 <fishId>_fry，与贴图文件、species.fryIdentifier/build 阶段贴图保持一致
                    // （旧版误拼成 <fishId>_roe_fry，找不到贴图导致物品生成器里全是问号）。
                    string fryId = roe.BaseFishId + "_fry";
                    if (dir.Has(fryId)) continue;
                    RoeInfo captured = roe;
                    dir.Add(fryId, () => CreateFry(captured));
                }
            });

            // 分类肉品（蟹/海胆/鱿鱼/虾/螺）。
            Stage("meat", () =>
            {
                foreach (MeatDef meat in FishMeats.All)
                {
                    if (dir.Has(meat.Id)) continue;
                    MeatDef captured = meat;
                    dir.Add(meat.Id, () => FishMeats.Create(captured));
                }
            });

            // 两件可升级工具。
            Stage("tools", () => FishingTools.Register(dir));

            // 「暗涌图鉴」书物品 + PaperUI 书数据。
            Stage("codex", () => CodexBook.Register(dir));

            // 海底宝箱（木/石/铁/鎏金）+ 深海金钥。
            Stage("seachests", () => SeaChests.Register(dir));

            // 特殊藏品（深空遗珍，v3.6）：钓鱼极小概率钓出，可出售 / 收藏 / 放入展示柜提升吸引力。
            Stage("treasures", () => SpecialTreasures.Register(dir));

            // v3.11.0：石祭坛 / 鱼骨头、线索纸条。
            Stage("altar", () => AltarSystem.Register(dir));
            // v3.11.41：小/中/大堆鱼骨（拖鱼骨头到鱼骨头/骨堆上合成）。
            Stage("bonepiles", () => BonePiles.Register(dir));
            // v3.11.51：钓鱼草料——海草（2×2）与小海草（1×2），可喂草食性鱼。
            Stage("seaweed", () => Seaweed.Register(dir));
            Stage("lorenotes", () => LoreNotes.Register(dir));
            // v3.22.0：特殊商人的畸变药剂 / 畸变萃取机 / 鳗鱼卵（展示鱼缸已在 v3.42.0 移除）。
            Stage("v322", () =>
            {
                DredgeMutagen.Register(dir);
            });
            // v3.47.0：48 种畸变素材、13 件畸变造物、三台加工机器、旧日封箱与 [畸变] 标签。
            Stage("materials", () => DredgeMaterials.Register(dir));
            // v3.33.0：功能性鱼相关物品——蓝血试管（鲎 + 原版外科手术工具抽取，占格 1×2）。
            Stage("functional", () => FunctionalFish.Register(dir));
        Stage("cult", () => CultNpc.Init());
            Stage("npcs", () => DredgeNpcs.Init());

            _registered = true;
            Stage("ppu", EnsureSpritePPU);
            Stage("bg", EnsureBackgroundSprite);
            Debug.Log("[DredgeFishing] registered " + FishData.All.Length +
                      " fish and " + (_roeList != null ? _roeList.Count : 0) + " eggs.");
        }

        private static void Stage(string name, Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] register stage '" + name + "' failed: " + e);
            }
        }

        // The mod loader creates every item sprite at PPU=100. Our fish art is exported
        // at 128 source px/cell (DREDGE 原图原生密度 99~128 px/格，1:1 贴入不重采样), so PPU=100
        // would render it 8x too large; recreate each sprite with
        // PPU = textureWidth*100/(cellsWide*gridSize), making SetNativeSize() produce
        // exactly W*gridSize reference pixels so the icon matches the blue footprint.
        // gridSize is read live because the serialized UISettings asset can differ from
        // the 16 code default. Safe to call repeatedly; retries until UISettings and
        // the loaded mod textures are available, and re-applies if gridSize changes.
        internal static void EnsureSpritePPU()
        {
            try
            {
                UISettings ui = UISettings.current;
                if (ui == null || ui.gridSize <= 0) return;
                int grid = ui.gridSize;
                if (_ppuAppliedGrid == grid) return;

                LoadedMod loaded = ModLoader.Mods.Find(m =>
                    m.Manifest != null && m.Manifest.ID == ModId);
                if (loaded == null || loaded.Sprites == null || loaded.Sprites.Count == 0)
                    return;

                DecorativeAquariums.EnsureSprites(loaded, grid);
                int done = 0;
                foreach (FishRecord f in FishData.All)
                {
                    if (TryRescaleSprite(loaded, f.Sprite, f.W, grid)) done++;
                }
                // 鱼卵与胎生幼体均为 1×1 单格；受精变体贴图为 <RoeId>_fert。
                foreach (RoeInfo r in _roeList)
                {
                    if (TryRescaleSprite(loaded, r.RoeId, 1, grid)) done++;
                    if (!r.IsFry && TryRescaleSprite(loaded, r.RoeId + "_fert", 1, grid)) done++;
                    if (!r.IsFry && TryRescaleSprite(loaded, r.BaseFishId + "_fry", 1, grid)) done++;
                }
                // 五类特色肉自有贴图；PPU 按各档实际占格宽计算，避免 2×2 肉块被缩成 1 格。
                foreach (MeatDef md in FishMeats.All)
                    if (TryRescaleSprite(loaded, md.Sprite, md.W, grid)) done++;
                // v3.33.0：蓝血试管 1 格宽 × 2 格高（64×128 @ 64px/格）。
                if (TryRescaleSprite(loaded, FunctionalFish.TubeSprite, FunctionalFish.TubeW, grid)) done++;
                // 工具：鱼竿 4 格宽、鱼篓 2 格宽；v3.11.48 钓鱼佬套装 4×4（64px/格，256×256）。
                if (TryRescaleSprite(loaded, ToolData.Rod.Sprite, ToolData.Rod.W, grid)) done++;
                if (TryRescaleSprite(loaded, ToolData.Basket.Sprite, ToolData.Basket.W, grid)) done++;
                if (TryRescaleSprite(loaded, ToolData.Kit.Sprite, ToolData.Kit.W, grid)) done++;
                // 图鉴书：2 格宽 × 3 格高（贴图 256×384 @ 128px/格）。
                if (TryRescaleSprite(loaded, CodexBook.ItemSprite, CodexBook.W, grid)) done++;
                if (TryRescaleSprite(loaded, GuideGift.Id, CodexBook.W, grid)) done++;
                // 海底宝箱（6 格宽 × 4 格高，闭合 / 开启 _u 两态）与深海金钥（1 格宽 × 2 格高）。
                for (int i = 0; i < SeaChests.All.Length; i++)
                {
                    if (TryRescaleSprite(loaded, SeaChests.All[i].Sprite, SeaChests.W, grid, true)) done++;
                    if (TryRescaleSprite(loaded, SeaChests.All[i].Sprite + "_u", SeaChests.W, grid, true)) done++;
                }
                if (TryRescaleSprite(loaded, SeaChests.KeySprite, 1, grid)) done++;
                // 特殊藏品：按各自的占格宽度缩放（2~3 格宽，128px/格）。
                if (SpecialTreasures.All != null)
                {
                    for (int i = 0; i < SpecialTreasures.All.Length; i++)
                    {
                        TreasureDef td = SpecialTreasures.All[i];
                        if (td != null && TryRescaleSprite(loaded, td.Sprite, td.W, grid)) done++;
                    }
                }
                // 石祭坛（3 格宽）/ 鱼骨头（v3.11.26 起 2 格宽）/ 线索纸条（2 格宽）
                if (TryRescaleSprite(loaded, AltarSystem.AltarSprite, 3, grid)) done++;
                if (TryRescaleSprite(loaded, AltarSystem.FishBonesSprite, 2, grid)) done++;
                // v3.11.46 鱼骨头堆：小 2×2 / 中 3×3 / 大横版 4 宽 × 3 高（128px/格）。
                if (TryRescaleSprite(loaded, BonePiles.SmallSprite, BonePiles.SmallW, grid)) done++;
                if (TryRescaleSprite(loaded, BonePiles.MediumSprite, BonePiles.MediumW, grid)) done++;
                if (TryRescaleSprite(loaded, BonePiles.BigSprite, BonePiles.BigW, grid)) done++;
                // v3.11.51 海草：大丛 2×2 / 小段 1×2（64px/格）。
                foreach (SeaweedDef sd in Seaweed.All)
                    if (TryRescaleSprite(loaded, sd.Sprite, sd.W, grid)) done++;
                if (TryRescaleSprite(loaded, LoreNotes.NoteSprite, 2, grid)) done++;
                // v3.22.0：畸变药剂 / 畸变萃取机 / 鳗鱼卵（受精变体）；6 条人工畸变鱼随 FishData.All 自动处理。
                // 畸变药剂 1 格宽 × 2 格高（64×128 @ 64px/格）；萃取机 3×3。
                if (TryRescaleSprite(loaded, DredgeMutagen.MutagenId, 1, grid)) done++;
                if (TryRescaleSprite(loaded, DredgeMutagen.ExtractorId, 3, grid)) done++;
                if (TryRescaleSprite(loaded, DredgeMutagen.EelRoeId, 1, grid)) done++;
                if (TryRescaleSprite(loaded, DredgeMutagen.EelRoeId + "_fert", 1, grid)) done++;

                // v3.47 新增物品与开箱图标也须按逻辑占格缩放。
                foreach (string key in DredgeMaterials.SpriteKeys())
                    if (DredgeMaterials.TryGetFootprint(key, out int width, out _, out _) &&
                        TryRescaleSprite(loaded, key, width, grid, DredgeMaterials.CraftedOf(key) != null)) done++;

                if (done > 0) _ppuAppliedGrid = grid; // [mobile] 一个都没缩放成功时保留重试机会
                Debug.Log("[DredgeFishing] sprite PPU applied for " + done +
                          " icons at gridSize=" + grid);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] sprite PPU upgrade failed: " + e.Message);
            }
        }

        private static bool TryRescaleSprite(LoadedMod loaded, string key, int cellsWide, int grid, bool smoothArt = false)
        {
            if (string.IsNullOrEmpty(key) || cellsWide <= 0) return false;
            if (!loaded.Sprites.TryGetValue(key, out Sprite oldSprite) ||
                oldSprite == null || oldSprite.texture == null)
                return false;

            var tex = oldSprite.texture;
            if (smoothArt)
            {
                // These illustrated chests are high-resolution art, not native pixel sprites.
                // Generate mipmaps once for clean minification, keeping the original pixels/alpha.
                if (tex.mipmapCount <= 1 && tex.isReadable)
                {
                    var filtered = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, true);
                    filtered.name = key + "_smooth";
                    filtered.SetPixels32(tex.GetPixels32());
                    filtered.wrapMode = TextureWrapMode.Clamp;
                    filtered.Apply(true, false);
                    tex = filtered;
                }
                tex.filterMode = tex.mipmapCount > 1 ? FilterMode.Trilinear : FilterMode.Bilinear;
                tex.anisoLevel = 1;
            }
            float targetPPU = oldSprite.rect.width * 100f / (cellsWide * grid);
            if (targetPPU <= 0f) return false;
            if (tex == oldSprite.texture && Mathf.Approximately(oldSprite.pixelsPerUnit, targetPPU)) return true;

            Sprite fresh = Sprite.Create(
                tex,
                oldSprite.rect,
                // Sprite.pivot 返回像素，Create 要求相对矩形的归一化坐标。
                new Vector2(oldSprite.pivot.x / oldSprite.rect.width, oldSprite.pivot.y / oldSprite.rect.height),
                targetPPU,
                0u,
                SpriteMeshType.FullRect);
            if (smoothArt) fresh.name = key;
            if (fresh == null) return false; // [mobile] Sprite.Create 失败时不要把已有图标覆盖成 null
            loaded.Sprites[key] = fresh;
            return true;
        }

        // 背景图放在 Textures 根目录，加载器只把它放进 Textures 字典；
        // 而快速交通卡片缩略图走 Sprites 字典解析（modId:key）。这里把背景 Texture2D
        // 补注册成 Sprite 到 Sprites，避免卡片显示 “IMAGE PLACEHOLDER”。
        private static void EnsureBackgroundSprite()
        {
            try
            {
                LoadedMod loaded = ModLoader.Mods.Find(m =>
                    m.Manifest != null && m.Manifest.ID == ModId);
                if (loaded == null || loaded.Sprites == null) return;
                if (loaded.Sprites.ContainsKey(BgTextureKey)) return;

                if (loaded.Textures != null &&
                    loaded.Textures.TryGetValue(BgTextureKey, out Texture2D tex) && tex != null)
                {
                    Sprite sprite = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f), 100f);
                    if (sprite != null) loaded.Sprites[BgTextureKey] = sprite; // [mobile] null 保护
                }
            }
            catch { }
        }

        // Builds the multi-line colored stat block shown above the DREDGE flavor text.
        // DREDGE has no grams/diet/health/hunger/tank data (those belong to the live
        // aquaculture simulation), so only real, derivable facts are shown; the meat
        // calorie figure is a gameplay estimate because DREDGE measures length in cm.
        private static string BuildFishInfo(FishRecord f, GameItem item)
        {
            const string label = "<color=#6FD6D6>";
            const string reset = "</color>";
            // 说明：每行只保留一个标签色（标签青、数值白）。
            // 不再行内嵌套第二个 <color> 标签，避免 tooltip 解析时把白色标签原样泄漏成文本。

            // 读取本条随机体长 cm（与售价有关，但不直接按长度换算重量和出肉）。
            float cm = 0f;
            if (item != null)
            {
                try { cm = item.GetTagReadonly("DREDGE_CM_TAG").GetFloat(); }
                catch { cm = 0f; }
            }
            if (cm <= 0f)
            {
                if (f.MinSize > 0f && f.MaxSize > 0f)
                    cm = Mathf.Lerp(f.MinSize, f.MaxSize, 0.5f);
                else
                    cm = 10f;
            }
            string size = cm.ToString("0.00") + "cm";

            string active = Loc.ActiveShort(f.Active);

            // 品级：每条鱼钓起时掷定并写入 DREDGE_GRADE_TAG（普通..传说 0..6，畸变固定 7）。
            // 旧存档里没有这个标签的鱼不显示这一行。
            string gradeLine = "";
            if (item != null)
            {
                int grade = -1;
                try
                {
                    if (f.Aberration) grade = 7;
                    else if (item.IsTag(GradeTag)) grade = item.GetTagReadonly(GradeTag).GetInt();
                }
                catch { grade = -1; }
                if (grade < 0)
                {
                    // v3.11.39：没有品级标签的老鱼（旧存档 / 非钓获渠道）也反推一个品级并显示，保证每条鱼都有「品质」行
                    long v0 = 0L;
                    try { v0 = item.unitValue; } catch { v0 = 0L; }
                    grade = FishHoverInfo.ResolveGrade(-1, f, v0);
                }
                if (grade >= 0 && grade < Loc.GradeCount)
                {
                    gradeLine = "\n" + label + Loc.T("info.grade") + reset +
                        "<color=" + GradeHex[grade] + "><b>" + Loc.GradeName(grade) + "</b></color>";
                }
            }

            // 宰杀掉落：与原版 CreateFilletPieces 的结算完全一致——实际肉量 = floor((已摄食 − 卵热量) × 转化率)，
            // 已死亡（尸体）的鱼原版直接读 FISH_CARCASS_KCAL_TAG；肉量按档位拆分，余量 ≥25 千卡额外出 1 块鱼边角料。
            // （此前这里是拿 FISH_KCAL_GROWN_TAG 直接估的：没乘 0.85 转化率、也没算边角料，和真实掉落对不上。）
            int meatKcal = 0;
            if (item != null)
            {
                try
                {
                    if (item.IsTag("FISH_IS_DEAD_TAG"))
                        meatKcal = item.GetTagReadonly("FISH_CARCASS_KCAL_TAG").GetInt();
                    else
                        meatKcal = AquacultureHelper.GetMeatKcal(item);
                }
                catch { meatKcal = 0; }
            }
            if (meatKcal <= 0 && item != null && !item.IsTag("FISH_KCAL_EATEN_TAG") && !item.IsTag("FISH_IS_DEAD_TAG"))
            {
                // 工厂实例尚未写入热量标签时，用老年档克重 × 每克热量 × 转化率做代表性估算（按个体出肉率）。
                if (FishSpecies.All.TryGetValue(SpeciesId(f), out FishSpecies sp) && sp != null)
                    meatKcal = FishPricing.MeatKcal(sp.stageWeightGrams[5] * sp.growthKcalPerGram,
                        sp.conversionEfficiency, GradeForItem(item));
            }
            List<(string id, int count)> yield = FishMeats.ExpectedYield(f, meatKcal);
            string yieldLine = "";
            if (yield.Count > 0)
            {
                string parts = string.Join(" + ",
                    yield.Select(y => Loc.T("info.yield.part", y.count, FishMeats.TierLabel(y.id))));
                yieldLine = "\n" + label + Loc.T("info.yield.label") + reset +
                    Loc.T("info.yield.value", parts);
            }

            if (item != null && item.IsTag("FISH_ITEM_TAG") && !item.IsTag("FISH_IS_DEAD_TAG") &&
                FishSpecies.All.TryGetValue(SpeciesId(f), out FishSpecies current) && current != null)
                yieldLine += "\n" + label + Loc.T("info.meatRate") + reset +
                    FishPricing.ConversionPercent(current.conversionEfficiency, GradeForItem(item)) + "%  ×  " + FishPricing.MeatPercent + "%";

            // v3.12.0：鱼箱零食投喂与品阶进度（只对进过鱼箱或喂过的鱼显示；畸变固定品阶不显示进阶目标）。
            string feedLine = "";
            if (item != null)
            {
                bool inTank = false;
                try { inTank = item.parentInventory != null && item.parentInventory.IsTag(FishingTools.TankGridTag); } catch { inTank = false; }
                int fedTotal = Tank.TankLife.FedTotal(item);
                if (inTank || fedTotal > 0)
                {
                    int today = Tank.TankLife.FeedsToday(item);
                    feedLine = "\n" + label + Loc.T("info.tankFeed") + reset +
                        Loc.T("info.tankFeed.value", today, Tank.TankLife.MaxFeedsPerDay, fedTotal);
                    if (!f.Aberration)
                    {
                        int gNow = GradeForItem(item);
                        if (gNow >= 0 && gNow < 6)
                        {
                            int pts = Tank.TankLife.GradePoints(item);
                            int need = Tank.TankLife.GradeThreshold(gNow);
                            feedLine += "\n" + label + Loc.T("info.tankGrade") + reset +
                                Loc.T("info.tankGrade.value", Mathf.Min(pts, need), need, Loc.GradeName(gNow + 1));
                        }
                    }
                }
            }

            // v3.47.0：畸变鱼的素材掉落预览与养殖副产物提示。
            try
            {
                if (item != null && (f.Aberration || FunctionalFish.IsAberrantId(f.Id)))
                    DredgeMaterials.EnsureAberrantType(item);
            }
            catch { }
            string materialLine = "";
            if (item != null)
            {
                try { materialLine = DredgeMaterials.BuildFishMaterialTooltip(f.Id, item); }
                catch { materialLine = ""; }
            }

            // 体重、肉类热量、食性、生长加成、健康/饥饿、需水量、下一阶段等
            // 由原版 AquacultureHelper 养殖面板生成（见 CreateFish 中的 InitFishItem）。
            // 鱼种介绍放在 shortDescription 末尾（原版用白色正体渲染）；不写 flavorText，
            // 否则原版会把 flavorText 统一画成灰色斜体。
            string lore = EscapeRich(Loc.FishDesc(f));
            string body =
                label + Loc.T("info.size") + reset + size + "\n" +
                label + Loc.T("info.active") + reset + active +
                gradeLine +
                yieldLine +
                feedLine +
                materialLine;
            if (!string.IsNullOrEmpty(lore)) body += "\n\n" + lore;
            return body;
        }

        // 物品 identifier → FishRecord 查表（懒构建；供 tooltip 刷新与其它按标识取记录的场景用）。
        private static Dictionary<string, FishRecord> _fishById;
        private static readonly object _fishByIdLock = new object();

        public static FishRecord FindFishRecord(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (_fishById == null)
            {
                lock (_fishByIdLock)
                {
                    if (_fishById == null)
                    {
                        Dictionary<string, FishRecord> map =
                            new Dictionary<string, FishRecord>(StringComparer.Ordinal);
                        if (FishData.All != null)
                        {
                            foreach (FishRecord f in FishData.All)
                            {
                                if (f != null && !string.IsNullOrEmpty(f.Id)) map[f.Id] = f;
                            }
                        }
                        _fishById = map;
                    }
                }
            }
            return _fishById.TryGetValue(id, out FishRecord rec) ? rec : null;
        }

        /// <summary>某个基础鱼种在本模组里的自然畸变分支（按 _ab_1/_ab_2/_ab_3 顺序；没有则返回 null）。</summary>
        public static List<string> AberrationIdsOf(string baseFishId)
        {
            if (string.IsNullOrEmpty(baseFishId)) return null;
            return _abByBase.TryGetValue(baseFishId, out List<string> list) ? list : null;
        }

        // 悬停查看本 Mod 的鱼时，按当前标签重新生成自定义描述块（体长/稀有度/宰杀掉落）。
        // 养殖（喂食、生长、变成尸体）会改变热的肉量，shortDescription 是创建时算的旧值，
        // 这里在 tooltip 组装前刷新，保证“宰杀掉落”永远等于当前这条鱼实际会掉的东西。
        public static void RefreshFishInfo(GameItem item)
        {
            if (item == null || FishData.All == null) return;
            FishRecord rec = FindFishRecord(item.identifier);
            if (rec == null) return;
            if (!item.IsTag("FISH_ITEM_TAG")) return;
            // v3.11.43：售价随「品质 / 体重 / 体长 / 物种 / 生长天数」实时重算（旧鱼在此迁移）。
            try { RefreshFishPrice(item, rec); } catch { }
            string info = BuildFishInfo(rec, item);
            if (item.shortDescription != info) item.shortDescription = info;
        }

        // ---------- 鱼价实时刷新（v3.11.43） ----------

        public static void SetFloatTag(GameItem item, string tag, float value)
        {
            try
            {
                item.ModifyTag(tag, state => { state.Enable().SetFloat(value); });
            }
            catch { }
        }

        public static void SetIntTag(GameItem item, string tag, int value)
        {
            try
            {
                item.ModifyTag(tag, state => { state.Enable().SetInt(value); });
            }
            catch { }
        }

        public static float GetFloatTag(GameItem item, string tag, float fallback)
        {
            try
            {
                if (item.IsTag(tag))
                {
                    float v = item.GetTagReadonly(tag).GetFloat();
                    if (v > 0f && !float.IsNaN(v) && !float.IsInfinity(v)) return v;
                }
            }
            catch { }
            return fallback;
        }

        public static int GetIntTag(GameItem item, string tag, int fallback)
        {
            try
            {
                if (item.IsTag(tag)) return item.GetTagReadonly(tag).GetInt();
            }
            catch { }
            return fallback;
        }

        /// <summary>
        /// v3.11.46：取一条本模组鱼的品级（0..7：普通..传说 / 畸变）。
        /// 优先读钓获时写好的品级标签；旧存档缺标签时按畸变变种或售价倍率反推，兜底「普通」。
        /// </summary>
        public static int GradeForItem(GameItem item)
        {
            if (item == null) return 0;
            try
            {
                FishRecord rec = FindFishRecord(item.identifier);
                if (rec != null && rec.Aberration) return 7;
                int g = GetIntTag(item, GradeTag, -1);
                if (g >= 0 && g <= 6) return g;
                long v = 0L;
                try { v = item.unitValue; } catch { v = 0L; }
                g = FishHoverInfo.ResolveGrade(-1, rec, v);
                return Mathf.Clamp(g, 0, 6);
            }
            catch { return 0; }
        }

        /// <summary>
        /// v3.11.43：按「品质 × 体重 × 体长 × 物种 × 原版生长天数」重新计算本 Mod 活鱼的售价并写回 unitValue。
        /// 随机项（小游戏品质 / 个体波动 / 幸运 / 遗物）来自钓起时写好的标签，重算不会改变它们。
        /// </summary>
        public static void RefreshFishPrice(GameItem item)
        {
            if (item == null) return;
            try { RefreshFishPrice(item, FindFishRecord(item.identifier)); } catch { }
        }

        private static void RefreshFishPrice(GameItem item, FishRecord f)
        {
            if (item == null || f == null) return;
            if (!item.IsTag("FISH_ITEM_TAG")) return;
            FishSpecies sp;
            if (!FishSpecies.All.TryGetValue(SpeciesId(f), out sp) || sp == null) return;

            int version = GetIntTag(item, FishPricing.VerTag, 0);

            // 品级：畸变恒为 7；旧存档没有品级标签的鱼按售价倍率反推并补写（只在迁移时做一次）。
            int grade;
            if (f.Aberration) grade = 7;
            else grade = GetIntTag(item, GradeTag, -1);
            if (grade < 0 || grade > 6)
            {
                long oldVal = 0L;
                try { oldVal = item.unitValue; } catch { oldVal = 0L; }
                grade = FishHoverInfo.ResolveGrade(-1, f, oldVal);
                if (!f.Aberration) SetIntTag(item, GradeTag, grade);
            }

            // 体重：与原版养殖面板同一来源（身体热量推导出的实际克重；GetWeightGrams 补丁已乘品质体型倍率）。
            float sizeMul = FishPricing.SizeMul(grade);
            int grams = 0;
            try { grams = AquacultureHelper.GetWeightGrams(item); } catch { grams = 0; }
            if (grams <= 0)
            {
                int stage = 2;
                try { stage = Mathf.Clamp((int)AquacultureHelper.GetStage(item), 2, 5); } catch { stage = 2; }
                FishPricing.WeightStages(f, out int wj, out int wa, out int wad, out int we);
                grams = Mathf.RoundToInt((stage <= 2 ? wj : (stage == 3 ? wa : (stage == 4 ? wad : we))) * sizeMul);
            }

            // 体长：旧鱼没有 cm 标签 → 按当前体重分位补；鱼在缸里养大后体重分位超过现有体长 → cm 跟着长（只增不减）。
            // v3.11.46：分位用「基础克重（除以品质体型倍率）」算，再按实际鱼龄计算超长部分 —— 与 FinalizeCatch
            // 和预览公式完全一致；否则被倍率推过 1.0 的体重分位会把高品级鱼的体长直接顶到上限。
            int baseGrams = Mathf.Max(1, Mathf.RoundToInt(grams / Mathf.Max(0.01f, sizeMul)));
            float tCm = Mathf.Clamp01(FishPricing.WeightProgress(f, baseGrams));
            float cmOld = 0f;
            try
            {
                if (item.IsTag("DREDGE_CM_TAG")) cmOld = item.GetTagReadonly("DREDGE_CM_TAG").GetFloat();
            }
            catch { cmOld = 0f; }
            int age = GetIntTag(item, "FISH_AGE_TAG", -1);
            if (age < 0) age = FishPricing.AgeFromProgress(f, tCm);
            float cmGrow = FishPricing.LengthAt(f,tCm,age);
            float cm = cmOld <= 0f ? cmGrow : Mathf.Max(cmOld, cmGrow);
            if (Mathf.Abs(cm - cmOld) > 0.005f) SetFloatTag(item, "DREDGE_CM_TAG", cm);

            float qf = GetFloatTag(item, FishPricing.QualityTag, 1f);
            float var = GetFloatTag(item, FishPricing.VarianceTag, 1f);
            float lucky = GetFloatTag(item, FishPricing.LuckyTag, 1f);
            float relic = GetFloatTag(item, FishPricing.RelicTag, 1f);

            long price = FishPricing.Compute(f, grade, cm, grams, age, qf, var, lucky, relic);
            try { item.unitValue = price; } catch { }
            if (version != FishPricing.Version) SetIntTag(item, FishPricing.VerTag, FishPricing.Version);
        }

        // DREDGE 描述是纯文本，转义可能被富文本解析器误判的尖括号。
        private static string EscapeRich(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("<", "＜").Replace(">", "＞");
        }

        // ---------- aquaculture (live fish) integration ----------

        private const string SpeciesIdPrefix = "DREDGE_SP_";
        private static readonly HashSet<string> _speciesRegistered = new HashSet<string>();

        public static string SpeciesId(FishRecord f)
        {
            return SpeciesIdPrefix + f.Id;
        }

        // Register one vanilla FishSpecies per DREDGE fish. The game's aquaculture
        // simulation (feeding, growth, health/hunger, water, butchery, meat drops) is
        // entirely data-driven by FishSpecies + the FISH_* tags set by InitFishItem.
        private static void RegisterAllSpecies()
        {
            foreach (FishRecord f in FishData.All)
            {
                RegisterSpecies(f);
            }
        }

        private static void RegisterSpecies(FishRecord f)
        {
            string sid = SpeciesId(f);
            if (_speciesRegistered.Contains(sid)) return;
            try
            {
                FishSpecies sp = BuildSpecies(f, sid);
                FishSpecies.All[sid] = sp;
                _speciesRegistered.Add(sid);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] species register failed for " + f.Id +
                                 ": " + e.Message);
            }
        }

        // 按占地格数分体型档位，克重/需水量/饥饿/健康对齐深空原版鱼量级
        // （参照罗非鱼 50–600g、鳗鱼 150–2400g）。展示体长与克重脱钩，
        // 档位内随机出肉量，避免一条鱼宰杀后产出一堆肉。
        private static void SizeTier(FishRecord f,
            out int juveG, out int adolG, out int adultG, out int elderG,
            out int[] water, out float maxHunger, out float maxHealth)
        {
            int cells = FishPricing.Cells(f);
            bool eelLike = FishPricing.EelLike(f);
            // 克重档位与 FishPricing 共用同一份数据，保证价值公式读到的是同一套克重区间。
            FishPricing.WeightStages(f, out juveG, out adolG, out adultG, out elderG);

            if (cells <= 2)
            {
                water = new[] { 100, 100, 100, 250, 500, 700 };
                maxHunger = 600f; maxHealth = 100f;
            }
            else if (cells <= 5)
            {
                water = new[] { 100, 100, 150, 350, 600, 900 };
                maxHunger = 700f; maxHealth = 120f;
            }
            else if (eelLike)
            {
                water = new[] { 0, 0, 200, 600, 1200, 1800 };
                maxHunger = 800f; maxHealth = 150f;
            }
            else
            {
                water = new[] { 0, 0, 200, 600, 1200, 1800 };
                maxHunger = 800f; maxHealth = 150f;
            }
        }

        // 植食/滤食性：以藻类、碎屑或浮游生物为食，不摄食肉类，归原版素食(Herbivore)。
        // 判定优先于肉食：滤食性鲨鱼/鳐鱼也在此列。
        private static bool IsHerbivore(FishRecord f)
        {
            string id = (f.Id ?? "").ToLowerInvariant();
            string name = f.Name ?? "";

            string[] en =
            {
                "mullet", "anchovy", "paddlefish", "devil_ray", "eagle_shark"
            };
            foreach (string k in en)
                if (id.Contains(k)) return true;

            string[] zh =
            {
                "乌鱼", "鳀", "匙吻鲟", "魔鬼鱼", "蝠鲼", "鹰鲨"
            };
            foreach (string k in zh)
                if (name.Contains(k)) return true;

            return false;
        }

        private static bool IsCarnivore(FishRecord f)
        {
            string id = (f.Id ?? "").ToLowerInvariant();
            string name = f.Name ?? "";
            string[] en =
            {
                "shark", "barracuda", "pike", "eel", "angler", "moray", "grouper",
                "tuna", "swordfish", "marlin", "squid", "octopus", "ray", "stingray",
                "gulper", "viper", "dragonfish", "fang", "piranha", "tigerfish",
                "arapaima", "tarpon", "sawfish", "lionfish", "stonefish", "scorpion",
                "monkfish", "wolf", "kerygmachela", "xiphactinus", "mackerel", "bonito",
                "skipjack", "mahi", "dorado", "wahoo", "kingfish", "cobia", "trevally",
                "amberjack", "jack", "snakehead", "bowfin", "garfish", "conger"
            };
            foreach (string k in en)
                if (id.Contains(k)) return true;

            string[] zh =
            {
                "鲨", "梭子鱼", "狗鱼", "鳗", "鮟鱇", "海鳗", "石斑", "金枪", "旗鱼",
                "枪鱼", "鱿", "章鱼", "乌贼", "鳐", "鲼", "龙鱼", "巨口", "吞噬",
                "獠牙", "水虎", "巨骨舌", "大海鲢", "锯鳐", "鲉", "安康", "剑射", "鲭",
                "马鲛", "鲅", "鲣", "鲯鳅", "鬼头刀", "海狼", "鲹", "鳢", "黑鱼", "鲶",
                "鮎", "哲罗", "狗鲑"
            };
            foreach (string k in zh)
                if (name.Contains(k)) return true;

            return false;
        }

        private static FishSpecies BuildSpecies(FishRecord f, string sid)
        {
            // 体型档位：按占地格数对齐深空原版鱼的克重/水量量级。
            // 展示体长（cm）只用于外观，不换算克重，避免一条鱼产出一堆肉。
            SizeTier(f, out int juveG, out int adolG, out int adultG, out int elderG,
                     out int[] water, out float maxHunger, out float maxHealth);

            // Six growth stages (roe/fry/juvenile/adolescent/adult/elder). Our fish
            // are caught as juveniles+; roe/fry stages are unused by the custom egg
            // flow but the arrays must stay length 6 for the vanilla code.
            // v3.11.43：按体型档位套用原版四种生长节奏（13/16/18/34 天，见 FishPricing.GrowthDays），
            // 生长周期同时作为售价的「生长周期倍率」，慢养鱼更值钱。
            int[] days = FishPricing.GrowthDays(f, out int oldAgeDays);
            int[] weights =
            {
                0, 0,
                Mathf.Max(1, juveG),
                Mathf.Max(2, adolG),
                Mathf.Max(3, adultG),
                Mathf.Max(4, elderG)
            };

            // 按物种归类选择宰杀掉落肉品（蟹/海胆/鱿鱼/虾/螺 或 原版鱼/鳗鱼肉）。
            (string id, int kcal)[] meat = FishMeats.MeatItems(FishMeats.Classify(f));

            // v3.11.45：接入原版水产养殖的阶段形态——卵生鱼 鱼卵 <fishId>_roe → 鱼苗 <fishId>_fry（1 格幼年形态）
            // → 成鱼 <fishId>；胎生鱼没有卵期，_roe 物品本身就是幼体，直接当鱼苗用。
            bool liveBearing = LiveBearingIds.Contains(f.Id);
            string roeId = f.Id + "_roe";
            string fryId = liveBearing ? roeId : f.Id + "_fry";

            // v3.11.49：全部本 Mod 鱼种接入原版繁殖——同种喂饱的雌雄成鱼同缸时，雌鱼按原版
            // breedChancePercent=15% 产卵/产苗（胎生鱼 _roe 物品本身就是幼体，直接产苗）。
            // 畸变变种是基础鱼种的同种个体：繁殖产出沿用基础鱼种的 _roe，不生成不存在的 _ab 鱼卵。
            string breedRoeId = roeId;
            int abMark = f.Id.LastIndexOf("_ab_", StringComparison.Ordinal);
            if (abMark > 0)
            {
                string baseId = f.Id.Substring(0, abMark);
                if (FishData.All.Any(x => x.Id == baseId && !x.Aberration)) breedRoeId = baseId + "_roe";
            }
            // v3.22.0：人工畸变体（dredge_*_mut_N）是药剂催生的不育个体，不参与繁殖、不产卵。
            bool artificial = f.Id.IndexOf("_mut_", StringComparison.Ordinal) >= 0;
            int breedChance = artificial ? 0 : 15;
            if (artificial) breedRoeId = null;

            return FunctionalFish.TuneSpecies(new FishSpecies
            {
                speciesID = sid,
                nameKey = null,
                displayName = Loc.FishName(f),
                flavorText = Loc.FishDesc(f) ?? "",
                roeNameKey = null,
                roeFertilizedNameKey = null,
                fryNameKey = null,
                roeIdentifier = breedRoeId,
                fryIdentifier = fryId,
                fishIdentifier = f.Id,
                groupCount = 1,
                stageStartDays = days,
                stageWeightGrams = weights,
                stageWaterNeedMl = water,
                stagePowerPerNight = null,
                oldAgeDays = oldAgeDays,
                maintenanceKcalPer100gPerNight = 2.5f,
                growthKcalPerGram = 1.2f,
                conversionEfficiency = 0.85f,
                maxHunger = maxHunger,
                maxHealth = maxHealth,
                wasteMlPer100gPerNight = 0.5f,
                diet = IsHerbivore(f) ? FishDiet.Herbivore : (IsCarnivore(f) ? FishDiet.Carnivore : FishDiet.Omnivore),
                meatGrowthBoost = 0.25f,
                ignoresWaste = false,
                pelletProof = false,
                wasteSensitivity = 1f,
                skinGraftGrams = 0,
                roeIsMedical = false,
                remediationMlPer100gPerNight = 0f,
                breedChancePercent = breedChance,
                breedHungerRatio = 0.5f,
                meatItems = meat,
                fixedSex = null,
                eggGramsPerNight = 0f,
                eggLoadBodyRatio = 0f,
                eggKcalPerGram = 0f,
                surgeryHealthCostFull = 0f,
                surgeryHealthCostEarly = 0f,
                eggRegrowHealthRatio = 0f,
                surgeryCaviarJars = 0,
                surgeryMixedJars = 0,
                spriteAtlas = ModId,
                stageSprites = new[] { roeId, fryId, f.Sprite, f.Sprite, f.Sprite, f.Sprite },
                fertilizedRoeSprite = null
            }, f);
        }

        // ---------- 品级（v2.11.3 引入 / v2.12.0 体型与售价联动） ----------
        // 每次成功钓获都会现场评定品级：同一鱼种都能以任意品级上岸（普通→传说 共 7 档），
        // 畸变变种固定为第 8 档「畸变」。
        // 权重为万分比：普通 4800 / 良好 2500 / 精良 1400 / 珍稀 750 / 稀有 360 / 棱彩 150 / 传说 40。
        // 品级偏移体型分位（常规体长区间仍可重叠，品质越高通常越大；稀有高龄可超出常规）。
        // 品级同时影响售价倍率；相邻品级价格范围可重叠，畸变另走固定第八档。
        public const string TrophyTag = "DREDGE_TROPHY_TAG";
        public static bool IsTrophy(GameItem item) => item != null && GetIntTag(item,TrophyTag,0)==1;
        public const string GradeTag = "DREDGE_GRADE_TAG";
        // 品级名（普通..畸变）在 Localization/{zh,en}.csv 的 grade.0..7，见 Loc.GradeName(tier)。
        public static readonly string[] GradeHex = { "#A9BBC4", "#8CDEC0", "#7ABDF3", "#C4A0F4", "#F09CCE", "#CCE8FF", "#FFD24D", "#9A5CFF" };
        private static readonly int[] GradeWeights = { 4800, 2500, 1400, 750, 360, 150, 40 };
        // 售价倍率与体型分位区间（8 档）见 FishPricing.GradeFactor / FishPricing.SizeQuantile：
        // v3.11.43 起售价公式统一由 FishPricing.Compute 计算（品质 × 体重 × 体长 × 物种 × 原版生长天数）。

        // 掷品级：返回 0..6（普通..传说）。所有鱼种共用同一套概率，众生平等。
        public static int RollGrade()
        {
            return FishPricing.GradeFromRoll(UnityEngine.Random.Range(0, 10000), GradeWeights);
        }

        // 钓起/孵化时：先掷定品级 → 按品级对应的体型分位区间掷分位 p → 体长 cm 与克重共用同一个 p
        // （品质越高体型越大）→ 再按体型分位、品级倍率、幸运稀有、品质与随机波动计算本条鱼售价
        // （品质越高通常售价越高，但个体体型不同可有价格重叠）。
        // 体重在原版模拟中由身体热量推导，故二分搜索得到目标克重对应的 kcal。
        private static void FinalizeCatch(GameItem item, FishRecord f, FishSpecies sp,
            float quality, bool large, bool lucky, bool fromCatch = true,
            bool starBlessing = false, bool gamble = false, bool goldScale = false, int forcedGrade = -1,
            bool advantage = false, bool maxSize = false, bool goldenTouch = false,
            bool luckyStrike = false, bool rareTide = false, bool trophy = false)
        {
            try
            {
                int wMin = sp.stageWeightGrams[2];
                int wMax = sp.stageWeightGrams[5];

                // 品级：普通鱼现场掷品级（同一种鱼七个品级都可能出现）；畸变变种固定第 8 档「畸变」。
                // 潮汐收藏室：深渊王冠让新鱼获最低为「精良」(2)；幽灵提灯 12% 概率让品级 +1（最高传说 6）。
                // 这些遗物与鱼汛/祭坛祝福只作用于「新钓获」；鱼卵孵化走 fromCatch=false，不白嫖这些加成。
                // Replay the same draws with default odds for the ranking, without advancing the RNG.
                bool randomGrade = !f.Aberration && forcedGrade < 0;
                bool boosted = randomGrade && fromCatch;
                int firstRoll = randomGrade ? UnityEngine.Random.Range(0,10000) : 0;
                int secondRoll = boosted && advantage ? UnityEngine.Random.Range(0,10000) : 0;
                float lanternRoll = boosted && TideRoomState.IsActive("lantern") ? UnityEngine.Random.value : 1f;
                float gambleRoll = boosted && gamble ? UnityEngine.Random.value : 1f;
                int ResolveGrade(int odds)
                {
                    int grade = f.Aberration ? 7 : (forcedGrade >= 0 ? Mathf.Clamp(forcedGrade, 0, 6) : FishPricing.GradeFromRoll(firstRoll,GradeWeights,odds));
                    if (!f.Aberration && fromCatch && forcedGrade < 0)
                    {
                        if (advantage)
                        {
                            int second = FishPricing.GradeFromRoll(secondRoll,GradeWeights,odds);
                            if (second > grade) grade = second;
                        }
                        if (TideRoomState.IsActive("crown") && grade < 2) grade = 2;
                        if (TideRoomState.IsActive("lantern") && lanternRoll < 0.12f)
                            grade = Mathf.Min(6, grade + 1);
                        // 深空潮汐鱼汛：被鱼汛点名的鱼种品级 +1
                        if (TideEvents.IsBoostedFish(f.Id)) grade = Mathf.Min(6, grade + 1);
                        // 祭坛祝福：下次品级 +1 / 下次鱼汛必出精良或稀有及以上
                        if (AltarSystem.HasBlessing(AltarSystem.BlessGradeUp)) grade = Mathf.Min(6, grade + 1);
                        if (TideEvents.IsTideNight())
                        {
                            if (AltarSystem.HasBlessing(AltarSystem.BlessTideFine) && grade < 2) grade = 2;
                            if (AltarSystem.HasBlessing(AltarSystem.BlessTideRare) && grade < 4) grade = 4;
                        }
                        // v3.21.0「深海律动」：至少稀有（4），再叠加赌局/星辉。
                        if (rareTide && grade < 4) grade = 4;
                        // v3.18.0 新祝福：海神的赌局（普通/传说二选一，盖过其他品级加成）与星辉加身（至少棱彩）。
                        if (gamble) grade = gambleRoll < 0.5f ? 0 : 6;
                        else if (starBlessing && grade < 5) grade = 5;
                    }
                    return FishPricing.CatchGrade(grade,trophy,lucky);
                }
                int grade = ResolveGrade(FishPricing.HighGradeOdds);
                item.ModifyTag(GradeTag, state =>
                {
                    state.Enable().SetInt(grade);
                });

                float sizeRoll=UnityEngine.Random.value;
                float extraSize=large ? UnityEngine.Random.Range(0.10f,0.22f) : 0f;
                bool senior = fromCatch && UnityEngine.Random.value < FishPricing.SeniorChance(f);
                int seniorAge=senior ? FishPricing.SeniorAge(f,UnityEngine.Random.value) : 0;
                float wildRoll=senior ? UnityEngine.Random.value : 0f;
                void Measure(int g,out float gramsOut,out int ageOut,out float length)
                {
                    float p=FishPricing.SizeQuantile(g,sizeRoll);
                    if (large) p=Mathf.Clamp01(p+extraSize);
                    if (senior) p=.94f+.06f*p;
                    if (trophy) p=FishPricing.TrophySize(p);
                    if (maxSize) p=1f;
                    gramsOut=Mathf.Lerp(wMin,wMax,p);
                    ageOut=senior ? seniorAge : FishPricing.AgeFromProgress(f,p);
                    length=FishPricing.LengthAt(f,p,ageOut);
                    if (senior) length=FishPricing.WildLength(f,g,length,wildRoll);
                }
                Measure(grade,out float grams,out int age,out float cm);
                float sizeMul=FishPricing.SizeMul(grade);
                item.ModifyTag("DREDGE_CM_TAG", state =>
                {
                    state.Enable().SetFloat(cm);
                });

                item.ModifyTag("FISH_AGE_TAG", state =>
                {
                    state.Enable().SetInt(age);
                });

                float lo = 0f, hi = 200000f;
                for (int i = 0; i < 48; i++)
                {
                    float mid = (lo + hi) * 0.5f;
                    if (AquacultureHelper.GetWeightForBodyKcal(sp, mid) < grams)
                        lo = mid;
                    else
                        hi = mid;
                }

                item.ModifyTag("FISH_KCAL_GROWN_TAG", state =>
                {
                    state.Enable().SetFloat(hi);
                });
                item.ModifyTag("FISH_KCAL_EATEN_TAG", state =>
                {
                    state.Enable().SetFloat(hi);
                });

                // ---- 动态售价（v3.11.43：品质 × 体重 × 体长 × 物种 × 原版生长天数） ----
                // 小游戏品质 0.92~1.08（直接出鱼恒 1.00）、个体波动 ±3%、幸运稀有 1.35~1.7、
                // 王尔德车标 / 海妖螺号遗物加成：全部在钓起时掷定并写入标签，之后 RefreshFishPrice
                // 只按当前体重 / 体长 / 年龄实时重算基础价，不会重复掷这些随机项。公式见 FishPricing.Compute。
                float qualityFactor = 0.92f + 0.16f * Mathf.Clamp01(quality);
                float variance = UnityEngine.Random.Range(0.97f, 1.03f);
                float luckyBonus = (!f.Aberration && lucky) ? UnityEngine.Random.Range(1.35f, 1.7f) : 1f;
                // 潮汐收藏室：王尔德车标（新钓鱼售价 +5%，仅新钓获）、海妖螺号（畸变鱼售价 +5%，孵化同样适用）。
                float relicMul = 1f;
                if (fromCatch && TideRoomState.IsActive("emblem")) relicMul *= 1.05f;
                if (f.Aberration && TideRoomState.IsActive("conch")) relicMul *= 1.05f;
                // v3.18.0 点金之鳞：新钓获售价 +50%。
                if (fromCatch && goldScale) relicMul *= 1.5f;
                // v3.21.0「黄金之手」+35% / 「幸运一击」翻倍。
                if (fromCatch && goldenTouch) relicMul *= 1.35f;
                if (fromCatch && luckyStrike) relicMul *= 2f;

                SetFloatTag(item, FishPricing.QualityTag, qualityFactor);
                SetFloatTag(item, FishPricing.VarianceTag, variance);
                SetFloatTag(item, FishPricing.LuckyTag, luckyBonus);
                SetFloatTag(item, FishPricing.RelicTag, relicMul);
                SetIntTag(item, FishPricing.VerTag, FishPricing.Version);

                // 售价按「实际克重（基础克重 × 品质体型倍率）」计算，与 GetWeightGrams 补丁后的面板体重一致。
                item.unitValue = FishPricing.Compute(f, grade, cm, Mathf.RoundToInt(grams * sizeMul), age,
                    qualityFactor, variance, luckyBonus, relicMul);
                if (fromCatch)
                {
                    item.EnableTag("DREDGE_CATCH_TAG");
                    if (StoreStation.Instance!=null) SetIntTag(item,FishAchievements.CatchDate,StoreStation.Instance.dayCounter);
                    if (trophy)
                    {
                        int g=ResolveGrade(550);
                        Measure(g,out float weight,out int years,out float length);
                        long score=FishPricing.Compute(f,g,length,Mathf.RoundToInt(weight*FishPricing.SizeMul(g)),years,
                            qualityFactor,variance,luckyBonus,relicMul,true);
                        SetIntTag(item,FishAchievements.StandardValue,(int)Math.Min(int.MaxValue,score));
                    }
                }

                // 用本条随机到的体长刷新自定义描述行。
                item.shortDescription = BuildFishInfo(f, item);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] finalize catch failed for " + f.Id +
                                 ": " + e.Message);
            }
        }

        /// <summary>v3.22.0：非钓鱼渠道获得的特殊鱼（人工畸变罗非/鳗鱼、药剂催生的畸变体）统一结算：定品级/体长/售价并登记图鉴。</summary>
        internal static void FinalizeSpecialFish(GameItem fish, FishRecord rec)
        {
            if (fish == null || rec == null) return;
            try
            {
                FishSpecies sp = null;
                FishSpecies.All.TryGetValue(SpeciesId(rec), out sp);
                FinalizeCatch(fish, rec, sp, 1f, false, false, false);
                RecordCatchToCodex(fish, rec);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] finalize special fish failed (" + rec.Id + "): " + e.Message);
            }
        }

        // 「暗涌图鉴」登记：必须在鱼真正进入玩家背包（TryAcceptAll 成功）之后调用。
        // 累计获得次数 +1、历史最大体长取最大值，并立即写盘。
        // （v2.12.0 前写在 FinalizeCatch 里：背包已满、鱼被销毁时也会误记一次捕获与最大体长。）
        public static void RecordCatchToCodex(GameItem item, FishRecord f)
        {
            if (item == null || f == null) return;
            float cm = 0f;
            try
            {
                if (item.IsTag("DREDGE_CM_TAG"))
                    cm = item.GetTagReadonly("DREDGE_CM_TAG").GetFloat();
            }
            catch { cm = 0f; }
            CodexBook.RecordCatch(f.Id, cm, IsTrophy(item));
            try
            {
                int grade = GradeForItem(item);
                FishAchievements.OnFishCaught(f, grade, cm);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] achievement catch hook failed: " + e.Message);
            }
        }

        private static GameItem CreateFish(FishRecord f)
        {
            EnsureSpritePPU();

            // Vanilla placeholder atlas/sprite first (constructor requires a valid sprite).
            GameItemElement item = new GameItemElement(f.Id, "Items/itematlas", "unknown");
            item.SetName(Loc.FishName(f));

            // Swap to the mod texture and force the exact DREDGE cell shape. DREDGE and
            // PS both use top-down rows (y=0 at the top), so the generated mask is direct.
            item.SetSpriteAndShapeFromMod(ModId, f.Sprite);

            GridShapeBuilder shape = new GridShapeBuilder(f.W, f.H);
            shape.SetData(f.Mask, f.W);
            item.SetShape(shape);
            try { item.ValidatePartialSprite(); } catch { }

            // Make the whole W×H footprint (including transparent padding between
            // fins) raycastable, so hovering any occupied cell shows the tooltip.
            try { item.background.image.alphaHitTestMinimumThreshold = 0f; }
            catch { /* texture not readable: leave the vanilla threshold */ }

            // Live aquaculture fish: InitFishItem wires hunger/health/age/sex, the
            // nightly tank/suffocation logic, feeding/growth and butcher meat drops.
            RegisterSpecies(f);
            FishSpecies species;
            if (FishSpecies.All.TryGetValue(SpeciesId(f), out species))
            {
                AquacultureHelper.InitFishItem(item, species);

                // 与原版 AquacultureItems.Fish() 一致：活体鱼拖拽/放下使用
                // meaty_drag / meaty_drop（原版鱼移动音效），而不是通用 move_item_default。
                AudioHelper.InitMeaty(item);
                // 读档后重新应用，避免旧存档里序列化的通用音效覆盖。
                item.onLoaded = (Action<GameItem>)Delegate.Combine(
                    item.onLoaded,
                    (Action<GameItem>)(loaded =>
                    {
                        try { AudioHelper.InitMeaty(loaded); } catch { }
                    }));

                // 体重/年龄/价格在“钓起/孵化”时由 FinalizeCatch 按当次随机结果写入；
                // 工厂本身不掷骰，避免读档重建时覆盖已序列化的体重与售价。
            }

            // Our rarity/length/activity/grid block is appended AFTER the vanilla
            // aquaculture lines (age/weight/meat/diet/growth/health/hunger/water/next
            // stage); the exact DREDGE description is merged into shortDescription as
            // normal white text instead of flavorText (which vanilla renders gray italic).
            item.shortDescription = BuildFishInfo(f, item);
            item.flavorText = "";

            item.unitValue = f.Value;
            item.EnableTag("DREDGE_FISH_TAG");
            // Player loot must carry IS_OWNED_TAG, otherwise the inventory treats it
            // as unowned: activate/sell gates (IsItemOwned / IsItemEffectivelyOwned) fail.
            item.EnableTag("IS_OWNED_TAG");

            // v3.11.43：读档后按当前体重 / 体长 / 年龄 / 品级静默重算一次售价。
            // 旧存档里的历史低价鱼（例如玩家反馈的畸变 80）在这里自动迁移到新价值方案。
            item.onLoaded = (Action<GameItem>)Delegate.Combine(
                item.onLoaded,
                (Action<GameItem>)(loaded =>
                {
                    try { DredgeFishingMod.RefreshFishPrice(loaded); } catch { }
                }));
            return item;
        }

        // v3.11.45：鱼卵不再是「双击即孵化」的消耗品——按原版水产养殖的做法做成
        // 只能放进养殖水箱里慢慢养的水生物品：卵生鱼是鱼卵（FISH_ROE_TAG，过夜在
        // 水箱里孵化成鱼苗），胎生鱼没有卵期，_roe 物品本身就是幼体/鱼苗。
        private static GameItem CreateRoe(RoeInfo info)
        {
            EnsureSpritePPU();

            GameItemElement item = new GameItemElement(info.RoeId, "Items/itematlas", "unknown");
            FishRecord baseRec = FindFishRecord(info.BaseFishId);
            if (baseRec != null) RegisterSpecies(baseRec);

            // 鱼卵与胎生幼体均为 1×1 单格。
            item.SetSpriteAndShapeFromMod(ModId, info.RoeId);
            GridShapeBuilder roeShape = new GridShapeBuilder(1, 1);
            roeShape.SetData("1", 1);
            item.SetShape(roeShape);
            try { item.ValidatePartialSprite(); } catch { }
            try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

            item.unitValue = info.Value;
            item.EnableTag("DREDGE_ROE_TAG");
            item.EnableTag("IS_OWNED_TAG");

            // 原版鱼卵是 FOOD（60 kcal），但没有任何点击使用回调，所以不能双击孵化/食用。
            // 这里严格照搬原版的初始化顺序：FOOD → InitFoodItem → unitValue → InitRoeItem/InitFryItem → 拖拽音。
            // 胎生鱼的 _roe 物品在原版里对应的是「鱼苗」而不是鱼卵（原版 Fry 不是 FOOD），不加 FOOD。
            if (!info.IsFry)
            {
                item.SetGameItemType("FOOD");
                FoodItemHelper.InitFoodItem(item, 60, false);
            }

            FishSpecies species = null;
            if (baseRec != null) FishSpecies.All.TryGetValue(SpeciesId(baseRec), out species);
            if (species != null)
            {
                if (info.IsFry) AquacultureHelper.InitFryItem(item, species);
                else AquacultureHelper.InitRoeItem(item, species);
            }
            AudioHelper.InitProduce(item);

            // 名称/说明按当前语言现算，并覆盖原版占位名（原版 GetRoeName/GetFryName 是英文拼接）。
            item.SetName(baseRec != null ? Loc.RoeName(baseRec, info.IsFry, false) : info.RoeName);
            item.shortDescription = Loc.T(info.IsFry ? "roe.desc" : "roe.unfert.desc");
            item.flavorText = "";

            // 明确置空：不提供任何「使用/激活」入口（旧版的双击孵化已彻底移除）。
            item.canActivateSlotItemFunc = null;
            item.mayActivateSlotItemFunc = null;
            item.onActivateSlotItemFunc = null;

            item.onLoaded = (Action<GameItem>)Delegate.Combine(
                item.onLoaded,
                (Action<GameItem>)(loaded =>
                {
                    try { AudioHelper.InitProduce(loaded); } catch { }
                    // 旧存档里的旧卵可能还没打过原版养殖标签：读档时补齐（并去掉旧的双击回调）。
                    try { MigrateLegacyRoe(loaded); } catch { }
                    // v3.11.44：读档后按 tag 重刷受精/未受精的名称、说明与贴图（旧存档的旧卵无 tag → 未受精）。
                    try { RefreshRoeVariant(loaded); } catch { }
                }));

            return item;
        }

        // v3.11.45：卵生鱼的鱼苗物品（1×1，幼年形态贴图 <fishId>_fry）。
        private static GameItem CreateFry(RoeInfo info)
        {
            EnsureSpritePPU();

            string fryId = info.BaseFishId + "_fry";
            GameItemElement item = new GameItemElement(fryId, "Items/itematlas", "unknown");
            FishRecord baseRec = FindFishRecord(info.BaseFishId);
            if (baseRec != null) RegisterSpecies(baseRec);

            item.SetSpriteAndShapeFromMod(ModId, fryId);
            GridShapeBuilder shape = new GridShapeBuilder(1, 1);
            shape.SetData("1", 1);
            item.SetShape(shape);
            try { item.ValidatePartialSprite(); } catch { }
            try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

            FishSpecies species = null;
            if (baseRec != null) FishSpecies.All.TryGetValue(SpeciesId(baseRec), out species);
            if (species != null)
            {
                // 原版鱼苗：FISH_GROUP_TAG + FISH_FRY_TAG，离开水过一个周期会死；鱼苗期只在养殖水箱里成长。
                AquacultureHelper.InitFryItem(item, species);
            }
            AudioHelper.InitProduce(item);

            item.unitValue = 0L;
            item.EnableTag("DREDGE_ROE_TAG");
            item.EnableTag("DREDGE_FRY_TAG");
            item.EnableTag("IS_OWNED_TAG");
            item.SetName(baseRec != null ? Loc.T("roe.name.fryling", Loc.FishName(baseRec)) : info.RoeName);
            item.shortDescription = Loc.T("roe.fry.desc");
            item.flavorText = "";
            item.canActivateSlotItemFunc = null;
            item.mayActivateSlotItemFunc = null;
            item.onActivateSlotItemFunc = null;

            item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded,
                (Action<GameItem>)(loaded =>
                {
                    try { AudioHelper.InitProduce(loaded); } catch { }
                    try { RefreshFryState(loaded); } catch { }
                }));

            return item;
        }

        /// <summary>读档后的鱼苗：保证处于幼年形态（贴图/占格/名称一致）。</summary>
        private static void RefreshFryState(GameItem item)
        {
            if (item == null) return;
            string id = item.identifier;
            if (string.IsNullOrEmpty(id) || !id.EndsWith("_fry")) return;
            try
            {
                string want = id;
                if (item.spritePath != want)
                {
                    item.SetSpriteAndShapeFromMod(ModId, want);
                    GridShapeBuilder shape = new GridShapeBuilder(1, 1);
                    shape.SetData("1", 1);
                    item.SetShape(shape);
                }
                FishRecord rec = FindFishRecord(id.Substring(0, id.Length - 4));
                if (rec != null) item.SetName(Loc.T("roe.name.fryling", Loc.FishName(rec)));
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] refresh fry: " + e.Message); }
        }

        /// <summary>旧存档里 v3.11.45 之前的鱼卵没有原版养殖标签 → 读档时补成「放进水箱才孵化」的形态。</summary>
        private static void MigrateLegacyRoe(GameItem item)
        {
            if (item == null) return;
            RoeInfo info = FindRoeInfo(item.identifier);
            if (info == null) return;
            // 旧版的双击孵化入口一律移除（无论标签是否齐全）。
            item.canActivateSlotItemFunc = null;
            item.mayActivateSlotItemFunc = null;
            item.onActivateSlotItemFunc = null;

            FishRecord baseRec = FindFishRecord(info.BaseFishId);
            if (baseRec == null) return;
            FishSpecies species;
            if (!FishSpecies.All.TryGetValue(SpeciesId(baseRec), out species) || species == null) return;

            if (info.IsFry)
            {
                if (!item.IsTag("FISH_GROUP_TAG") || !item.IsTag("FISH_FRY_TAG"))
                {
                    // 胎生幼体：补成原版鱼苗（InitFryItem 会重挂「离开水会死」的周期回调）。
                    AquacultureHelper.InitFryItem(item, species);
                }
            }
            else if (!item.IsTag("FISH_GROUP_TAG") || !item.IsTag("FISH_ROE_TAG") || !item.IsTag("FISH_AGE_TAG"))
            {
                AquacultureHelper.InitRoeItem(item, species);
            }
        }

        // ---------- v3.11.44 鱼卵：未受精 / 受精 变体 ----------

        public static RoeInfo FindRoeInfo(string roeId)
        {
            if (string.IsNullOrEmpty(roeId)) return null;
            RoeInfo info;
            return _roeByRoeId.TryGetValue(roeId, out info) ? info : null;
        }

        public static bool IsRoeFertilized(GameItem roe)
        {
            if (roe == null) return false;
            try { return roe.IsTag(RoeFertilizedTag); } catch { return false; }
        }

        /// <summary>读档 / 生成后的回调：按 tag 重刷鱼卵变体（旧存档里没有 tag 的旧卵 → 未受精）。</summary>
        private static void RefreshRoeVariant(GameItem item)
        {
            if (item == null) return;
            RoeInfo info = FindRoeInfo(item.identifier);
            if (info == null) return;
            ApplyRoeVariant(item, info, IsRoeFertilized(item));
        }

        /// <summary>
        /// 把一枚本模组鱼卵切到「受精 / 未受精」外观与文案（胎生幼体没有受精变体，原样返回）。
        /// 受精卵：名称「XX受精鱼卵」、暖金孕育光环贴图 <RoeId>_fert、说明标注孵化畸变概率更高；
        /// 仍然保留 FOOD 与点击使用孵化（不套用原版 FISH_FERTILIZED_TAG 的禁拖拽/去 FOOD 逻辑）。
        /// </summary>
        public static void ApplyRoeVariant(GameItem item, RoeInfo info, bool fertilized)
        {
            if (item == null || info == null) return;
            bool eff = fertilized && !info.IsFry;
            FishRecord baseRec = FindFishRecord(info.BaseFishId);
            try
            {
                item.SetName(baseRec != null ? Loc.RoeName(baseRec, info.IsFry, eff) : info.RoeName);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] roe variant name: " + e.Message); }
            try
            {
                if (eff) item.EnableTag(RoeFertilizedTag);
                else if (item.IsTag(RoeFertilizedTag)) item.DisableTag(RoeFertilizedTag);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] roe variant tag: " + e.Message); }
            try
            {
                item.shortDescription = Loc.T(info.IsFry ? "roe.desc" : (eff ? "roe.fert.desc" : "roe.unfert.desc"));
                item.flavorText = "";
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] roe variant desc: " + e.Message); }
            if (info.IsFry) return;
            try
            {
                string want = eff ? info.RoeId + "_fert" : info.RoeId;
                if (item.spritePath != want)
                {
                    item.SetSpriteAndShapeFromMod(ModId, want);
                    // SetSpriteAndShapeFromMod 会按贴图透明像素重算占格，这里强制回 1×1 单格。
                    GridShapeBuilder roeShape = new GridShapeBuilder(1, 1);
                    roeShape.SetData("1", 1);
                    item.SetShape(roeShape);
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] roe variant sprite: " + e.Message); }
        }

        /// <summary>新获得的鱼卵：以 50% 概率掷定为受精卵（胎生幼体不参与）。返回是否受精。</summary>
        private static bool RollRoeFertilized(GameItem roe)
        {
            try
            {
                RoeInfo info = FindRoeInfo(roe != null ? roe.identifier : null);
                if (info == null || info.IsFry) return false;
                if (UnityEngine.Random.value >= RoeFertilizedChance) return false;
                ApplyRoeVariant(roe, info, true);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] roll fertilized roe: " + e.Message);
                return false;
            }
        }

        /// <summary>v3.18.0 生命之潮：无条件把鱼卵切成受精卵外观（胎生幼体保持原样）。</summary>
        private static void ForceFertilizeRoe(GameItem roe)
        {
            try
            {
                RoeInfo info = FindRoeInfo(roe != null ? roe.identifier : null);
                if (info == null || info.IsFry) return;
                ApplyRoeVariant(roe, info, true);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] force fertilized roe: " + e.Message);
            }
        }

        // ---------- hatching ----------

        // ---------- v3.11.45 原版水产养殖：鱼卵 → 鱼苗 → 成鱼（替代旧的双击孵化）----------

        /// <summary>
        /// 养殖水箱过夜时对「本模组鱼卵」的一晚推进（由 DredgeRoeAgePatch 接管原版 AgeOne 的鱼卵分支）。
        /// 每过一晚鱼卵年龄 +1；达到 stageStartDays[1]（2 晚）后孵出 1 尾鱼苗 <fishId>_fry 放进同一个水箱里。
        /// </summary>
        public static void AgeDredgeRoe(GameItem roe, FishSpecies species, GameGridInventory tankGrid)
        {
            if (roe == null || species == null || tankGrid == null) return;
            RoeInfo info = FindRoeInfo(roe.identifier);
            if (info == null || info.IsFry) return;

            // v3.11.50：未受精鱼卵与同种喂饱雄鱼同缸时，受精改到「当晚喂食结束之后」统一结算
            // （TechTankAquaculture.FertilizeSurvivingRoeAfterFeeding）。这样若缸内同时有缺食的肉食鱼，
            // 鱼卵可能先被吃掉；幸存下来的才会受精。只有当晚就要孵化的最后一步，才在此处补受精标记，
            // 避免“雄鱼在孵化当晚才放进缸”的鱼卵孵出未受精鱼苗。

            int roeAge = 0;
            try { roeAge = roe.GetTagReadonly("FISH_AGE_TAG").GetInt() + 1; } catch { roeAge = 1; }
            roe.ModifyTag("FISH_AGE_TAG", state => { state.Enable().SetInt(roeAge); });
            int hatchDays = (species.stageStartDays != null && species.stageStartDays.Length > 1)
                ? species.stageStartDays[1] : 2;
            if (roeAge < hatchDays) return;

            if (!IsRoeFertilized(roe) && TechTankAquaculture.HasFedAdultMale(tankGrid, species))
            {
                try { ApplyRoeVariant(roe, info, true); } catch { }
            }

            bool fertilized = IsRoeFertilized(roe);
            int count = 1;
            try { count = Mathf.Max(1, roe.GetTagReadonly("FISH_GROUP_COUNT_TAG").GetInt()); } catch { count = 1; }
            // v3.22.0：打了畸变药剂的卵 → 把药剂等级带到鱼苗上，长大时 100% 替换成对应畸变体。
            int mutagenLv = DredgeMutagen.MutagenLevelOf(roe);

            roe.Destroy();
            GameItem fry = ItemSpawner.Spawn(info.BaseFishId + "_fry");
            if (fry == null) return;
            fry.ModifyTag("FISH_GROUP_COUNT_TAG", state => { state.Enable().SetInt(count); });
            fry.ModifyTag("FISH_HUNGER_TAG", state => { state.Enable().SetFloat(Mathf.Min(species.maxHunger, 300f)); });
            if (fertilized) { try { fry.EnableTag(RoeFertilizedTag); } catch { } }
            if (mutagenLv > 0)
            {
                try { fry.ModifyTag(DredgeMutagen.MutagenFryTag, state => { state.Enable().SetInt(Mathf.Clamp(mutagenLv, 1, DredgeMutagen.MaxMutLevel)); }); } catch { }
            }
            try { GraphUtils.TryAcceptAllOrDestroy(tankGrid, fry, "dredge roe hatch"); } catch { }
        }

        /// <summary>
        /// 鱼苗在养殖水箱里长成成鱼后（原版 GrowFry 之后）：给新生成的成鱼写入
        /// v3.11.43 的品级/体型/体重/体长/售价体系；鱼卵受精过则按原规则掷一次畸变
        /// （受精 ×1.5，海妖螺号 +2%），命中就把刚生成的成鱼换成对应的畸变鱼。
        /// </summary>
        public static void FinalizeHatchedAdult(GameItem adult, bool fertilized, GameGridInventory tankGrid)
        {
            if (adult == null) return;
            try
            {
                if (adult.IsTag(GradeTag) || adult.IsTag("DREDGE_CM_TAG")) return; // 已经初始化过
            }
            catch { return; }
            FishRecord rec = FindFishRecord(adult.identifier);
            if (rec == null) return;
            FishSpecies sp;
            FishSpecies.All.TryGetValue(SpeciesId(rec), out sp);

            bool replaced = false;
            try
            {
                if (!rec.Aberration)
                {
                    RoeInfo info = FindRoeInfo(rec.Id + "_roe");
                    if (info != null && info.AberrationIds != null && info.AberrationIds.Count > 0)
                    {
                        float abChance = Config.aberrationHatchChance;
                        if (fertilized) abChance *= RoeFertilizedAberrationMul;
                        if (TideRoomState.IsActive("conch")) abChance = Mathf.Clamp01(abChance + 0.02f);
                        abChance = Mathf.Clamp01(abChance);
                        // v3.18.0 深渊胎动祝福：若本次没自然命中，强制把第一尾养成的鱼苗变成畸变体并消耗 1 次。
                        float abRoll = UnityEngine.Random.value;
                        bool forcedAb = abRoll >= abChance && AltarSystem.HasBlessing(AltarSystem.BlessAbyssalEgg);
                        if (abRoll < abChance || forcedAb)
                        {
                            string abId = info.AberrationIds[UnityEngine.Random.Range(0, info.AberrationIds.Count)];
                            GameItem ab = ItemSpawner.Spawn(abId);
                            FishRecord abRec = FishData.All.FirstOrDefault(x => x.Id == abId);
                            if (ab != null && abRec != null)
                            {
                                // 把刚生成的普通成鱼替换成畸变鱼（仍放回同一口养殖水箱）。
                                try { adult.Destroy(); } catch { }
                                FishSpecies abSp;
                                FishSpecies.All.TryGetValue(SpeciesId(abRec), out abSp);
                                FinalizeCatch(ab, abRec, abSp, 0.5f, false, false, false);
                                GraphUtils.TryAcceptAllOrDestroy(tankGrid, ab, "dredge fry ab");
                                replaced = true;
                                if (forcedAb) AltarSystem.ConsumeOne(AltarSystem.BlessAbyssalEgg);
                            }
                        }
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] hatched aberration: " + e.Message); }

            if (replaced) return;
            if (sp == null) return;
            // 用 v3.11.43 的价值方案给养大的成鱼定品级、体长、体重与售价（fromCatch=false：不享受钓获类加成）。
            FinalizeCatch(adult, rec, sp, 0.5f, false, false, false);
        }

        // ---------- config ----------

        internal static string ResolveModFolder()
        {
            try
            {
                LoadedMod loaded = ModLoader.Mods.Find(m =>
                    m.Manifest != null && m.Manifest.ID == ModId);
                if (loaded != null && !string.IsNullOrEmpty(loaded.FolderPath))
                {
                    return loaded.FolderPath;
                }
            }
            catch { }

            return "";
        }

        // v3.9.2：只读 DLL 内嵌资源，不再访问散装 Textures/。
        // 这样整个模组不引用任何 System.IO 文件接口，ModScanner 不会检测出 files 能力，
        // 玩家在模组列表点启用时不会再弹出「读取和写入电脑上的任何文件」的警告。
        // subPath 相对 Textures/，用 '/' 分隔，例如 "UI/tank_bg.png"、"Scene/scene_coral.png"。
        private static byte[] LoadAssetBytes(string subPath)
        {
            try
            {
                return EmbeddedAssets.LoadBytes("Textures/" + subPath);
            }
            catch { return null; }
        }

        // 读取随 Mod 分发的 UI 贴图（Textures/UI/<fileName>），供钓鱼小游戏等运行时界面使用。
        // v3.29.1 修复：贴图必须按「文件名 + 九宫格边框」缓存复用。
        // 旧实现每次调用都 new Texture2D/Sprite 且从不销毁——标本室一页 36 个鱼缸会新建 140+ 张贴图，
        // 翻页/换鱼/重开房间会不断泄漏显存（也可能把旧贴图读成假 null），所以这里做静态缓存。
        private static readonly Dictionary<string, Sprite> _uiSpriteCache =
            new Dictionary<string, Sprite>(StringComparer.Ordinal);

        private static string UiSpriteCacheKey(string fileName, Vector4? border)
        {
            if (!border.HasValue) return fileName + "|0";
            Vector4 b = border.Value;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            return fileName + "|" + b.x.ToString("R", inv) + "," + b.y.ToString("R", inv) + ","
                + b.z.ToString("R", inv) + "," + b.w.ToString("R", inv);
        }

        public static Sprite LoadUiSprite(string fileName)
        {
            return LoadUiSprite(fileName, null);
        }

        // 带九宫格边框（left, bottom, right, top）的加载重载；border 非空时用于 Sliced 拉伸，避免边缘被压扁。
        public static Sprite LoadUiSprite(string fileName, Vector4? border)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string key = UiSpriteCacheKey(fileName, border);
            Sprite cached;
            if (_uiSpriteCache.TryGetValue(key, out cached) && cached != null && cached.texture != null) return cached;
            try
            {
                byte[] bytes = LoadAssetBytes("UI/" + fileName);
                if (bytes == null) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, false)) { UnityEngine.Object.Destroy(tex); return null; }
                tex.name = "dredge_ui_" + fileName;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                Vector4 b = border ?? Vector4.zero;
                Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, b, false);
                sp.name = "ui_" + fileName;
                _uiSpriteCache[key] = sp;
                return sp;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] LoadUiSprite failed for " + fileName + ": " + e.Message);
                return null;
            }
        }

        // 读取随 Mod 分发的 UI 原始贴图（Textures/UI/<fileName>）为 Texture2D，供 RawImage 平铺滚动（uvRect）使用。
        // v3.29.1 修复：同样按「文件名 + 平铺模式」缓存，避免每次打开房间/重建鱼箱都泄漏一张原始贴图。
        private static readonly Dictionary<string, Texture2D> _uiTextureCache =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        public static Texture2D LoadUiTexture(string fileName, bool repeat)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string key = fileName + "|" + (repeat ? "r" : "c");
            Texture2D cached;
            if (_uiTextureCache.TryGetValue(key, out cached) && cached != null) return cached;
            try
            {
                byte[] bytes = LoadAssetBytes("UI/" + fileName);
                if (bytes == null) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, false)) { UnityEngine.Object.Destroy(tex); return null; }
                tex.name = "dredge_ui_tex_" + fileName;
                tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                _uiTextureCache[key] = tex;
                return tex;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] LoadUiTexture failed for " + fileName + ": " + e.Message);
                return null;
            }
        }

        // 潮汐收藏室中央生态鱼缸专用：优先读取 TankFish/ 下已拉直的游动贴图（L 形鱼→直身），
        // 其余鱼读取 Items/ 原图并在运行时裁掉透明留白，保证鱼缸里每条鱼按真实体型比例显示、摆尾更自然。
        private static readonly Dictionary<string, Sprite> _tankFishSpriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        public static Sprite LoadTankFishSprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            Sprite cached;
            if (_tankFishSpriteCache.TryGetValue(key, out cached) && cached != null) return cached;
            try
            {
                byte[] bytes = LoadAssetBytes("TankFish/" + key + ".png");
                bool preTight = bytes != null;
                if (bytes == null) bytes = LoadAssetBytes("Items/" + key + ".png");
                if (bytes == null) return null;

                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, false)) { UnityEngine.Object.Destroy(tex); return null; }

                if (!preTight)
                {
                    Color32[] px = tex.GetPixels32();
                    int w = tex.width, h = tex.height;
                    int minX = w, maxX = -1, minY = h, maxY = -1;
                    for (int y = 0; y < h; y++)
                    {
                        int row = y * w;
                        for (int x = 0; x < w; x++)
                        {
                            if (px[row + x].a <= 10) continue;
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                    if (maxX >= minX && maxY >= minY)
                    {
                        int cw = maxX - minX + 1;
                        int ch = maxY - minY + 1;
                        Color32[] outPx = new Color32[cw * ch];
                        for (int y = 0; y < ch; y++)
                            Array.Copy(px, (minY + y) * w + minX, outPx, y * cw, cw);
                        Texture2D crop = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
                        crop.SetPixels32(outPx);
                        crop.Apply(false, false);
                        UnityEngine.Object.Destroy(tex);
                        tex = crop;
                    }
                }

                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                sp.name = "tank_" + key;
                _tankFishSpriteCache[key] = sp;
                return sp;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] LoadTankFishSprite failed (" + key + "): " + e.Message);
                return null;
            }
        }

        // 读取随 Mod 分发的缸底内景贴图（Textures/Scene/<fileName>，192×256 RGBA 分层贴图）。
        // 像素画用点采样（Point）+ Clamp，保证像素边缘锐利、不出现相邻像素渗色。
        public static Texture2D LoadSceneTexture(string fileName)
        {
            try
            {
                byte[] bytes = LoadAssetBytes("Scene/" + fileName);
                if (bytes == null) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, false)) return null;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Point;
                return tex;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] LoadSceneTexture failed for " + fileName + ": " + e.Message);
                return null;
            }
        }

        // v2.7 钓获展示特效贴图（Textures/Showcase/<fileName>，透明底 RGBA PNG，bilinear + Clamp）。
        // 高分辨率预渲染贴图，中心 pivot、100 PPU，可直接作为 UGUI Image 的 Sprite 使用，仅做旋转/缩放/位移/染色动画。
        public static Sprite LoadShowcaseSprite(string fileName)
        {
            try
            {
                byte[] bytes = LoadAssetBytes("Showcase/" + fileName);
                if (bytes == null) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (!ImageConversion.LoadImage(tex, bytes, false)) return null;
                tex.name = "Showcase_" + fileName;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                tex.hideFlags = HideFlags.HideAndDontSave;
                Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.zero, false);
                sp.hideFlags = HideFlags.HideAndDontSave;
                return sp;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] LoadShowcaseSprite failed for " + fileName + ": " + e.Message);
                return null;
            }
        }

        // Migrate the old shipped default, retain other deliberate custom chances.
        internal static float NormalizeChestChance(float chance)
        {
            return (!float.IsFinite(chance) || chance <= 0f || chance > 1f || chance == 0.06f || chance == 0.03f)
                ? FishingConfig.DefaultChestChance : chance;
        }

        private static FishingConfig LoadConfig()
        {
            FishingConfig cfg = new FishingConfig();
            try
            {
                // 只从游戏 ModData 读取配置（persistentDataPath/ModData/dredge_fishing/fishing_config.json），
            // 由游戏 ModHelper 负责文件 IO，模组自身不引用 System.IO，因此无需 files 能力。
                string text = ModHelper.ReadModDataFileText(ModId, "fishing_config.json");
                if (!string.IsNullOrEmpty(text))
                {
                    FishingConfig loaded = JsonUtility.FromJson<FishingConfig>(text);
                    if (loaded != null) cfg = loaded;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] config load failed, using defaults: " + e.Message);
            }

            if (cfg.roeChance <= 0f || cfg.roeChance > 1f) cfg.roeChance = 0.20f;
            if (cfg.aberrationHatchChance < 0f || cfg.aberrationHatchChance > 1f)
                cfg.aberrationHatchChance = 0.05f;
            if (cfg.valueMultiplier <= 0f) cfg.valueMultiplier = 1f;
            if (cfg.weightMultiplier <= 0f) cfg.weightMultiplier = 1f;
            if (cfg.roeValueRatio <= 0f) cfg.roeValueRatio = 0.25f;
            cfg.toolBonusPerLevel = FishingTools.NormalizeToolBonus(cfg.toolBonusPerLevel);
            // 旧版 fishing_config.json 没有这两个字段：JsonUtility 反序列化后会是 0，
            // 因此 0 也视为「未配置 → 用默认掉率」，而不是「不掉宝箱」。
            cfg.chestChance = NormalizeChestChance(cfg.chestChance);
            if (cfg.chestKeyChance <= 0f || cfg.chestKeyChance > 1f) cfg.chestKeyChance = 0.05f;
            // 同理：旧配置没有 vanillaJunkChance，缺省 0 视为「未配置 → 用默认的 3%」。
            if (cfg.vanillaJunkChance <= 0f || cfg.vanillaJunkChance > 1f) cfg.vanillaJunkChance = 0.03f;
            // 同理：旧配置没有 seaweedChance，缺省 0 视为「未配置 → 用默认的 8%」。
            if (cfg.seaweedChance <= 0f || cfg.seaweedChance > 1f) cfg.seaweedChance = 0.08f;
            // 同理：旧配置没有 treasureChance，缺省 0 视为「未配置 → 用默认的 0.5%」。
            if (cfg.treasureChance <= 0f || cfg.treasureChance > 1f) cfg.treasureChance = 0.005f;
            if (cfg.chestRelicChanceRatio <= 0f || cfg.chestRelicChanceRatio > 1f)
                cfg.chestRelicChanceRatio = 0.8f;

            return cfg;
        }

        // 全局倍率只应用一次：若 mod 在同一进程内重复 Init/热重载，避免 FishData 的面板价被反复叠乘。
        private static bool _configApplied;

        private static void ApplyConfig(FishingConfig cfg)
        {
            if (_configApplied) return;
            _configApplied = true;

            foreach (FishRecord f in FishData.All)
            {
                f.Value = (long)Math.Round(f.Value * cfg.valueMultiplier);
                f.Weight = Math.Max(1, (int)Math.Round(f.Weight * cfg.weightMultiplier));

                if (cfg.fishOverrides != null)
                {
                    foreach (FishOverride o in cfg.fishOverrides)
                    {
                        if (o == null || o.id != f.Id) continue;
                        if (o.value > 0) f.Value = o.value;
                        if (o.weight > 0) f.Weight = o.weight;
                    }
                }
            }
        }

        // ---------- 银河钓场 · 原版杂物（垃圾 / 金属零件等，v3.1） ----------

        // 可被银河钓场钩上来的原版杂物（id）与抽取权重。
        // 垃圾 / 废金属 / 玻璃碎片 / 空啤酒瓶 / 金属螺丝 / 普通电子零件。
        private static readonly string[] VanillaJunkIds =
        {
            "junk", "scrap_metal", "glass_shard", "empty_beer_bottle", "nuts_metal", "common_electronic"
        };
        private static readonly int[] VanillaJunkWeights = { 4, 3, 2, 2, 2, 1 };

        public static bool IsVanillaJunkId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            for (int i = 0; i < VanillaJunkIds.Length; i++)
                if (VanillaJunkIds[i] == id) return true;
            return false;
        }

        private static string PickVanillaJunk()
        {
            int total = 0;
            for (int i = 0; i < VanillaJunkWeights.Length; i++) total += VanillaJunkWeights[i];
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < VanillaJunkIds.Length; i++)
            {
                roll -= VanillaJunkWeights[i];
                if (roll < 0) return VanillaJunkIds[i];
            }
            return VanillaJunkIds[0];
        }

        // 展示界面「掉落概率」胶囊用：抛竿最终拿到原版杂物的百分比。
        // （要先过 宝箱 / 金钥 两次判定再掷 vanillaJunkChance：默认 3% × 0.94 × 0.95 ≈ 2.7%）
        public static int VanillaJunkChancePercent
        {
            get
            {
                float c = Config != null ? Config.vanillaJunkChance : 0.03f;
                float chest = Config != null ? Mathf.Clamp01(Config.chestChance) : 0f;
                float key = Config != null ? Mathf.Clamp01(Config.chestKeyChance) : 0f;
                return Mathf.Max(1, Mathf.RoundToInt(c * (1f - chest) * (1f - key) * 100f));
            }
        }

        // ---------- fishing roll ----------

        // quality: 小游戏命中精度 0~1（直接出鱼时传 0.5）。
        // rodLevel/basketLevel: 玩家当前鱼竿/鱼篓等级，决定大体型与稀有/畸变加成。
        // 一次钓获的“掷骰计划”：在打开小游戏前确定鱼种/鱼卵/体型/稀有，
        // 这样小游戏中央可以显示即将钓起的那条鱼的剪影（与原版 hintImage 一致），
        // 成功后再用同一份计划生成物品并按小游戏表现结算体重/价格。
        public class CatchPlan
        {
            public bool Trophy;
            public bool IsEgg;
            public string EggId;
            public FishRecord Fish;
            public bool Large;
            public bool Lucky;
            // 海底宝箱 / 深海金钥（v3.0）
            public bool IsChest;
            public string ChestKind;
            public bool IsKey;
            // 原版杂物：垃圾 / 金属零件等（v3.1）
            public bool IsJunk;
            public string JunkId;
            // 特殊藏品（v3.6）
            public bool IsTreasure;
            public string TreasureKind;
            // v3.11.0：石祭坛 / 祝福消耗标记
            public bool IsAltar;
            // v3.11.51：草料海草（2×2 / 1×2）
            public bool IsSeaweed;
            public string SeaweedId;
            public bool UseBigBlessing;
            public bool UseGradeBlessing;
            public bool UseLuckyBlessing;
            public bool UseTideBlessing;
            // v3.18.0 新祭坛祝福
            public bool ForceFertilizedEgg;
            public bool UsePureWaterBlessing;
            public bool UseChestBlessing;
            public bool UseLifeEggBlessing;
            public bool UseStarBlessing;
            public bool UseGambleBlessing;
            public bool UseGoldScaleBlessing;
            public bool UseTwinTailBlessing;
            // v3.21.0 新祭坛祝福（海克斯三选一）
            public bool UseDualHookBlessing;
            public bool UseAdvantageBlessing;
            public bool UseLootBoostBlessing;
            public bool UseMaxSizeBlessing;
            public bool UseSacrificeEcho; // 仅用于标记（实际在祭坛献祭时消耗）
            public bool UseUnseenBlessing;
            public bool UseAberrantMirrorBlessing;
            public bool UseGoldenTouchBlessing;
            public bool UseGrowthBlessing; // 仅用于标记（实际在科技鱼箱手喂时消耗）
            public bool UseLuckyStrikeBlessing;
            public bool UseRareTideBlessing;
        }

        internal static bool IsSeaChestCastEligible()
        {
            if (AltarSystem.HasBlessing(AltarSystem.BlessChestNext)) return true;
            return !AltarSystem.HasBlessing(AltarSystem.BlessLifeEgg)
                && !AltarSystem.HasBlessing(AltarSystem.BlessPureWater)
                && !AltarSystem.HasBlessing(AltarSystem.BlessRareTide);
        }

        public static CatchPlan RollCatchPlan(int rodLevel, int basketLevel, bool suppressJunk = false)
        {
            return RollCatchPlan(rodLevel, basketLevel, suppressJunk, false);
        }

        internal static CatchPlan RollCatchPlan(int rodLevel, int basketLevel, bool suppressJunk, bool silverPityDue)
        {
            CatchPlan plan = new CatchPlan();
            bool lootBoost = AltarSystem.HasBlessing(AltarSystem.BlessLootBoost);
            plan.UseLootBoostBlessing = lootBoost;
            float lootMul = lootBoost ? 3f : 1f;

            // v3.18.0 祭坛祝福「沉船之约」：下一竿必得海底宝箱（优先于其他一切判定）。
            if (AltarSystem.HasBlessing(AltarSystem.BlessChestNext))
            {
                ChestDef bChest = SeaChests.PickKind(basketLevel);
                if (bChest == null && SeaChests.All != null && SeaChests.All.Length > 0) bChest = SeaChests.All[0];
                bChest = SeaChests.ApplySilverPity(bChest, silverPityDue);
                if (bChest != null)
                {
                    plan.IsChest = true;
                    plan.ChestKind = bChest.Kind;
                    plan.UseChestBlessing = true;
                    return plan;
                }
            }

            // v3.18.0 祭坛祝福「生命之潮」：下一竿必得一枚可受精的鱼卵（优先于净海之约）。
            if (AltarSystem.HasBlessing(AltarSystem.BlessLifeEgg))
            {
                RoeInfo bEgg = PickFertilizableRoe();
                if (bEgg != null)
                {
                    plan.IsEgg = true;
                    plan.EggId = bEgg.RoeId;
                    plan.ForceFertilizedEgg = true;
                    plan.UseLifeEggBlessing = true;
                    return plan;
                }
            }

            // v3.18.0 祭坛祝福「净海之约」：接下来 3 次抛竿直接跳过所有杂物/海草/鱼卵/宝箱/藏品/祭坛判定，必为鱼获。
            // v3.21.0「深海律动」：同样必为鱼获，并保证品级至少稀有。
            bool pureWaterBless = AltarSystem.HasBlessing(AltarSystem.BlessPureWater);
            bool rareTide = AltarSystem.HasBlessing(AltarSystem.BlessRareTide);
            bool pureWater = pureWaterBless || rareTide;

            // 沉船罗盘：宝箱 / 金钥掉率相对 +20%（分别独立判定，与原来一致）。
            float chestMul = TideRoomState.IsActive("compass") ? 1.2f : 1f;
            float chestChance = Config != null ? SeaChests.ChestCastChance(Config.chestChance, rodLevel, basketLevel, chestMul, lootMul) : 0f;
            float keyChance = Config != null ? Mathf.Clamp01(Config.chestKeyChance * chestMul * lootMul) : 0f;

            // 先掷「海底宝箱」与「深海金钥」（都不受卵/鱼池影响）。
            if (!pureWater)
            {
                ChestDef cdef = chestChance > 0f && UnityEngine.Random.value < chestChance ? SeaChests.PickKind(basketLevel) : null;
                cdef = SeaChests.ApplySilverPity(cdef, silverPityDue);
                if (cdef != null)
                {
                    plan.IsChest = true;
                    plan.ChestKind = cdef.Kind;
                    return plan;
                }
            }
            if (!pureWater && keyChance > 0f && UnityEngine.Random.value < keyChance)
            {
                plan.IsKey = true;
                return plan;
            }

            // 极小概率钩到「特殊藏品」（默认 0.5%）：不受卵/鱼池影响，优先于杂物与鱼。
            if (!pureWater && Config != null && Config.treasureChance > 0f &&
                UnityEngine.Random.value < Mathf.Clamp01(Config.treasureChance * lootMul))
            {
                TreasureDef tdef = SpecialTreasures.PickKind();
                if (tdef != null)
                {
                    plan.IsTreasure = true;
                    plan.TreasureKind = tdef.Kind;
                    return plan;
                }
            }

            // 石祭坛（v3.11.0）：仅钓鱼极小概率获得，且同时只持有一座。
            if (!pureWater && !AltarSystem.OwnsAltar() && UnityEngine.Random.value < AltarSystem.AltarDropChance)
            {
                plan.IsAltar = true;
                return plan;
            }

            // v3.11.51：草料海草（默认 8%）：在杂物 / 鱼卵 / 鱼之前抽取，钓上来可喂草食性鱼。
            if (!pureWater && Config != null && Config.seaweedChance > 0f &&
                UnityEngine.Random.value < Mathf.Clamp01(Config.seaweedChance))
            {
                SeaweedDef seaweed = Seaweed.PickDef();
                if (seaweed != null)
                {
                    plan.IsSeaweed = true;
                    plan.SeaweedId = seaweed.Id;
                    return plan;
                }
            }

            // 小概率钩到原版杂物（垃圾 / 金属零件等）：默认 3%，用「普通」品级展示（不吃稀有保底）。
            // 幽灵船钟生效的每日首竿（suppressJunk）必不出杂物；
            // 深空暗涌黑匣：杂物 50% 改判为正常鱼获（直接跳过鱼卵判定）。
            bool forceFish = false;
            if (!pureWater && !suppressJunk && Config != null && Config.vanillaJunkChance > 0f &&
                UnityEngine.Random.value < Config.vanillaJunkChance)
            {
                if (TideRoomState.IsActive("recorder") && UnityEngine.Random.value < 0.5f)
                {
                    forceFish = true;
                }
                else
                {
                    plan.IsJunk = true;
                    plan.JunkId = PickVanillaJunk();
                    return plan;
                }
            }

            // First decide: egg or adult fish.（黑匣改判时直接出正常鱼）
            if (!pureWater && !forceFish && UnityEngine.Random.value < Config.roeChance)
            {
                RoeInfo egg = PickRoeSpecies();
                if (egg != null)
                {
                    plan.IsEgg = true;
                    plan.EggId = egg.RoeId;
                    return plan;
                }
            }

            bool unseenBless = AltarSystem.HasBlessing(AltarSystem.BlessUnseen);
            FishRecord fish = PickFish(unseenBless);
            if (fish == null) return null;

            // 鱼竿：每级 +toolBonusPerLevel% 概率钓到大体型鱼。
            // 潮汐收藏室：深渊明珠 +4%，守夜人的烟斗 +3%（可与鱼竿叠加，最高 100%）。
            float largeChance = FishingTools.FishBonusPercent(rodLevel) / 100f;
            if (TideRoomState.IsActive("pearl")) largeChance += 0.04f;
            if (TideRoomState.IsActive("pipe")) largeChance += 0.03f;
            bool large = largeChance > 0f && UnityEngine.Random.value < Mathf.Clamp01(largeChance);

            // 鱼篓：每级 +toolBonusPerLevel% 概率获得稀有/畸变；守夜人的烟斗再 +3%。
            // 深空潮汐鱼汛 + 祭坛祝福：进一步修正稀有/畸变概率。
            float luckyChance = FishingTools.FishBonusPercent(basketLevel) / 100f;
            if (TideRoomState.IsActive("pipe")) luckyChance += 0.03f;
            luckyChance += TideEvents.LuckyChanceDelta();
            float blessLucky = AltarSystem.LuckyChanceDelta();
            luckyChance += blessLucky;
            bool luckyBlessActive = AltarSystem.HasBlessing(AltarSystem.BlessAberrantUp)
                || AltarSystem.HasBlessing(AltarSystem.BlessAberrantDown);
            luckyChance = Mathf.Clamp01(luckyChance);
            bool lucky = false;
            if (luckyChance > 0f && UnityEngine.Random.value < Mathf.Clamp01(luckyChance))
            {
                List<string> abs;
                if (!fish.Aberration &&
                    _abByBase.TryGetValue(fish.Id, out abs) && abs != null && abs.Count > 0)
                {
                    string abId = abs[UnityEngine.Random.Range(0, abs.Count)];
                    FishRecord ab = FishData.All.FirstOrDefault(x => x.Id == abId);
                    if (ab != null) fish = ab;
                }
                else if (!fish.Aberration)
                {
                    lucky = true;
                }
            }

            plan.Fish = fish;
            plan.Large = large;
            plan.Lucky = lucky;
            // 祭坛祝福：下次必出大体型 / 下次品级 +1 / 稀有畸变率修正（按次消耗）
            if (AltarSystem.HasBlessing(AltarSystem.BlessBigNext))
            {
                plan.Large = true;
                plan.UseBigBlessing = true;
            }
            // v3.18.0 新祝福标记（确认入包后再由 ResolveCatch 统一消耗）：星辉加身优先于海神的赌局；
            // 赌局会直接覆盖品级，因此同时持有升华之触时保留升华之触，留到下一次钓获生效，避免白白浪费。
            plan.UseLuckyBlessing = luckyBlessActive;
            plan.UseStarBlessing = !fish.Aberration && AltarSystem.HasBlessing(AltarSystem.BlessStarGrade);
            plan.UseGambleBlessing = !plan.UseStarBlessing && !fish.Aberration && AltarSystem.HasBlessing(AltarSystem.BlessGamble);
            if (!plan.UseGambleBlessing && !fish.Aberration && AltarSystem.HasBlessing(AltarSystem.BlessGradeUp))
                plan.UseGradeBlessing = true;
            plan.UsePureWaterBlessing = pureWaterBless;
            plan.UseRareTideBlessing = rareTide;
            plan.UseGoldScaleBlessing = AltarSystem.HasBlessing(AltarSystem.BlessGoldScale);
            plan.UseTwinTailBlessing = AltarSystem.HasBlessing(AltarSystem.BlessTwinTail);
            // v3.21.0 海克斯风祝福标记
            plan.UseDualHookBlessing = AltarSystem.HasBlessing(AltarSystem.BlessDualHook);
            plan.UseAdvantageBlessing = !fish.Aberration && AltarSystem.HasBlessing(AltarSystem.BlessAdvantage);
            plan.UseMaxSizeBlessing = AltarSystem.HasBlessing(AltarSystem.BlessMaxSize);
            plan.UseUnseenBlessing = unseenBless;
            plan.UseGoldenTouchBlessing = AltarSystem.HasBlessing(AltarSystem.BlessGoldenTouch);
            plan.UseLuckyStrikeBlessing = AltarSystem.HasBlessing(AltarSystem.BlessLuckyStrike);
            List<string> mirrorAbs;
            plan.UseAberrantMirrorBlessing = !fish.Aberration && AltarSystem.HasBlessing(AltarSystem.BlessAberrantMirror)
                && _abByBase.TryGetValue(fish.Id, out mirrorAbs) && mirrorAbs != null && mirrorAbs.Count > 0;
            return plan;
        }

        public static GameItem CommitCatch(CatchPlan plan, float quality)
        {
            if (plan == null) return null;

            if (plan.IsAltar) return AltarSystem.CreateAltar();

            if (plan.IsChest)
            {
                ChestDef cdef = SeaChests.Find(plan.ChestKind);
                if (cdef == null) cdef = SeaChests.All[0];
                return SeaChests.CreateFilledChest(cdef);
            }
            if (plan.IsKey)
            {
                return ItemSpawner.Spawn(SeaChests.KeyId);
            }
            if (plan.IsTreasure && !string.IsNullOrEmpty(plan.TreasureKind))
            {
                TreasureDef tdef = SpecialTreasures.Find(plan.TreasureKind);
                if (tdef != null) return ItemSpawner.Spawn(tdef.Id);
            }

            if (plan.IsSeaweed && !string.IsNullOrEmpty(plan.SeaweedId))
            {
                return ItemSpawner.Spawn(plan.SeaweedId);
            }

            if (plan.IsJunk && !string.IsNullOrEmpty(plan.JunkId))
            {
                // 原版杂物（垃圾 / 金属零件等）：直接生成原版物品。
                return ItemSpawner.Spawn(plan.JunkId);
            }

            if (plan.IsEgg)
            {
                GameItem roe = ItemSpawner.Spawn(plan.EggId);
                // v3.11.44：钓到的鱼卵 50% 概率是受精卵（胎生幼体除外）。
                // v3.18.0：生命之潮祝福强制为受精卵。
                if (roe != null)
                {
                    if (plan.ForceFertilizedEgg) ForceFertilizeRoe(roe);
                    else RollRoeFertilized(roe);
                }
                return roe;
            }

            if (plan.Fish == null) return null;

            GameItem item = ItemSpawner.Spawn(plan.Fish.Id);
            if (item != null)
            {
                bool tideBless = !plan.Fish.Aberration && TideEvents.IsTideNight()
                    && (AltarSystem.HasBlessing(AltarSystem.BlessTideFine) || AltarSystem.HasBlessing(AltarSystem.BlessTideRare));
                FinalizeFish(item, plan.Fish, quality, plan.Large, plan.Lucky, true,
                    plan.UseStarBlessing, plan.UseGambleBlessing, plan.UseGoldScaleBlessing,
                    -1, plan.UseAdvantageBlessing, plan.UseMaxSizeBlessing,
                    plan.UseGoldenTouchBlessing, plan.UseLuckyStrikeBlessing, plan.UseRareTideBlessing, plan.Trophy);
                // 祝福/鱼汛次数不在生成时立刻扣：延迟到鱼确认进入背包后再由 ResolveCatch 消耗，
                // 避免背包已满、鱼被销毁时白白吃掉一次性的祭坛祝福或鱼汛保底。
                plan.UseTideBlessing = tideBless;
            }
            return item;
        }

        public static GameItem RollCatch(float quality, int rodLevel, int basketLevel, bool suppressJunk = false)
        {
            CatchPlan plan;
            return RollCatch(quality, rodLevel, basketLevel, suppressJunk, out plan);
        }

        public static GameItem RollCatch(float quality, int rodLevel, int basketLevel, bool suppressJunk, out CatchPlan plan)
        {
            plan = RollCatchPlan(rodLevel, basketLevel, suppressJunk);
            return CommitCatch(plan, quality);
        }

        // 直接从 ModLoader 已加载的本 mod 精灵字典取图（工具/肉/鱼通用），找不到返回 null。
        public static Sprite GetModSprite(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            try
            {
                LoadedMod loaded = ModLoader.Mods.Find(m =>
                    m.Manifest != null && m.Manifest.ID == ModId);
                if (loaded?.Sprites != null && loaded.Sprites.TryGetValue(key, out Sprite sp))
                    return sp;
            }
            catch { }
            return null;
        }

        // 按精灵 key 返回本 mod 定义的占格（W/H/Mask）。
        // 原版个别界面会用 (spriteAtlasPath, spritePath) 克隆一个预览物品并让
        // GameItem.BuildShapeFromSprite 从图集算占格；对 mod 精灵它会按整张高清纹理的
        // 像素宽高除以 gridSize 算出 8×12 之类的错误占格，这里给出权威占格供补丁纠正。
        public static bool TryGetCanonicalShape(string spriteKey, out int w, out int h, out string mask)
        {
            w = 1; h = 1; mask = "1";
            if (string.IsNullOrEmpty(spriteKey)) return false;
            var aquarium = DecorativeAquariums.Find(spriteKey);
            if (aquarium != null) { w = h = aquarium.Cells; mask = aquarium.Mask; return true; }
            if (DredgeMaterials.TryGetFootprint(spriteKey, out w, out h, out mask)) return true;
            if (spriteKey == FunctionalFish.TubeSprite || spriteKey == DredgeMutagen.MutagenId)
            {
                h = 2; mask = "11"; return true;
            }
            if (spriteKey == DredgeMutagen.ExtractorId)
            {
                w = h = 3; mask = "111111111"; return true;
            }
            if (spriteKey == DredgeMutagen.EelRoeId || spriteKey == DredgeMutagen.EelRoeId + "_fert") return true;
            if (spriteKey == CodexBook.ItemSprite || spriteKey == GuideGift.Id)
            {
                w = CodexBook.W; h = CodexBook.H; mask = CodexBook.Mask; return true;
            }
            if (spriteKey == SeaChests.KeySprite)
            {
                w = 1; h = 2; mask = "11"; return true;
            }
            if (SeaChests.All != null)
            {
                for (int i = 0; i < SeaChests.All.Length; i++)
                {
                    string s = SeaChests.All[i].Sprite;
                    if (spriteKey == s || spriteKey == s + "_u")
                    {
                        w = SeaChests.W; h = SeaChests.H; mask = SeaChests.Mask; return true;
                    }
                }
            }
            if (spriteKey == ToolData.Rod.Sprite)
            {
                w = ToolData.Rod.W; h = ToolData.Rod.H; mask = ToolData.Rod.Mask; return true;
            }
            if (spriteKey == ToolData.Basket.Sprite)
            {
                w = ToolData.Basket.W; h = ToolData.Basket.H; mask = ToolData.Basket.Mask; return true;
            }
            if (spriteKey == ToolData.Kit.Sprite)
            {
                w = ToolData.Kit.W; h = ToolData.Kit.H; mask = ToolData.Kit.Mask; return true;
            }
            if (FishMeats.All != null)
            {
                for (int i = 0; i < FishMeats.All.Length; i++)
                {
                    MeatDef m = FishMeats.All[i];
                    if (m != null && m.Sprite == spriteKey)
                    {
                        w = m.W; h = m.H; mask = m.Mask; return true;
                    }
                }
            }
            if (FishData.All != null)
            {
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f != null && f.Sprite == spriteKey)
                    {
                        w = f.W; h = f.H; mask = f.Mask; return true;
                    }
                }
            }
            if (SpecialTreasures.All != null)
            {
                for (int i = 0; i < SpecialTreasures.All.Length; i++)
                {
                    TreasureDef t = SpecialTreasures.All[i];
                    if (t != null && t.Sprite == spriteKey)
                    {
                        w = t.W; h = t.H; mask = t.Mask; return true;
                    }
                }
            }
            if (spriteKey == AltarSystem.AltarSprite)
            {
                w = 3; h = 3; mask = "111111111"; return true;
            }
            if (spriteKey == AltarSystem.FishBonesSprite)
            {
                w = 2; h = 1; mask = "11"; return true;
            }
            // v3.11.46 鱼骨头堆占格提示：小 2×2 / 中 3×3 / 大横版 4 宽 × 3 高。
            if (spriteKey == BonePiles.SmallSprite)
            {
                w = BonePiles.SmallW; h = BonePiles.SmallH; mask = "1111"; return true;
            }
            if (spriteKey == BonePiles.MediumSprite)
            {
                w = BonePiles.MediumW; h = BonePiles.MediumH; mask = "111111111"; return true;
            }
            if (spriteKey == BonePiles.BigSprite)
            {
                w = BonePiles.BigW; h = BonePiles.BigH; mask = "111111111111"; return true;
            }
            if (spriteKey == LoreNotes.NoteSprite)
            {
                w = 2; h = 1; mask = "11"; return true;
            }
            // v3.11.51 海草：大丛 2×2 / 小段 1×2。
            foreach (SeaweedDef sd in Seaweed.All)
            {
                if (sd != null && sd.Sprite == spriteKey)
                {
                    w = sd.W; h = sd.H; mask = sd.Mask; return true;
                }
            }
            if (_roeList != null)
            {
                for (int i = 0; i < _roeList.Count; i++)
                {
                    RoeInfo r = _roeList[i];
                    if (r != null && (r.RoeId == spriteKey || (!r.IsFry && (r.RoeId + "_fert" == spriteKey || r.BaseFishId + "_fry" == spriteKey)))) return true; // 鱼卵/胎生幼体均 1×1（含受精卵变体）
                }
            }
            return false;
        }

        // 展示动画用的真实彩色鱼图标（不做剪影白化），按鱼记录缓存。
        private static readonly Dictionary<string, Sprite> _itemSpriteCache =
            new Dictionary<string, Sprite>();

        public static Sprite LoadItemSprite(FishRecord f)
        {
            if (f == null) return null;
            string id = f.Sprite;
            if (string.IsNullOrEmpty(id)) id = f.Id;
            if (string.IsNullOrEmpty(id)) return null;
            if (_itemSpriteCache.TryGetValue(id, out Sprite cached)) return cached;

            try
            {
                byte[] bytes = LoadAssetBytes("Items/" + id + ".png");
                if (bytes == null) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, false)) return null;
                tex.wrapMode = TextureWrapMode.Clamp;
                // 像素鱼图放大展示时保持硬边缘，避免双线性过滤发糊。
                tex.filterMode = FilterMode.Point;

                Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f), 100f);
                _itemSpriteCache[id] = sp;
                return sp;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] LoadItemSprite failed for " + id + ": " + e.Message);
                return null;
            }
        }

        internal static void FinalizeFish(GameItem item, FishRecord f,
            float quality, bool large, bool lucky, bool fromCatch = true,
            bool starBlessing = false, bool gamble = false, bool goldScale = false, int forcedGrade = -1,
            bool advantage = false, bool maxSize = false, bool goldenTouch = false,
            bool luckyStrike = false, bool rareTide = false, bool trophy = false)
        {
            FishSpecies sp;
            if (!FishSpecies.All.TryGetValue(SpeciesId(f), out sp)) return;
            FinalizeCatch(item, f, sp, quality, large, lucky, fromCatch, starBlessing, gamble, goldScale, forcedGrade,
                advantage, maxSize, goldenTouch, luckyStrike, rareTide, trophy);
        }

        /// <summary>v3.18.0 双尾之赐：生成一条与本次钓获同种同品阶的额外鱼（体型/售价独立计算）。</summary>
        public static GameItem SpawnTwinFish(FishRecord f, int grade, bool large, bool lucky, float quality)
        {
            if (f == null) return null;
            GameItem extra = ItemSpawner.Spawn(f.Id);
            if (extra != null)
                FinalizeFish(extra, f, quality, large, lucky, true, false, false, false, grade);
            return extra;
        }

        /// <summary>v3.21.0：把祝福附赠的额外鱼放进背包，满包时清理并提示。</summary>
        internal static void DeliverBonusCatch(GameItem bonus, string okKey, string fullKey)
        {
            if (bonus == null) return;
            try
            {
                int left = GraphUtils.TryAcceptAll(EmporiumEntry.Instance.afterhourInventory, bonus);
                if (left > 0 || bonus.parentInventory == null)
                {
                    GraphUtils.DestroyIfUnplaced(bonus, "galaxy_fishing_bonus_full");
                    StoreUIManager.Instance.Notify(Loc.T(fullKey));
                }
                else if (!string.IsNullOrEmpty(okKey))
                {
                    StoreUIManager.Instance.Notify(Loc.T(okKey));
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] bonus catch failed: " + e.Message); }
        }

        /// <summary>
        /// v3.11.39：宝箱等「非钓获渠道」开出来的本模组鱼，补掷一次品级 / 体型 / 体长 / 售价（fromCatch=false，不触发遗物、鱼汛、祭坛祝福）。
        /// 之前这类鱼没有 DREDGE_GRADE_TAG / DREDGE_CM_TAG，悬停时看不到品质和体长。
        /// </summary>
        public static void FinalizeLootFish(GameItem item)
        {
            if (item == null) return;
            FishRecord f = FindFishRecord(item.identifier);
            if (f != null)
            {
                int chestGrade = f.Aberration ? 7 : FishPricing.ChestGrade(UnityEngine.Random.Range(0,10000));
                FinalizeFish(item, f, 1f, false, false, false, forcedGrade:chestGrade);
                return;
            }
            // v3.11.44：宝箱里开出的本模组鱼卵，同样 50% 概率为受精卵（与钓鱼一致；胎生幼体除外）。
            try
            {
                if (item.IsTag("DREDGE_ROE_TAG")) RollRoeFertilized(item);
            }
            catch { }
        }

        private static RoeInfo PickRoeSpecies()
        {
            int total = 0;
            foreach (RoeInfo r in _roeList)
            {
                if (r.Weight > 0) total += r.Weight;
            }
            if (total <= 0) return null;

            int roll = UnityEngine.Random.Range(0, total);
            foreach (RoeInfo r in _roeList)
            {
                if (r.Weight <= 0) continue;
                roll -= r.Weight;
                if (roll < 0) return r;
            }
            return null;
        }

        /// <summary>v3.18.0 生命之潮：只挑能被标记为「受精卵」的卵（跳过胎生幼体）。</summary>
        private static RoeInfo PickFertilizableRoe()
        {
            int total = 0;
            for (int i = 0; i < _roeList.Count; i++)
            {
                RoeInfo r = _roeList[i];
                if (r != null && !r.IsFry && r.Weight > 0) total += r.Weight;
            }
            if (total <= 0) return PickRoeSpecies();
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < _roeList.Count; i++)
            {
                RoeInfo r = _roeList[i];
                if (r == null || r.IsFry || r.Weight <= 0) continue;
                roll -= r.Weight;
                if (roll < 0) return r;
            }
            return PickRoeSpecies();
        }

        internal static FishRecord PickFish(bool preferUnseen = false)
        {
            // 深空潮汐鱼汛：当周被点名的两种鱼权重 ×4（出现率提高）。
            bool tide = false;
            try
            {
                TideEvents.EnsureSchedule();
                tide = TideEvents.IsTideNight();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide schedule unavailable: " + e.Message);
            }
            string ta = TideRoomState.TideFishA, tb = TideRoomState.TideFishB;

            // v3.21.0「未知之邀」：优先在图鉴里尚未收录的普通鱼种中抽取（若还有未收录鱼种）。
            if (preferUnseen)
            {
                int unseenTotal = 0;
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f == null || f.Weight <= 0 || f.Aberration) continue;
                    if (CodexBook.CountOf(f.Id) <= 0) unseenTotal += WeightWithTide(f, tide, ta, tb);
                }
                if (unseenTotal > 0)
                {
                    int uRoll = UnityEngine.Random.Range(0, unseenTotal);
                    for (int i = 0; i < FishData.All.Length; i++)
                    {
                        FishRecord f = FishData.All[i];
                        if (f == null || f.Weight <= 0 || f.Aberration) continue;
                        if (CodexBook.CountOf(f.Id) > 0) continue;
                        uRoll -= WeightWithTide(f, tide, ta, tb);
                        if (uRoll < 0) return f;
                    }
                }
            }

            int total = 0;
            foreach (FishRecord f in FishData.All)
            {
                if (f.Weight > 0) total += WeightWithTide(f, tide, ta, tb);
            }
            if (total <= 0) return null;

            int roll = UnityEngine.Random.Range(0, total);
            foreach (FishRecord f in FishData.All)
            {
                if (f.Weight <= 0) continue;
                roll -= WeightWithTide(f, tide, ta, tb);
                if (roll < 0) return f;
            }
            return null;
        }

        private static int WeightWithTide(FishRecord f, bool tide, string a, string b)
        {
            int w = FishPricing.PoolWeight(f);
            // Never resurrect excluded species via the low-sanity rounding floor.
            if (w <= 0) return 0;
            if (tide && !f.Aberration && (f.Id == a || f.Id == b)) w *= 4;
            // v3.33.0 理智值：理智越低，畸变鱼在钓获池里的权重越高（1.0 ~ 6.0 倍）。
            if (f.Aberration)
            {
                float mul = 1f;
                try { mul = SanitySystem.AberrationMul; } catch { }
                if (mul > 1.0001f) w = Mathf.Max(1, Mathf.RoundToInt(w * mul));
            }
            return w;
        }

        // Base species share conditional on rolling a fish, before temporary bonuses.
        public static float CatchProbability(FishRecord f)
        {
            int total = 0;
            foreach (FishRecord r in FishData.All) total += FishPricing.PoolWeight(r);
            return total > 0 ? 100f * FishPricing.PoolWeight(f) / total : 0f;
        }

        // ---------- custom background stage ----------

        public static Texture2D LoadBackgroundTexture()
        {
            try
            {
                LoadedMod loaded = ModLoader.Mods.Find(m =>
                    m.Manifest != null && m.Manifest.ID == ModId);
                if (loaded != null &&
                    loaded.Textures.TryGetValue(BgTextureKey, out Texture2D tex))
                {
                    return tex;
                }
            }
            catch { }
            return null;
        }
    }

    // ---------- the galaxy fishing location ----------

    public class GalaxyFishingLocation : DelegateAfterhourLocation
    {
        // Singleton location: runtime UI refs are static so a save/scene reload can
        // clear them (pitfall #10/#14).
        private static GameObject _panelObject;
        private static GameObject _stage;
        private static SpriteRenderer _stageRenderer;

        // v3.47.5 开发版：取消硬次数上限，按本日已完成的抛竿次数递进费用。
        public static int CurrentCastCost => FishingRiskRules.CastCost(
            TideRoomState.FishCastsToday, TideRoomState.IsActive("helmet"));

        // 与原版搜刮一致：刚受伤时暂停。理智为零时不能继续贪钓。
        public static bool CastBlockedByWound
        {
            get
            {
                PlayerStore ps = PlayerStore.Instance;
                return ps != null && ps.healthData != null && ps.healthData.isWoundedFresh;
            }
        }

        public static bool CastBlockedBySanity => SanitySystem.Value <= 0;

        // 右上角信用点 HUD：进入银河钓场时创建，离开 / 读档时销毁。
        private static GameObject _creditHud;
        private static UnityEngine.UI.Text _creditHudText;

        internal static void ResetRuntimeRefs()
        {
            // v3.36.0：读档/换档时把可能残留的银河钓场界面与信用点 HUD 一并销毁（以前只清了引用，残留界面会继续显示）。
            try { GalaxyFishingUI.CloseIfAny(); } catch { }
            try { DestroyCreditHudIfAny(); } catch { }
            _panelObject = null;
            _stage = null;
            _stageRenderer = null;
            _creditHud = null;
            _creditHudText = null;
        }

        public GalaxyFishingLocation()
        {
            id = DredgeFishingMod.LocationId;
            source = DredgeFishingMod.ModId;

            title = () => Loc.T("location.title");

            // 卡片缩略图：使用我方背景贴图（modId:spriteKey 格式，供 CustomUIManager 解析）。
            // 场景内 StageObject 仍用自定义背景；ambience 复用垃圾场环境音。
            imageKey = DredgeFishingMod.ModId + ":" + DredgeFishingMod.BgTextureKey;
            backgroundKey = DredgeFishingMod.BgTextureKey;
            ambienceId = "dumping_ground";

            isDiscovered = () => true;
            isAvailable = () => true;

            onArrive = OnArrive;
            onTick = OnTick;
            onLeave = OnLeave;
        }

        public override GameObject StageObject
        {
            get
            {
                if (_stage == null)
                {
                    Texture2D bg = DredgeFishingMod.LoadBackgroundTexture();
                    if (bg != null)
                    {
                        _stage = new GameObject("GalaxyFishingStage");
                        _stageRenderer = _stage.AddComponent<SpriteRenderer>();
                        _stageRenderer.sprite = Sprite.Create(
                            bg, new Rect(0f, 0f, bg.width, bg.height),
                            new Vector2(0.5f, 0.5f), 100f);
                        _stageRenderer.sortingOrder = BackgroundSortingOrder;

                        // Match the vanilla scavenging scene layer and transform parent so
                        // the background sits in the same world space as the dump scene.
                        if (MapUIManager.Instance != null &&
                            MapUIManager.Instance.scavengingScene != null)
                        {
                            GameObject vanilla = MapUIManager.Instance.scavengingScene;
                            _stage.layer = vanilla.layer;
                            _stage.transform.SetParent(vanilla.transform.parent, false);
                            _stage.transform.localPosition = vanilla.transform.localPosition;
                            _stage.transform.localRotation = vanilla.transform.localRotation;
                        }

                        _stage.SetActive(false);
                    }
                }

                if (_stage != null && _stageRenderer != null && _stageRenderer.sprite != null)
                {
                    FitStageToCamera();
                    return _stage;
                }

                // Fallback to the vanilla scavenging scene if the bg is missing.
                return MapUIManager.Instance != null
                    ? MapUIManager.Instance.scavengingScene
                    : null;
            }
        }

        // v3.17.0：改用我方自绘的银河钓场界面（GalaxyFishingUI，深海星夜+古铜边框面板，
// 并带「现场回收」）。MapUIManager.OpenLocationPanel 在 PanelObject 非空时只激活它、
// 不再创建原版褐色 CustomUI 小窗口，也不会出现原版「返回」按钮。
public override GameObject PanelObject
        {
            get
            {
                if (_panelObject == null) _panelObject = GalaxyFishingUI.OpenSafe();
                return _panelObject;
            }
        }

        private void FitStageToCamera()
        {
            if (_stage == null || _stageRenderer == null) return;

            Camera cam = Camera.main;
            if (cam == null || !cam.orthographic || _stageRenderer.sprite == null) return;

            float visibleHeight = cam.orthographicSize * 2f;
            float visibleWidth = visibleHeight * cam.aspect;

            Sprite sp = _stageRenderer.sprite;
            float spriteW = sp.rect.width / 100f;
            float spriteH = sp.rect.height / 100f;
            if (spriteW <= 0f || spriteH <= 0f) return;

            float scale = Mathf.Max(visibleWidth / spriteW, visibleHeight / spriteH);
            _stage.transform.localScale = new Vector3(scale, scale, 1f);
            // Position/parent are copied from the vanilla scavenging scene at creation.
        }

        // ---------- 右上角信用点 HUD ----------

        // v3.5：字体按当前游戏语言由 Loc.UiFont() 统一挑选（中文/日文/西文/俄文各自取游戏内置字体，切换语言自动重选）。
        private static Font ResolveHudFont()
        {
            return Loc.UiFont();
        }

        private void BuildCreditHud()
        {
            try
            {
                if (_creditHud == null)
                {
                    _creditHud = new GameObject("DredgeFishing Galaxy Credit HUD");
                    Canvas canvas = _creditHud.AddComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.sortingOrder = 28000;   // 高于常规界面、低于钓获展示（32000）

                    UnityEngine.UI.CanvasScaler scaler = _creditHud.AddComponent<UnityEngine.UI.CanvasScaler>();
                    scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 0.5f;

                    GameObject textGo = new GameObject("Credits", typeof(RectTransform));
                    textGo.transform.SetParent(_creditHud.transform, false);
                    RectTransform rt = textGo.GetComponent<RectTransform>();
                    rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                    rt.pivot = new Vector2(1f, 1f);
                    rt.anchoredPosition = new Vector2(-36f, -26f);
                    rt.sizeDelta = new Vector2(460f, 56f);

                    UnityEngine.UI.Text text = textGo.AddComponent<UnityEngine.UI.Text>();
                    text.font = ResolveHudFont();
                    text.fontSize = 32;
                    text.alignment = TextAnchor.MiddleRight;
                    text.color = new Color(1f, 0.93f, 0.72f, 1f);
                    text.horizontalOverflow = HorizontalWrapMode.Overflow;
                    text.verticalOverflow = VerticalWrapMode.Overflow;
                    text.raycastTarget = false;
                    text.supportRichText = false;

                    UnityEngine.UI.Shadow shadow = textGo.AddComponent<UnityEngine.UI.Shadow>();
                    shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                    shadow.effectDistance = new Vector2(2f, -2f);

                    _creditHudText = text;
                }
                _creditHud.SetActive(true);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] credit HUD create failed: " + e.Message);
            }
            UpdateCreditHud();
        }

        internal static void DestroyCreditHudIfAny()
        {
            try { if (_creditHud != null) UnityEngine.Object.Destroy(_creditHud); } catch { }
            _creditHud = null;
            _creditHudText = null;
        }

        private static void UpdateCreditHud()
        {
            if (_creditHudText == null) return;
            try
            {
                PlayerStore ps = PlayerStore.Instance;
                int cash = ps != null ? ps.playerCash : 0;
                string s = Loc.T("gf.credit", cash);
                if (_creditHudText.text != s) _creditHudText.text = s;
            }
            catch { }
        }

        private void OnArrive()
        {
            _panelObject = GalaxyFishingUI.OpenSafe();
            BuildCreditHud();
            // v3.34.0：给外出「地面」与口袋 #1/#2 挂上宝箱可放规则（见 SeaChests.EnsureAfterhourChestRules）。
            try { SeaChests.EnsureAfterhourChestRules(); } catch { }
        }

        private void OnLeave()
        {
            GalaxyFishingUI.CloseIfAny();
            _panelObject = null;
            DestroyCreditHudIfAny();
        }

        private void OnTick()
        {
            UpdateCreditHud();
            GalaxyFishingUI.TickRefreshIfOpen();
        }

        /// <summary>v3.17.0：信用点 / 抛竿次数 / 渔获袋发生变化后刷新界面与右上角 HUD。</summary>
        internal static void NotifyCreditChanged()
        {
            UpdateCreditHud();
            GalaxyFishingUI.RefreshIfOpen();
        }

        // v3.17.0：银河钓场改走 PanelObject + GalaxyFishingUI，不再走原版 CustomUI Builder。
        public override void BuildPanel(CustomUIBuilder builder) { }

        internal static void CastFromUI() { Cast(); }

        private static bool _casting;
        private static void Cast()
        {
            PlayerStore ps = PlayerStore.Instance;
            if (ps == null || ps.healthData == null || _casting || ReelGame.Blocks) return;
            // 禁止钓鱼时不得提前消耗信用点、免费祝福或增加抛竿次数。
            if (CastBlockedByWound)
            {
                StoreUIManager.Instance.Notify(Loc.T("gf.woundBlock"));
                NotifyCreditChanged();
                return;
            }
            if (CastBlockedBySanity)
            {
                StoreUIManager.Instance.Notify(Loc.T("gf.sanityBlock"));
                NotifyCreditChanged();
                return;
            }

            _casting = true;
            bool committed = false;
            try
            {
                int regularFee = CurrentCastCost;
                // 保留原免费竿顺序与深海潜水盔减费。
                bool bellFree = TideRoomState.TryConsumeBellFirstCastToday();
                bool bottleFree = !bellFree && TideRoomState.IsActive("cylinders") &&
                                  UnityEngine.Random.value < 0.20f;
                bool altarFree = !bellFree && !bottleFree && AltarSystem.TryConsumeFreeCast();
                int fee = (bellFree || bottleFree || altarFree) ? 0 : regularFee;
                if (ps.playerCash < fee)
                {
                    StoreUIManager.Instance.Notify(Loc.T("gf.noCredit", fee));
                    return;
                }
                if (fee > 0)
                {
                    ps.playerCash -= fee;
                    UpdateCreditHud();
                }
                committed = true;
                // 免费竿也记入次数与理智软限制；使用现有按存档/游戏日计数。
                bool chestEligible = DredgeFishingMod.IsSeaChestCastEligible();
                try { TideRoomState.AddFishCastToday(chestEligible); } catch { }
                bool silverPityDue = chestEligible && TideRoomState.SeaChestPityDue;
                try { SanitySystem.OnSpotCast(); } catch { }
                if (bellFree)
                {
                    try { StoreUIManager.Instance.Notify(Loc.T("room.bellFree")); } catch { }
                }
                if (altarFree)
                {
                    try { StoreUIManager.Instance.Notify(Loc.T("altar.freeCast")); } catch { }
                }

                // 空竿不进入收线阶段。
                if (!silverPityDue && HealthData.RollBadLuck())
                {
                    StoreUIManager.Instance.Notify(Loc.T("gf.empty"));
                    AudioManager.Instance.Play2("debris");
                    return;
                }
                var plan = DredgeFishingMod.RollCatchPlan(FishingTools.RodLevel, FishingTools.BasketLevel, bellFree, silverPityDue);
                if (plan != null && plan.Fish != null)
                {
                    bool checkedAttack = false;
                    ReelGame.Begin(plan.Fish, () =>
                    {
                        checkedAttack = true;
                        return ResolveFishAttack(plan.Fish, true);
                    }, (ok,trophy) =>
                    {
                        if (ok && !trophy && !checkedAttack && ResolveFishAttack(plan.Fish, false)) return;
                        plan.Trophy = trophy;
                        ResolveCatch(0.5f, ok, plan);
                    });
                }
                else ResolveCatch(0.5f, true, plan);
            }
            finally
            {
                _casting = false;
                if (committed) FinishAttempt();
            }
        }

        // 在实际生成鱼获前判定一次鱼袭击。非鱼掉落不进入本方法；
        // 原版幸运保护让鱼逃走但不受伤，原版伤势和统计负责后续恢复。
        private static bool ResolveFishAttack(FishRecord fish, bool missed)
        {
            if (fish == null) return false;
            int tier = FishingRiskRules.DangerTier(fish.Id, FishPricing.Cells(fish), fish.Aberration);
            var attack = FishingRiskRules.Roll(tier, TideRoomState.FishCastsToday, UnityEngine.Random.value, missed);
            if (attack == FishingRiskRules.Injury.None) return false;
            if (HealthData.RollLuck())
            {
                StoreUIManager.Instance.Notify(Loc.T("gf.attackLucky"));
                AudioManager.Instance.Play2("debris");
                return true;
            }
            bool major = attack == FishingRiskRules.Injury.Major;
            if (major) HealthData.ReceiveMajorWound(); else HealthData.ReceiveMinorWound();
            RunStats.OnScavengeInjury(major);
            StoreUIManager.Instance.Notify(Loc.T(major ? "gf.attackMajor" : "gf.attackMinor"), "sec");
            AudioManager.Instance.Play2(major ? "debris_impact" : "debris_impact2");
            return true;
        }

        private static void FinishAttempt()
        {
            // 钓鱼风险使用本 Mod 独立计数，不增加原版垃圾场 scavengingAttempts。
            RunStats.OnScavengeAttempt();
            NotifyCreditChanged();
        }

        private static void ResolveCatch(float quality, bool success, DredgeFishingMod.CatchPlan catchPlan)
        {
            if (!success)
            {
                StoreUIManager.Instance.Notify(Loc.T("gf.escaped"));
                AudioManager.Instance.Play2("debris");
                NotifyCreditChanged();
                return;
            }


            // 首次失误或正常收线时已判定过袭击，此处只结算鱼获。
            GameItem catchItem = DredgeFishingMod.CommitCatch(catchPlan, quality);
            if (catchItem != null)
            {
                bool isJunk = DredgeFishingMod.IsVanillaJunkId(catchItem.identifier);
                bool isSeaweed = !isJunk && Seaweed.IsSeaweed(catchItem);
                bool isTreasure = !isJunk && !isSeaweed && SpecialTreasures.IsTreasure(catchItem);
                bool isAltar = !isJunk && !isSeaweed && AltarSystem.IsAltar(catchItem);
                TreasureDef treasure = isTreasure ? SpecialTreasures.KindOf(catchItem) : null;

                // 展示 / 提示要用的名称与标价先缓存：杂物（垃圾 / 金属零件等）可堆叠，
                // 一旦被并进背包里已有的同类堆叠，新生成的这件会被清掉，不能再引用它。
                string catchName = null;
                long junkValue = 0L;
                Sprite junkIcon = null;
                long seaweedValue = 0L;
                Sprite seaweedIcon = null;
                try { catchName = catchItem.GetDisplayName(); } catch { }
                if (string.IsNullOrEmpty(catchName) && treasure != null) catchName = treasure.Name;
                if (isJunk)
                {
                    try { junkValue = catchItem.unitValue; } catch { }
                    try { junkIcon = SeaChests.LoadItemIcon(catchItem); } catch { }
                }
                else if (isSeaweed)
                {
                    try { seaweedValue = catchItem.unitValue; } catch { }
                    try { seaweedIcon = SeaChests.LoadItemIcon(catchItem); } catch { }
                }

                RunStats.OnScavengedItems(new List<GameItem> { catchItem });
                int leftover = GraphUtils.TryAcceptAll(
                    EmporiumEntry.Instance.afterhourInventory, catchItem);

                bool accepted;
                if (isJunk)
                {
                    // 可堆叠：TryAcceptAll 把整件并进已有同类堆叠时同样返回 0，但新生成的那件
                    // 不在任何背包里（只剩一个 0 数量空壳）——所以只以 leftover == 0 判定成功，空壳顺手清掉。
                    accepted = leftover <= 0;
                    if (catchItem != null && catchItem.parentInventory == null)
                    {
                        try { GraphUtils.DestroyIfUnplaced(catchItem,
                            accepted ? "galaxy_fishing_junk_merged" : "galaxy_fishing_bag_full"); } catch { }
                    }
                }
                else
                {
                    // 鱼 / 鱼卵 / 宝箱 / 钥匙：不可堆叠，入包后一定挂在背包里。
                    accepted = leftover <= 0 && catchItem.parentInventory != null;
                    if (!accepted)
                    {
                        // Bag full: clean up the unplaced spawn instead of leaking it.
                        GraphUtils.DestroyIfUnplaced(catchItem, "galaxy_fishing_bag_full");
                    }
                }

                if (!accepted)
                {
                    StoreUIManager.Instance.Notify(Loc.T("gf.bagFull"));
                }
                else
                {
                    // 鱼已确认进入背包，这时候才真正消耗本次用到的祭坛祝福 / 鱼汛保底。
                    if (catchPlan != null)
                    {
                        if (catchPlan.IsChest) TideRoomState.RecordSeaChestDelivery(catchPlan.ChestKind);
                        // v3.21.0「深渊馈赠」：本竿确认入包后消耗一次（鱼/宝箱/金钥/藏品等任意鱼获都生效）。
                        if (catchPlan.UseLootBoostBlessing) AltarSystem.ConsumeOne(AltarSystem.BlessLootBoost);
                        if (catchPlan.Fish != null)
                        {
                            AltarSystem.ConsumeOnFishCatch(catchPlan.UseBigBlessing, catchPlan.UseGradeBlessing,
                                catchPlan.UseLuckyBlessing, catchPlan.UseStarBlessing, catchPlan.UseGambleBlessing,
                                catchPlan.UseGoldScaleBlessing, catchPlan.UseTwinTailBlessing,
                                catchPlan.UseAdvantageBlessing, catchPlan.UseMaxSizeBlessing,
                                catchPlan.UseGoldenTouchBlessing, catchPlan.UseLuckyStrikeBlessing,
                                catchPlan.UseUnseenBlessing, catchPlan.UseAberrantMirrorBlessing,
                                catchPlan.UseDualHookBlessing);
                            if (catchPlan.UseTideBlessing) AltarSystem.ConsumeTideBlessing();
                            if (catchPlan.UsePureWaterBlessing) AltarSystem.ConsumeOne(AltarSystem.BlessPureWater);
                            if (catchPlan.UseRareTideBlessing) AltarSystem.ConsumeOne(AltarSystem.BlessRareTide);

                            // v3.21.0 双钩之赐：额外多给一条随机普通鱼（独立品级/体型）。
                            if (catchPlan.UseDualHookBlessing)
                            {
                                try
                                {
                                    FishRecord extraRec = DredgeFishingMod.PickFish(false);
                                    if (extraRec != null && !extraRec.Aberration)
                                    {
                                        GameItem extra = ItemSpawner.Spawn(extraRec.Id);
                                        if (extra != null)
                                        {
                                            DredgeFishingMod.FinalizeFish(extra, extraRec, quality, false, false, true, false, false, false, DredgeFishingMod.RollGrade());
                                            DredgeFishingMod.DeliverBonusCatch(extra, "altar.dualHookCaught", "altar.dualHookBagFull");
                                        }
                                    }
                                }
                                catch (Exception e) { Debug.LogWarning("[DredgeFishing] dual hook failed: " + e.Message); }
                            }

                            // v3.21.0 畸变之镜：额外附赠一条同种畸变体。
                            if (catchPlan.UseAberrantMirrorBlessing)
                            {
                                try
                                {
                                    // 按 id 约定 <普通鱼id>_ab_<n> 查找同种畸变变体（不依赖私有字典）
                                    string abPrefix = catchPlan.Fish.Id + "_ab_";
                                    FishRecord abRec = null;
                                    if (FishData.All != null)
                                    {
                                        for (int ai = 0; ai < FishData.All.Length; ai++)
                                        {
                                            FishRecord cand = FishData.All[ai];
                                            if (cand != null && cand.Aberration && cand.Id.StartsWith(abPrefix, StringComparison.Ordinal))
                                            {
                                                abRec = cand;
                                                break;
                                            }
                                        }
                                    }
                                    if (abRec != null)
                                    {
                                        GameItem mirror = DredgeFishingMod.SpawnTwinFish(abRec, 7, catchPlan.Large, false, quality);
                                        DredgeFishingMod.DeliverBonusCatch(mirror, "altar.mirrorCaught", "altar.mirrorBagFull");
                                    }
                                }
                                catch (Exception e) { Debug.LogWarning("[DredgeFishing] aberrant mirror failed: " + e.Message); }
                            }

                            // v3.18.0 双尾之赐：额外多给一条与本次同种同品阶的鱼。
                            if (catchPlan.UseTwinTailBlessing)
                            {
                                try
                                {
                                    int twinGrade = DredgeFishingMod.GradeForItem(catchItem);
                                    GameItem twin = DredgeFishingMod.SpawnTwinFish(catchPlan.Fish, twinGrade, catchPlan.Large, catchPlan.Lucky, quality);
                                    if (twin != null)
                                    {
                                        int twinLeft = GraphUtils.TryAcceptAll(EmporiumEntry.Instance.afterhourInventory, twin);
                                        if (twinLeft > 0 || twin.parentInventory == null)
                                        {
                                            GraphUtils.DestroyIfUnplaced(twin, "galaxy_fishing_twin_full");
                                            StoreUIManager.Instance.Notify(Loc.T("altar.twinBagFull"));
                                        }
                                        else
                                        {
                                            StoreUIManager.Instance.Notify(Loc.T("altar.twinCaught"));
                                        }
                                    }
                                }
                                catch (Exception e) { Debug.LogWarning("[DredgeFishing] twin tail failed: " + e.Message); }
                            }
                        }
                        else if (catchPlan.IsChest && catchPlan.UseChestBlessing)
                        {
                            AltarSystem.ConsumeOne(AltarSystem.BlessChestNext);
                        }
                        else if (catchPlan.IsEgg && catchPlan.UseLifeEggBlessing)
                        {
                            AltarSystem.ConsumeOne(AltarSystem.BlessLifeEgg);
                        }
                    }
                    StoreUIManager.Instance.Notify(Loc.T("gf.caught", catchName ?? ""));

                    // v3.11.7：钓鱼不再直接产出线索残页——残页改为拿刀杀鱼 / 处理鱼后极小概率掉落（见 LoreNotes.LoreNoteFilletPatch）。

                    if (isJunk)
                    {
                        // 原版杂物（垃圾 / 金属零件等）：不进图鉴，用「普通」品级展示特效结算。
                        FishShowcase.PresentVanillaJunk(junkIcon, catchName, junkValue);
                    }
                    else if (isSeaweed)
                    {
                        // v3.11.51：海草是普通草料，不进图鉴，也按普通档展示。
                        FishShowcase.PresentVanillaJunk(seaweedIcon, catchName, seaweedValue);
                    }
                    else if (isAltar)
                    {
                        Sprite aIcon = SeaChests.LoadItemIcon(catchItem);
                        FishShowcase.PresentTreasure(aIcon, catchName, 0L, 6, Loc.T("altar.chance"));
                    }
                    else if (isTreasure && treasure != null)
                    {
                        // v3.20.0：遗物已确认进入背包，记入遗物收藏成就（卖掉后也保留）。
                        try { FishAchievements.OnRelicObtained(treasure.Kind); } catch { }
                        // 特殊藏品（深空遗珍）：不进图鉴，按各自品级做聚焦展示，并标出单件掉落概率。
                        long tValue = treasure.Value;
                        try { tValue = catchItem.unitValue; } catch { }
                        Sprite tIcon = SpecialTreasures.Icon(treasure);
                        FishShowcase.PresentTreasure(tIcon, catchName, tValue, treasure.Tier,
                            SpecialTreasures.ChanceText(treasure));
                    }
                    else
                    {
                        // 稀有 / 畸变鱼：弹出开箱时刻风格的聚焦展示动画。
                        FishRecord caught = FishData.All.FirstOrDefault(x => x.Id == catchItem.identifier);
                        if (caught != null)
                        {
                            // 鱼已成功入包：这里才登记进「暗涌图鉴」（满包被销毁的鱼不会误记次数/最大体长）。
                            if (catchPlan != null && catchPlan.Trophy)
                                DredgeFishingMod.SetIntTag(catchItem,DredgeFishingMod.TrophyTag,1);
                            DredgeFishingMod.RecordCatchToCodex(catchItem, caught);
                            FishAchievements.SeasonCatch(catchItem);
                            if (FishShowcase.ShouldShowcase(caught))
                                FishShowcase.Present(catchItem, caught, catchPlan != null && catchPlan.Trophy);
                            // Remain in afterhourInventory, including after the showcase.
                        }
                    }
                }
            }
            if (catchPlan == null || catchPlan.Fish == null) AudioManager.Instance.Play2("debris");
            NotifyCreditChanged();
        }
    }
}
