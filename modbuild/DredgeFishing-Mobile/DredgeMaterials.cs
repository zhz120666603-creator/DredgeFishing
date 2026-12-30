using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.47.0 畸变素材 / 畸变造物 / 三台加工机器 / 旧日封箱 / 标签与收购联动。
    /// 48 种素材、13 件成品、3 台机器、旧日封箱都在这里定义和注册；
    /// 掉落、养殖副产物、开箱与定价规则集中在本文件。
    /// </summary>
    public static partial class DredgeMaterials
    {
        public const string MaterialTag = "DREDGE_MATERIAL_TAG";
        public const string CraftedTag = "DREDGE_CRAFTED_TAG";
        public const string AberrantTag = "DREDGE_ABERRANT";

        public const string OldSealedBoxId = "dredge_old_sealed_box";
        public const string ArmoryMachineId = "dredge_mach_armory";
        public const string CurioMachineId = "dredge_mach_curio";
        public const string BoxPressMachineId = "dredge_mach_boxpress";

        public const string FarmProgressTag = "DREDGE_FARM_PROGRESS";
        public const string FarmPendingTag = "DREDGE_FARM_PENDING";
        public const string LockpickUsesTag = "DREDGE_LOCKPICK_USES_TAG";
        public const string LockpickBoundTag = "DREDGE_LOCKPICK_BOUND_TAG";

        public const string LockpickId = "dredge_craft_tendril_lockpick";
        public const string ReworkLockpickId = "dredge_craft_v2_living_lockpick";
        public const string ReworkBasePriceTag = "DREDGE_REWORK_BASE_PRICE";
        public const string ReworkUsesTag = "DREDGE_REWORK_USES";
        public const string ReworkBoxTag = "DREDGE_REWORK_BOX";
        public const string BoxPlanTag = "DREDGE_REWORK_BOX_PLAN";
        private const string BoxRarePlanTag = "DREDGE_REWORK_BOX_RARE_PLAN";
        private const string BoxLegendPlanTag = "DREDGE_REWORK_BOX_LEGEND_PLAN";
        private const string ReworkBoxValueTag = "DREDGE_REWORK_BOX_VALUE";
        public const string SleeperShieldId = "dredge_craft_sleeper_shield";
        public const string AbyssCrownId = "dredge_craft_abyss_crown";

        public sealed class MaterialDef
        {
            public string Id;
            public string Family;
            public int Tier;
            public int Value;
            public bool Exclusive;
            public bool Dedicated;
            public string FishId, UseGroup, FallbackSprite;
            public int FarmNights;
            public int W = 1, H = 1;
            public string Mask = "1";
        }

        public sealed class CraftedDef
        {
            public string Id;
            public string Slug;
            public int Value;
            public int W;
            public int H;
            public string BaseType;
            public bool IsWeaponOrTool;
            public bool Reworked, DynamicPrice;
            public int Uses;
            public string FallbackSprite;
        }

        public sealed class MachineDef
        {
            public string Id;
            public string Slug;
            public int Value;
        }

        public sealed class DropDef
        {
            public string FishId;
            public int Tier;
            public string Main;
            public string Exclusive;
            public string Sub1;
            public string Sub2;
            public bool HasExclusive { get { return !string.IsNullOrEmpty(Exclusive); } }
        }

        public sealed class RecipeReq
        {
            public string Id;          // 指定素材 ID（优先）
            public string Family;      // 任意某族共享素材（Id 为空时）
            public int MinTier;
            public int MaxTier;
            public int Count;
            public string UseGroup;
        }

        public sealed class Recipe
        {
            public string ProductId;
            public RecipeReq[] Reqs;
            public bool SharedMixFamilies; // 沉箱机：任意 I~II 档共享素材 ×N 且至少 2 族
            public int MixCount;
            public bool ReworkedMix, Reworked;
        }

        public static readonly MaterialDef[] SharedMaterials =
        {
            new MaterialDef { Id = "dredge_mat_scale_1", Family = "scale", Tier = 1, Value = 25 },
            new MaterialDef { Id = "dredge_mat_scale_2", Family = "scale", Tier = 2, Value = 65 },
            new MaterialDef { Id = "dredge_mat_scale_3", Family = "scale", Tier = 3, Value = 140 },
            new MaterialDef { Id = "dredge_mat_scale_4", Family = "scale", Tier = 4, Value = 260 },
            new MaterialDef { Id = "dredge_mat_shell_1", Family = "shell", Tier = 1, Value = 30 },
            new MaterialDef { Id = "dredge_mat_shell_2", Family = "shell", Tier = 2, Value = 75 },
            new MaterialDef { Id = "dredge_mat_shell_3", Family = "shell", Tier = 3, Value = 150 },
            new MaterialDef { Id = "dredge_mat_shell_4", Family = "shell", Tier = 4, Value = 240 },
            new MaterialDef { Id = "dredge_mat_spine_1", Family = "spine", Tier = 1, Value = 25 },
            new MaterialDef { Id = "dredge_mat_spine_2", Family = "spine", Tier = 2, Value = 75 },
            new MaterialDef { Id = "dredge_mat_spine_3", Family = "spine", Tier = 3, Value = 140 },
            new MaterialDef { Id = "dredge_mat_spine_4", Family = "spine", Tier = 4, Value = 260 },
            new MaterialDef { Id = "dredge_mat_tendril_1", Family = "tendril", Tier = 1, Value = 25 },
            new MaterialDef { Id = "dredge_mat_tendril_2", Family = "tendril", Tier = 2, Value = 70 },
            new MaterialDef { Id = "dredge_mat_tendril_3", Family = "tendril", Tier = 3, Value = 135 },
            new MaterialDef { Id = "dredge_mat_tendril_4", Family = "tendril", Tier = 4, Value = 250 },
            new MaterialDef { Id = "dredge_mat_jaw_1", Family = "jaw", Tier = 1, Value = 30 },
            new MaterialDef { Id = "dredge_mat_jaw_2", Family = "jaw", Tier = 2, Value = 80 },
            new MaterialDef { Id = "dredge_mat_jaw_3", Family = "jaw", Tier = 3, Value = 155 },
            new MaterialDef { Id = "dredge_mat_jaw_4", Family = "jaw", Tier = 4, Value = 280 },
            new MaterialDef { Id = "dredge_mat_fin_1", Family = "fin", Tier = 1, Value = 20 },
            new MaterialDef { Id = "dredge_mat_fin_2", Family = "fin", Tier = 2, Value = 60 },
            new MaterialDef { Id = "dredge_mat_fin_3", Family = "fin", Tier = 3, Value = 120 },
            new MaterialDef { Id = "dredge_mat_fin_4", Family = "fin", Tier = 4, Value = 240 },
            new MaterialDef { Id = "dredge_mat_gland_1", Family = "gland", Tier = 1, Value = 30 },
            new MaterialDef { Id = "dredge_mat_gland_2", Family = "gland", Tier = 2, Value = 70 },
            new MaterialDef { Id = "dredge_mat_gland_3", Family = "gland", Tier = 3, Value = 140 },
            new MaterialDef { Id = "dredge_mat_gland_4", Family = "gland", Tier = 4, Value = 260 },
            new MaterialDef { Id = "dredge_mat_eye_1", Family = "eye", Tier = 1, Value = 35 },
            new MaterialDef { Id = "dredge_mat_eye_2", Family = "eye", Tier = 2, Value = 85 },
            new MaterialDef { Id = "dredge_mat_eye_3", Family = "eye", Tier = 3, Value = 160 },
            new MaterialDef { Id = "dredge_mat_eye_4", Family = "eye", Tier = 4, Value = 300 },
            new MaterialDef { Id = "dredge_mat_fossil_1", Family = "fossil", Tier = 1, Value = 35 },
            new MaterialDef { Id = "dredge_mat_fossil_2", Family = "fossil", Tier = 2, Value = 85 },
            new MaterialDef { Id = "dredge_mat_fossil_3", Family = "fossil", Tier = 3, Value = 165 },
            new MaterialDef { Id = "dredge_mat_fossil_4", Family = "fossil", Tier = 4, Value = 300 }
        };

        public static readonly MaterialDef[] ExclusiveMaterials =
        {
            new MaterialDef { Id = "dredge_mat_ex_frost_tendril", Family = "tendril", Tier = 5, Value = 300, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_amorphous_embryo", Family = "fin", Tier = 5, Value = 280, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_flayed_plate", Family = "fossil", Tier = 5, Value = 290, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_shaper_notochord", Family = "fin", Tier = 5, Value = 290, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_crown_finray", Family = "fin", Tier = 5, Value = 280, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_gaze_hammerbone", Family = "eye", Tier = 5, Value = 300, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_primal_jawbone", Family = "jaw", Tier = 5, Value = 300, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_sleeper_shieldscale", Family = "scale", Tier = 5, Value = 290, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_abyss_crownspine", Family = "spine", Tier = 5, Value = 300, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_myriad_eyecluster", Family = "eye", Tier = 5, Value = 300, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_splitjaw_ring", Family = "jaw", Tier = 5, Value = 280, Exclusive = true },
            new MaterialDef { Id = "dredge_mat_ex_marrow_crown", Family = "jaw", Tier = 5, Value = 300, Exclusive = true }
        };

        public static readonly CraftedDef[] LegacyCrafted =
        {
            new CraftedDef { Id = "dredge_craft_jaw_pistol", Slug = "jaw_pistol", Value = 1600, W = 2, H = 1, BaseType = "WEAPON", IsWeaponOrTool = true },
            new CraftedDef { Id = "dredge_craft_gaze_lamp", Slug = "gaze_lamp", Value = 2000, W = 3, H = 1, BaseType = "WEAPON", IsWeaponOrTool = true },
            new CraftedDef { Id = "dredge_craft_acid_sprayer", Slug = "acid_sprayer", Value = 1300, W = 2, H = 2, BaseType = "WEAPON", IsWeaponOrTool = true },
            new CraftedDef { Id = "dredge_craft_fin_chakram", Slug = "fin_chakram", Value = 1100, W = 2, H = 2, BaseType = "WEAPON", IsWeaponOrTool = true },
            new CraftedDef { Id = "dredge_craft_bone_saw", Slug = "bone_saw", Value = 1800, W = 3, H = 2, BaseType = "WEAPON", IsWeaponOrTool = true },
            new CraftedDef { Id = "dredge_craft_tendril_lockpick", Slug = "tendril_lockpick", Value = 700, W = 1, H = 2, BaseType = "TOOL", IsWeaponOrTool = true },
            new CraftedDef { Id = "dredge_craft_rainbow_inlay", Slug = "rainbow_inlay", Value = 480, W = 1, H = 1, BaseType = "LUXURY_ITEM" },
            new CraftedDef { Id = "dredge_craft_gland_bottle", Slug = "gland_bottle", Value = 560, W = 1, H = 2, BaseType = "LUXURY_ITEM" },
            new CraftedDef { Id = "dredge_craft_tentacle_specimen", Slug = "tentacle_specimen", Value = 640, W = 2, H = 2, BaseType = "LUXURY_ITEM" },
            new CraftedDef { Id = "dredge_craft_bone_windchime", Slug = "bone_windchime", Value = 720, W = 1, H = 2, BaseType = "LUXURY_ITEM" },
            new CraftedDef { Id = "dredge_craft_multieye_orb", Slug = "multieye_orb", Value = 700, W = 1, H = 1, BaseType = "LUXURY_ITEM" },
            new CraftedDef { Id = "dredge_craft_sleeper_shield", Slug = "sleeper_shield", Value = 2400, W = 2, H = 2, BaseType = "LUXURY_ITEM" },
            new CraftedDef { Id = "dredge_craft_abyss_crown", Slug = "abyss_crown", Value = 5000, W = 2, H = 2, BaseType = "ART" }
        };

        public static readonly CraftedDef[] ReworkedCrafted = BuildReworkedCrafted();
        public static readonly CraftedDef[] AllCrafted = LegacyCrafted.Concat(ReworkedCrafted).ToArray();

        public static readonly MachineDef[] AllMachines =
        {
            new MachineDef { Id = ArmoryMachineId, Slug = "armory", Value = 600 },
            new MachineDef { Id = CurioMachineId, Slug = "curio", Value = 350 },
            new MachineDef { Id = BoxPressMachineId, Slug = "boxpress", Value = 450 }
        };

        public static readonly MaterialDef[] DedicatedMaterials = BuildDedicatedMaterials();
        private static readonly Dictionary<string, MaterialDef> _dedicatedByFish = new Dictionary<string, MaterialDef>(StringComparer.Ordinal);
        private static readonly HashSet<string> _temporarySpriteIds = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, MaterialDef> _matById = new Dictionary<string, MaterialDef>(StringComparer.Ordinal);
        private static readonly Dictionary<string, CraftedDef> _craftById = new Dictionary<string, CraftedDef>(StringComparer.Ordinal);
        private static readonly Dictionary<string, MachineDef> _machById = new Dictionary<string, MachineDef>(StringComparer.Ordinal);
        private static readonly Dictionary<string, DropDef> _dropByFish = new Dictionary<string, DropDef>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _exclusiveByFish = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _fishByExclusive = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, int> _farmCycleByFamily = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "tendril", 2 }, { "gland", 2 }, { "scale", 3 }, { "fin", 3 },
            { "shell", 4 }, { "jaw", 4 }, { "eye", 4 }, { "fossil", 5 }, { "spine", 5 }
        };

        static DredgeMaterials()
        {
            foreach (MaterialDef d in SharedMaterials) _matById[d.Id] = d;
            foreach (MaterialDef d in ExclusiveMaterials) _matById[d.Id] = d;
            foreach (MaterialDef d in DedicatedMaterials)
            {
                _matById[d.Id] = d;
                _dedicatedByFish[d.FishId] = d;
            }
            foreach (CraftedDef d in AllCrafted) _craftById[d.Id] = d;
            foreach (MachineDef d in AllMachines) _machById[d.Id] = d;
            foreach (string row in DropRows)
            {
                string[] p = (row ?? "").Split('|');
                if (p.Length < 6 || string.IsNullOrEmpty(p[0])) continue;
                DropDef d = new DropDef
                {
                    FishId = p[0],
                    Tier = TierFromRoman(p[1]),
                    Main = p[2],
                    Exclusive = p[3],
                    Sub1 = p[4],
                    Sub2 = p[5]
                };
                _dropByFish[d.FishId] = d;
                if (!string.IsNullOrEmpty(d.Exclusive))
                {
                    _exclusiveByFish[d.FishId] = d.Exclusive;
                    _fishByExclusive[d.Exclusive] = d.FishId;
                }
            }
        }

        private static int TierFromRoman(string s)
        {
            switch ((s ?? "").Trim().ToUpperInvariant())
            {
                case "I": return 1;
                case "II": return 2;
                case "III": return 3;
                case "IV": return 4;
                default: return 1;
            }
        }

        public static void Init()
        {
            try
            {
                if (!TypeHelper.ALL_TYPES_LIST.Contains(MaterialTag)) TypeHelper.ALL_TYPES_LIST.Add(MaterialTag);
                if (!TypeHelper.ALL_TYPES_LIST.Contains(CraftedTag)) TypeHelper.ALL_TYPES_LIST.Add(CraftedTag);
                if (!TypeHelper.ALL_TYPES_LIST.Contains(AberrantTag)) TypeHelper.ALL_TYPES_LIST.Add(AberrantTag);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] material type init failed: " + e.Message); }
        }

        public static void Register(ModItemDirectory dir)
        {
            Init();
            if (dir == null) return;
            foreach (MaterialDef d in SharedMaterials)
            {
                if (dir.Has(d.Id)) continue;
                string id = d.Id;
                dir.Add(id, () => CreateMaterial(id));
            }
            foreach (MaterialDef d in ExclusiveMaterials)
            {
                if (dir.Has(d.Id)) continue;
                string id = d.Id;
                dir.Add(id, () => CreateMaterial(id));
            }
            foreach (MaterialDef d in DedicatedMaterials)
            {
                if (dir.Has(d.Id)) continue;
                string id = d.Id;
                dir.Add(id, () => CreateMaterial(id));
            }
            foreach (CraftedDef d in AllCrafted)
            {
                if (dir.Has(d.Id)) continue;
                string id = d.Id;
                dir.Add(id, () => CreateCrafted(id));
            }
            foreach (MachineDef d in AllMachines)
            {
                if (dir.Has(d.Id)) continue;
                string id = d.Id;
                dir.Add(id, () => CreateMachine(id));
            }
            if (!dir.Has(OldSealedBoxId))
                dir.Add(OldSealedBoxId, CreateOldSealedBox);
        }

        // ------------------------------------------------------------------ 查询

        public static MaterialDef MaterialOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _matById.TryGetValue(id, out MaterialDef d) ? d : null;
        }

        public static MaterialDef MaterialOf(GameItem item)
        {
            try { return item != null ? MaterialOf(item.identifier) : null; } catch { return null; }
        }

        public static CraftedDef CraftedOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _craftById.TryGetValue(id, out CraftedDef d) ? d : null;
        }

        public static CraftedDef CraftedOf(GameItem item)
        {
            try { return item != null ? CraftedOf(item.identifier) : null; } catch { return null; }
        }

        public static MachineDef MachineOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _machById.TryGetValue(id, out MachineDef d) ? d : null;
        }

        public static MaterialDef DedicatedOfFish(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return _dedicatedByFish.TryGetValue(id, out MaterialDef d) ? d : null;
        }

        public static bool IsMaterialId(string id) { return MaterialOf(id) != null; }
        public static bool IsCraftedId(string id) { return CraftedOf(id) != null; }
        public static bool IsMaterial(GameItem item) { return MaterialOf(item) != null; }
        public static bool IsCrafted(GameItem item) { return CraftedOf(item) != null; }
        public static bool IsSharedMaterial(MaterialDef d) { return d != null && !d.Exclusive; }

        public static bool TryGetDrop(string fishId, out DropDef def)
        {
            def = null;
            if (string.IsNullOrEmpty(fishId)) return false;
            return _dropByFish.TryGetValue(fishId, out def);
        }

        public static bool IsExclusiveFish(string fishId)
        {
            return !string.IsNullOrEmpty(fishId) && _exclusiveByFish.ContainsKey(fishId);
        }

        public static string ExclusiveMaterialOfFish(string fishId)
        {
            if (string.IsNullOrEmpty(fishId)) return "";
            return _exclusiveByFish.TryGetValue(fishId, out string id) ? id : "";
        }

        // ------------------------------------------------------------------ 物品创建

        // 创建、读档、图标缩放和机器输出预检共用同一个尺寸来源。
        public static bool TryGetFootprint(string id, out int w, out int h, out string mask)
        {
            w = h = 1;
            mask = "1";
            MaterialDef material = MaterialOf(id);
            if (material != null)
            {
                w = material.W; h = material.H; mask = material.Mask;
                return true;
            }
            CraftedDef craft = CraftedOf(id);
            if (craft != null) { w = craft.W; h = craft.H; }
            else if (MachineOf(id) != null) w = h = 3;
            else if (id == OldSealedBoxId || id == OldSealedBoxId + "_u") w = h = 2;
            else return false;
            mask = new string('1', w * h);
            return true;
        }

        internal static IEnumerable<string> SpriteKeys()
        {
            foreach (var def in SharedMaterials) yield return def.Id;
            foreach (var def in ExclusiveMaterials) yield return def.Id;
            // New raw material art is deferred: uniquely keyed temporary aliases are scaled to one cell,
            // not stretched over the entire irregular footprint.
            foreach (var def in DedicatedMaterials)
                if (!_temporarySpriteIds.Contains(def.Id)) yield return def.Id;
            foreach (var def in AllCrafted) if (!_temporarySpriteIds.Contains(def.Id)) yield return def.Id;
            foreach (var def in AllMachines) yield return def.Id;
            yield return OldSealedBoxId;
            yield return OldSealedBoxId + "_u";
        }

        // A reused existing icon is a temporary visual only. The new material keeps its own identity and shape.
        // No new dedicated texture files are produced. Real assets with matching keys take precedence.
        private static void EnsureTemporarySprite(string id, string fallback)
        {
            if (string.IsNullOrEmpty(fallback) || string.IsNullOrEmpty(id)) return;
            var loaded = ModLoader.Mods.Find(m => m.Manifest != null && m.Manifest.ID == DredgeFishingMod.ModId);
            if (loaded?.Sprites == null) return;
            if (loaded.Sprites.TryGetValue(id, out Sprite current) && current != null && !_temporarySpriteIds.Contains(id)) return;
            if (!loaded.Sprites.TryGetValue(fallback, out Sprite source) || source == null || source.texture == null) return;
            int grid = UISettings.current != null ? Math.Max(1, UISettings.current.gridSize) : 16;
            float ppu = Mathf.Max(source.rect.width, source.rect.height) * 100f / grid;
            if (current != null && _temporarySpriteIds.Contains(id) && Mathf.Approximately(current.pixelsPerUnit, ppu)) return;
            Sprite alias = Sprite.Create(source.texture, source.rect, new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            alias.name = id;
            loaded.Sprites[id] = alias;
            _temporarySpriteIds.Add(id);
        }

        private static GameItem NewItem(string id, long value, params string[] baseTypes)
        {
            if (!TryGetFootprint(id, out int w, out int h, out string mask))
                throw new ArgumentException("Missing item dimensions: " + id);
            DredgeFishingMod.EnsureSpritePPU();
            MaterialDef material = MaterialOf(id);
            if (material != null && material.Dedicated) EnsureTemporarySprite(id, material.FallbackSprite);
            CraftedDef crafted = CraftedOf(id);
            if (crafted != null && crafted.Reworked) EnsureTemporarySprite(id, crafted.FallbackSprite);
            GameItemElement item = new GameItemElement(id, "Items/itematlas", "unknown");
            item.SetName(Loc.T("item." + id + ".name"));
            // 高清图不能按原版 gridSize 逐像素反推占格，手机纹理也可能不可读。
            item.useSpriteFromMod = true;
            item.SetSprite(DredgeFishingMod.ModId, id);
            item.SetShape(new GridShapeBuilder(w, h).SetData(mask, w));
            try { item.ValidatePartialSprite(); } catch { }
            try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }
            item.unitValue = value;
            item.unitCount = 1;
            item.EnableTag("IS_OWNED_TAG");
            item.EnableTag("IMPORTANT_TAG");
            if (baseTypes != null)
                for (int i = 0; i < baseTypes.Length; i++)
                    if (!string.IsNullOrEmpty(baseTypes[i])) { try { item.SetGameItemType(baseTypes[i]); } catch { } }
            try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
            return item;
        }

        public static GameItem CreateMaterial(string id)
        {
            try
            {
                MaterialDef def = MaterialOf(id);
                if (def == null) return null;
                GameItem item = NewItem(id, def.Value, "MATERIAL");
                item.shortDescription = Loc.T("item." + id + ".desc");
                item.flavorText = def.Dedicated ? Loc.T("item." + id + ".flavor") : "";
                ApplyState(item);
                BindLoaded(item);
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create material failed (" + id + "): " + e);
                return null;
            }
        }

        public static GameItem CreateCrafted(string id)
        {
            try
            {
                CraftedDef def = CraftedOf(id);
                if (def == null) return null;
                GameItem item = NewItem(id, def.Value, def.BaseType);
                item.shortDescription = Loc.T("item." + id + ".desc");
                item.flavorText = def.Reworked ? Loc.T("item." + id + ".flavor") : "";
                ApplyState(item);
                BindLoaded(item);
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create crafted failed (" + id + "): " + e);
                return null;
            }
        }

        public static GameItem CreateMachine(string id)
        {
            try
            {
                MachineDef def = MachineOf(id);
                if (def == null) return null;
                GameItem item = NewItem(id, def.Value, "MACHINE");
                item.shortDescription = Loc.T("item." + id + ".desc");
                item.flavorText = Loc.T("item." + id + ".flavor");
                item.EnableTag("CONTAINER_TAG");
                try { ContainerHelper.AddContainerTooltipTag(item); } catch { }
                BindLoaded(item);
                try { DredgeCraftMachines.ApplyMachineState(item); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] machine init failed (" + id + "): " + e.Message); }
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create machine failed (" + id + "): " + e);
                return null;
            }
        }

        public static GameItem CreateOldSealedBox()
        {
            try
            {
                GameItem item = NewItem(OldSealedBoxId, 450L, "LUXURY_ITEM");
                item.shortDescription = Loc.T("item." + OldSealedBoxId + ".desc");
                item.flavorText = Loc.T("item." + OldSealedBoxId + ".flavor");
                ApplyState(item);
                BindLoaded(item);
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create old sealed box failed: " + e);
                return null;
            }
        }

        public static void SetReworkBoxValue(GameItem item, int materialValue)
        {
            if (item == null || item.identifier != OldSealedBoxId || !item.IsTag(ReworkBoxTag)) return;
            int value = Math.Max(1, materialValue);
            item.ModifyTag(ReworkBoxValueTag, tag => { tag.Enable().SetInt(value); });
            item.unitValue = value;
        }

        private static void BindLoaded(GameItem item)
        {
            if (item == null) return;
            try
            {
                if (item.IsTag("DREDGE_MAT_BOUND_TAG")) return;
                item.EnableTag("DREDGE_MAT_BOUND_TAG");
                item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)(loaded =>
                {
                    try { ApplyState(loaded); } catch { }
                }));
            }
            catch { }
        }

        /// <summary>补齐标签/违禁品/行为；新物品创建、读档 onLoaded、读档重挂都会走这里。</summary>
        public static void ApplyState(GameItem item)
        {
            if (item == null) return;
            string id = "";
            try { id = item.identifier ?? ""; } catch { return; }
            try
            {
                if (MaterialOf(id) != null)
                {
                    if (!item.IsGameItemType(MaterialTag)) item.SetGameItemType(MaterialTag);
                    if (!item.IsGameItemType(AberrantTag)) item.SetGameItemType(AberrantTag);
                    EnsureContraband(item);
                }
                else if (CraftedOf(id) != null)
                {
                    if (!item.IsGameItemType(CraftedTag)) item.SetGameItemType(CraftedTag);
                    if (!item.IsGameItemType(AberrantTag)) item.SetGameItemType(AberrantTag);
                    EnsureContraband(item);
                    if (id == LockpickId || id == ReworkLockpickId) AttachLockpick(item);
                    if (CraftedOf(id).Reworked)
                    {
                        RefreshReworkedValue(item);
                        if (IsFishingCollectible(id)) ApplyFishingCollectible(item);
                        else DredgeReworkTools.Attach(item);
                    }
                }
                else if (id == OldSealedBoxId)
                {
                    if (!item.IsGameItemType(AberrantTag)) item.SetGameItemType(AberrantTag);
                    EnsureContraband(item);
                    AttachSealedBox(item);
                    // Legacy and previously produced boxes without this tag keep their original 450 price.
                    if (item.IsTag(ReworkBoxTag) && item.IsTag(ReworkBoxValueTag))
                        item.unitValue = Math.Max(1, item.GetTagReadonly(ReworkBoxValueTag).GetInt());
                }
                else if (FunctionalFish.IsAberrantId(id))
                {
                    EnsureAberrantType(item);
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] apply material state failed (" + id + "): " + e.Message); }
        }

        public static bool IsFishingCollectible(string id)
        {
            return id == "dredge_craft_v2_octomouth_bow" ||
                id == "dredge_craft_v2_twin_spear" || id == "dredge_craft_v2_eye_probe";
        }

        // Migrate only the three prototype IDs on load; preserve item identity and geometry.
        private static void ApplyFishingCollectible(GameItem item)
        {
            item.RemoveGameItemType("TOOL");
            item.RemoveGameItemType("WEAPON");
            item.SetGameItemType("LUXURY_ITEM");
            item.activateDefault = false;
            item.mayActivateSlotItemFunc = null;
            item.canActivateSlotItemFunc = null;
            item.onActivateSlotItemFunc = null;
            item.maySelectSlotItemFunc = null;
            item.canSelectSlotItemFunc = null;
            item.mayThisTargetItemFunc = null;
            item.canThisTargetItemFunc = null;
            item.onThisTargetItemFunc = null;
            item.shortDescription = Loc.T("item." + item.identifier + ".desc");
        }

        public static string UseGroupOf(MaterialDef d)
        {
            if (d == null) return "";
            if (d.Dedicated) return d.UseGroup;
            if (d.Exclusive) return "";
            switch (d.Family)
            {
                case "eye": return "observe";
                case "jaw": case "spine": return "cut";
                case "fin": return "membrane";
                case "shell": return "support";
                case "tendril": return "traction";
                case "fossil": return "drive";
                case "gland": return "energy";
                case "scale": return "adhesive";
                default: return "";
            }
        }

        public static GameItem CreateReworkedCrafted(string id, int value)
        {
            var item = CreateCrafted(id);
            if (item == null) return null;
            try
            {
                item.ModifyTag(ReworkBasePriceTag, tag => { tag.Enable().SetInt(Math.Max(1, value)); });
                RefreshReworkedValue(item);
            }
            catch { item.Destroy(); return null; }
            return item;
        }

        public static int ReworkedUses(GameItem item)
        {
            var def = CraftedOf(item);
            if (def == null || !def.Reworked || def.Uses <= 0) return 0;
            if (item.identifier == ReworkLockpickId) return Math.Min(def.Uses, LockpickUsesOf(item));
            try
            {
                if (item.IsTag(ReworkUsesTag)) return Mathf.Clamp(item.GetTagReadonly(ReworkUsesTag).GetInt(), 0, def.Uses);
            }
            catch { }
            return def.Uses;
        }

        public static bool IsFreshCrafted(GameItem item)
        {
            var def = CraftedOf(item);
            return def != null && (!def.Reworked || def.Uses <= 0 || ReworkedUses(item) == def.Uses);
        }

        public static void RefreshReworkedValue(GameItem item)
        {
            var d = CraftedOf(item);
            if (d == null || !d.Reworked) return;
            int price = d.Value;
            try
            {
                if (item.IsTag(ReworkBasePriceTag)) price = Math.Max(1, item.GetTagReadonly(ReworkBasePriceTag).GetInt());
            }
            catch { }
            if (d.Uses > 0)
                item.unitValue = Math.Max(1, (long)Math.Round(price * (0.20 + 0.80 * ReworkedUses(item) / d.Uses)));
            else item.unitValue = price;
        }

        public static void EnsureContraband(GameItem item)
        {
            if (item == null) return;
            try
            {
                if (!ContrabandHelper.IsContraband(item))
                    ContrabandHelper.InitContrabandItem(item, 2);
            }
            catch { }
        }

        public static void EnsureAberrantType(GameItem item)
        {
            if (item == null) return;
            try
            {
                if (!item.IsGameItemType(AberrantTag)) item.SetGameItemType(AberrantTag);
            }
            catch { }
        }

        /// <summary>读档后重挂已拥有的素材/成品/机器/封箱，保证旧存档也补上标签和行为。</summary>
        public static void RebindOwned()
        {
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null) continue;
                    if (IsMaterial(it) || IsCrafted(it) || it.identifier == OldSealedBoxId)
                        ApplyState(it);
                    else if (MachineOf(it.identifier) != null)
                        DredgeCraftMachines.ApplyMachineState(it);
                    else if (FunctionalFish.IsAberrantId(it.identifier))
                        EnsureAberrantType(it);
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] material rebind failed: " + e.Message); }
        }

        // ------------------------------------------------------------------ 旧日封箱：原版可激活物品 + 开箱演出

        private static void AttachSealedBox(GameItem item)
        {
            if (item == null) return;
            try
            {
                item.activateDefault = true;
                item.mayActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => true;
                item.canActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => true;
                item.onActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) =>
                {
                    try { OpenOldSealedBox(s); }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] open old sealed box failed: " + e.Message); }
                };
            }
            catch { }
        }

        /// <summary>只放进玩家主背包或后备背包，不放柜台/展示柜，也不掉到地上。用于旧日封箱「放不下就整箱不开」。</summary>
        internal static bool TryAddToPlayerBag(GameItem item)
        {
            if (item == null) return false;
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return false;
                GameInventory[] bags = { emp.invElement, emp.backInvinvElement };
                for (int b = 0; b < bags.Length; b++)
                {
                    GameInventory inv = bags[b];
                    if (inv == null) continue;
                    try
                    {
                        SlotMarker slot = inv is GameGridInventory grid
                            ? grid.TryFindOneValidInventorySlot(item, false)
                            : inv.TryFindOneValidInventorySlot(item);
                        if (slot != null && slot.IsValid() && slot.TryAcceptOnce(1) >= 1 && item.parentInventory != null)
                            return true;
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        public static void OpenOldSealedBox(GameItem box)
        {
            if (box == null) return;
            string bid = "";
            try { bid = box.identifier ?? ""; } catch { return; }
            if (bid != OldSealedBoxId || (box is GameItemElement element && element.IsDestroyed())) return;
            if (!_openingBoxes.Add(box)) return;
            try { OpenSealedBoxOnce(box); }
            finally { _openingBoxes.Remove(box); }
        }

        private static readonly HashSet<GameItem> _openingBoxes = new HashSet<GameItem>();

        private static void OpenSealedBoxOnce(GameItem box)
        {
            int rarity;
            List<GameItem> loot;
            if (box.IsTag(ReworkBoxTag))
            {
                // 新版封箱第一次开箱前保存预抽内容，满背包/读档不能重抽。
                if (!ReadOrCreateReworkBoxPlan(box, out rarity, out List<BoxRewardPlan> plan)) return;
                loot = new List<GameItem>();
                foreach (var row in plan)
                    loot.Add(row.Value > 0 ? CreateReworkedCrafted(row.Id, row.Value) : CreateMaterial(row.Id));
            }
            else
            {
                // 老箱使用原来的奖励池和保底，不偷换旧物品内容。
                rarity = RollBoxRarity();
                loot = RollSealedBoxLoot(rarity);
            }
            // 创建失败（含只生成了部分奖励）不能消耗箱子或保底。
            if (loot.Count == 0 || loot.Contains(null))
            {
                DiscardLoot(loot);
                Debug.LogWarning("[DredgeFishing] sealed box loot incomplete, keeping box");
                return;
            }
            for (int i = 0; i < loot.Count; i++)
            {
                if (TryAddToPlayerBag(loot[i])) continue;
                DiscardLoot(loot);
                try { StoreUIManager.Instance.Notify(Loc.T("sealedbox.bagfull")); } catch { }
                return;
            }

            List<ChestReward> rewards = new List<ChestReward>();
            for (int i = 0; i < loot.Count; i++)
            {
                GameItem it = loot[i];
                ChestReward r = new ChestReward();
                r.Item = it;
                try { r.Name = it.name; } catch { r.Name = it.identifier; }
                try { r.Value = it.GetCurrentValue(); } catch { r.Value = it.unitValue; }
                try { r.Icon = SeaChests.LoadItemIcon(it); } catch { r.Icon = null; }
                rewards.Add(r);
            }
            try
            {
                TideRoomState.RecordSealedBoxResult(rarity);
                ChestReveal.Present(box, rewards);
                try { AudioManager.Instance.Play3("click_vintage"); } catch { }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] sealed reveal failed: " + e.Message); }
            finally { box.Destroy(); }
        }

        private static int RollBoxRarity()
        {
            TideRoomState.GetSealedBoxPity(out bool forceRare, out bool forceLegend);
            int roll = UnityEngine.Random.Range(0, forceRare ? 12 : 100);
            if (forceLegend) return 3;
            if (forceRare) return roll < 10 ? 2 : 3;
            if (roll < 60) return 0;
            if (roll < 88) return 1;
            if (roll < 98) return 2;
            return 3;
        }

        private sealed class BoxRewardPlan
        {
            public string Id;
            public int Value; // zero denotes a material, positive denotes a crafted instance price.
        }

        private static bool ReadOrCreateReworkBoxPlan(GameItem box, out int rarity, out List<BoxRewardPlan> plan)
        {
            // A failed opening does not reserve a global pity reward. Cache the natural draw and
            // the alternate pity draws independently; only a successful opening advances pity.
            // Historical single-plan boxes retain their saved natural/previously rolled content.
            TideRoomState.GetSealedBoxPity(out bool forceRare, out bool forceLegend);
            if (!ReadOrCreateBoxPlan(box, BoxPlanTag, 0, out rarity, out plan)) return false;
            if (forceLegend && rarity < 3)
                return ReadOrCreateBoxPlan(box, BoxLegendPlanTag, 2, out rarity, out plan);
            if (forceRare && rarity < 2)
                return ReadOrCreateBoxPlan(box, BoxRarePlanTag, 1, out rarity, out plan);
            return true;
        }

        private static bool ReadOrCreateBoxPlan(GameItem box, string tagKey, int pityMode, out int rarity, out List<BoxRewardPlan> plan)
        {
            rarity = 0; plan = new List<BoxRewardPlan>();
            try
            {
                string saved = box.IsTag(tagKey) ? box.GetTagReadonly(tagKey).GetString() : "";
                if (!string.IsNullOrEmpty(saved))
                {
                    string[] sections = saved.Split('|');
                    if (sections.Length < 2 || sections.Length > 7 || !int.TryParse(sections[0], out rarity) || rarity < 0 || rarity > 3) return false;
                    for (int i = 1; i < sections.Length; i++)
                    {
                        string[] r = sections[i].Split(':');
                        if (r.Length != 2 || !int.TryParse(r[1], out int value)) return false;
                        if (value == 0)
                        {
                            var mat = MaterialOf(r[0]);
                            if (mat == null || !mat.Dedicated) return false;
                        }
                        else
                        {
                            var craft = CraftedOf(r[0]);
                            if (craft == null || !craft.Reworked || value < 1 || value > 10000) return false;
                        }
                        if (plan.Any(x => x.Id == r[0])) return false;
                        plan.Add(new BoxRewardPlan { Id = r[0], Value = value });
                    }
                    return plan.Count > 0;
                }
                // Mode 0 uses the natural 60/28/10/2 distribution.
                // Mode 1 uses 10:2 rare/legend; mode 2 is guaranteed legendary.
                int roll = UnityEngine.Random.Range(0, pityMode == 1 ? 12 : 100);
                rarity = pityMode == 2 ? 3 : pityMode == 1 ? (roll < 10 ? 2 : 3)
                    : roll < 60 ? 0 : roll < 88 ? 1 : roll < 98 ? 2 : 3;
                int min = rarity == 0 ? 12 : rarity == 3 ? 50 : 40;
                int max = rarity == 0 ? 39 : rarity == 3 ? 146 : 79;
                int count = rarity == 0 ? UnityEngine.Random.Range(4, 7) :
                    rarity == 2 ? UnityEngine.Random.Range(2, 4) : UnityEngine.Random.Range(3, 6);
                if (rarity == 2)
                {
                    var common = ReworkedCrafted.Where(c => c.DynamicPrice).ToArray();
                    if (common.Length == 0) return false;
                    var chosen = common[UnityEngine.Random.Range(0, common.Length)];
                    int value = DredgeCraftMachines.ReworkBoxCurioValue(chosen.Id);
                    if (value <= 0) return false;
                    plan.Add(new BoxRewardPlan { Id = chosen.Id, Value = value });
                }
                else if (rarity == 3)
                {
                    string id = UnityEngine.Random.value < 0.6f ? "dredge_craft_v2_sleeper_shield" : "dredge_craft_v2_abyss_crown";
                    var chosen = CraftedOf(id);
                    if (chosen == null) return false;
                    plan.Add(new BoxRewardPlan { Id = id, Value = chosen.Value });
                }
                var pool = DedicatedMaterials.Where(x => x.Value >= min && x.Value <= max).ToList();
                for (int i = 0; i < count; i++)
                {
                    if (pool.Count == 0) return false;
                    var groups = pool.GroupBy(x => x.UseGroup).ToArray();
                    var group = groups[UnityEngine.Random.Range(0, groups.Length)].ToArray();
                    var item = group[UnityEngine.Random.Range(0, group.Length)];
                    plan.Add(new BoxRewardPlan { Id = item.Id, Value = 0 });
                    pool.Remove(item);
                }
                string serialized = rarity + "|" + string.Join("|", plan.Select(x => x.Id + ":" + x.Value));
                box.ModifyTag(tagKey, t => { t.Enable().SetString(serialized); });
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] reworked box plan: " + e.Message);
                return false;
            }
        }

        private static void DiscardLoot(List<GameItem> loot)
        {
            foreach (GameItem it in loot)
                try { it?.Destroy(); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] loot rollback: " + e.Message); }
        }

        private static List<GameItem> RollSealedBoxLoot(int rarity)
        {
            List<GameItem> list = new List<GameItem>();
            if (rarity <= 1)
            {
                int count = rarity == 0 ? UnityEngine.Random.Range(4, 7) : UnityEngine.Random.Range(3, 6);
                AddRandomSharedMats(list, count, rarity == 0 ? 1 : 2, rarity == 0 ? 2 : 3);
            }
            else if (rarity == 2)
            {
                string[] curios = { "dredge_craft_rainbow_inlay", "dredge_craft_gland_bottle", "dredge_craft_tentacle_specimen", "dredge_craft_bone_windchime", "dredge_craft_multieye_orb" };
                AddCrafted(list, curios[UnityEngine.Random.Range(0, curios.Length)]);
                AddRandomSharedMats(list, UnityEngine.Random.Range(2, 4), 2, 3);
            }
            else
            {
                AddCrafted(list, UnityEngine.Random.value < 0.6f ? SleeperShieldId : AbyssCrownId);
                AddRandomSharedMats(list, UnityEngine.Random.Range(3, 6), 3, 4);
            }
            return list;
        }

        private static void AddCrafted(List<GameItem> list, string id)
        {
            list.Add(CreateCrafted(id));
        }

        private static void AddRandomSharedMats(List<GameItem> list, int count, int minTier, int maxTier)
        {
            string[] fams = { "scale", "shell", "spine", "tendril", "jaw", "fin", "gland", "eye", "fossil" };
            List<string> pool = fams.OrderBy(x => UnityEngine.Random.value).ToList();
            for (int i = 0; i < count; i++)
            {
                string fam = pool[i % pool.Count];
                int tier = UnityEngine.Random.Range(minTier, maxTier + 1);
                string id = "dredge_mat_" + fam + "_" + tier;
                list.Add(CreateMaterial(id));
            }
        }

        // ------------------------------------------------------------------ 击杀掉落

        public static void AppendButcherDrops(GameItem fish, List<GameItem> result)
        {
            if (fish == null || result == null) return;
            string id = null;
            try { id = fish.identifier; } catch { }
            if (!FunctionalFish.IsAberrantId(id)) return;
            MaterialDef dedicated = DedicatedOfFish(id);
            if (dedicated != null) AddDrop(result, dedicated.Id);
            else
            {
                // 留作未进入新设计表的兼容鱼种；旧物品 ID 不转成新专属素材。
                DropDef d;
                if (TryGetDrop(id, out d) && d != null)
                {
                    if (d.HasExclusive) AddDrop(result, d.Exclusive);
                    AddDrop(result, d.Main);
                }
            }
            // 鱼身上挂着养殖待领取素材：宰杀时一并取出。
            try
            {
                if (fish.IsTag(FarmPendingTag))
                {
                    string pending = fish.GetTagReadonly(FarmPendingTag).GetString();
                    if (!string.IsNullOrEmpty(pending)) AddDrop(result, pending);
                    // 此时只是预生成掉落。自动宰杀机托盘放不下会销毁掉落、保留鱼。
                    // 成功时原版会销毁整条鱼，失败时必须保留待领取标签。
                }
            }
            catch { }
        }

        private static void AddDrop(List<GameItem> list, string id)
        {
            if (string.IsNullOrEmpty(id) || !IsMaterialId(id)) return;
            GameItem it = CreateMaterial(id);
            if (it != null) list.Add(it);
        }

        // ------------------------------------------------------------------ 养殖副产物

        public static int FarmCycleOf(string fishId)
        {
            MaterialDef dedicated = DedicatedOfFish(fishId);
            if (dedicated != null) return dedicated.FarmNights;
            DropDef d = null;
            if (!TryGetDrop(fishId, out d) || d == null) return 0;
            if (d.HasExclusive) return 7;
            MaterialDef mat = MaterialOf(d.Main);
            if (mat == null) return 0;
            return _farmCycleByFamily.TryGetValue(mat.Family ?? "", out int c) ? c : 0;
        }

        public static string FarmProductOf(string fishId)
        {
            MaterialDef dedicated = DedicatedOfFish(fishId);
            if (dedicated != null) return dedicated.FarmNights > 0 ? dedicated.Id : "";
            DropDef d = null;
            if (!TryGetDrop(fishId, out d) || d == null) return "";
            if (d.HasExclusive) return d.Exclusive;
            MaterialDef mat = MaterialOf(d.Main);
            if (mat == null) return "";
            int outTier = d.Tier <= 2 ? 1 : 2;
            return "dredge_mat_" + mat.Family + "_" + outTier;
        }

        private static string MaterialName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            return Loc.T("item." + id + ".name");
        }

        public static string BuildFishMaterialTooltip(string fishId, GameItem fish)
        {
            string label = "<color=#6FD6D6>";
            string reset = "</color>";
            string text = "";
            MaterialDef dedicated = DedicatedOfFish(fishId);
            DropDef d;
            if (dedicated != null)
                text += "\n" + label + Loc.T("info.materialDropLabel") + reset +
                        Loc.T("info.materialDrop", MaterialName(dedicated.Id));
            else if (TryGetDrop(fishId, out d) && d != null)
                text += "\n" + label + Loc.T("info.materialDropLabel") + reset +
                        Loc.T("info.materialDrop", MaterialName(d.Main));
            else return "";

            string product = FarmProductOf(fishId);
            int cycle = FarmCycleOf(fishId);
            if (cycle > 0 && !string.IsNullOrEmpty(product))
                text += "\n" + label + Loc.T("info.farmDropLabel") + reset +
                    Loc.T("info.farmDrop", MaterialName(product), cycle);
            if (fish != null)
            {
                try
                {
                    if (fish.IsTag(FarmPendingTag))
                    {
                        string pending = fish.GetTagReadonly(FarmPendingTag).GetString();
                        if (!string.IsNullOrEmpty(pending))
                            text += "\n" + label + Loc.T("info.farmPendingLabel") + reset +
                                Loc.T("info.farmPending", MaterialName(pending));
                    }
                }
                catch { }
            }
            return text;
        }

        public static void OnTankTick(GameGridInventory tankGrid)
        {
            if (tankGrid == null || tankGrid.childItems == null) return;
            List<GameItem> fishList = new List<GameItem>();
            for (int i = 0; i < tankGrid.childItems.Count; i++)
            {
                GameItem it = tankGrid.childItems[i];
                if (it != null) fishList.Add(it);
            }
            for (int i = 0; i < fishList.Count; i++)
            {
                try { TickOneFarmFish(fishList[i]); }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] farm byproduct tick failed: " + e.Message); }
            }
        }

        private static bool FarmFishReady(GameItem fish)
        {
            if (fish == null) return false;
            string id = "";
            try { id = fish.identifier ?? ""; } catch { return false; }
            if (!FunctionalFish.IsAberrantId(id)) return false;
            try
            {
                if (fish.IsTag("FISH_ROE_TAG") || fish.IsTag("FISH_FRY_TAG") || fish.IsTag("DREDGE_ROE_TAG")) return false;
            }
            catch { return false; }
            if (AquacultureHelper.IsDead(fish)) return false;
            FishSpecies sp = null;
            try { sp = AquacultureHelper.GetSpecies(fish); } catch { sp = null; }
            // 原版下标 2 是 Juvenile，4 才是 Adult。与繁殖判断共用原版阶段。
            if (sp?.stageStartDays == null || sp.stageStartDays.Length < 6) return false;
            if (AquacultureHelper.GetStage(fish) < FishStage.Adult) return false;
            float health = 0f, hunger = 0f;
            try { health = AquacultureHelper.GetHealth(fish); hunger = AquacultureHelper.GetHunger(fish); } catch { return false; }
            // 100f * 0.6f 实际为 60.000004，不能把恰好 60% 的鱼排除。
            if (!(sp.maxHealth > 0f && health * 5f >= sp.maxHealth * 3f)) return false;
            if (!(hunger > 0f)) return false;
            return true;
        }

        private static void TickOneFarmFish(GameItem fish)
        {
            if (fish == null) return;
            string id = "";
            try { id = fish.identifier ?? ""; } catch { return; }
            // 旧档遗留的待领品继续归还（包括新方案中不再产材的鱼），不把老材料变成新 ID。
            if (HasPending(fish) && !TryDeliverPending(fish)) return;
            string product = FarmProductOf(id);
            int cycle = FarmCycleOf(id);
            if (string.IsNullOrEmpty(product) || cycle <= 0) return;

            if (!FarmFishReady(fish)) return;

            // TickTank 已结算这一晚，首个达标夜晚即计入周期。保留旧档已累积进度。
            int progress = 0;
            try { if (fish.IsTag(FarmProgressTag)) progress = fish.GetTagReadonly(FarmProgressTag).GetInt(); } catch { progress = 0; }
            progress++;
            if (progress < cycle)
            {
                try { fish.ModifyTag(FarmProgressTag, s => { s.Enable().SetInt(progress); }); } catch { }
                return;
            }
            try
            {
                fish.ModifyTag(FarmProgressTag, s => { s.Enable().SetInt(0); });
                fish.ModifyTag(FarmPendingTag, s => { s.Enable().SetString(product); });
            }
            catch { return; }
            TryDeliverPending(fish);
        }

        private static bool HasPending(GameItem fish)
        {
            try
            {
                if (!fish.IsTag(FarmPendingTag)) return false;
                string s = fish.GetTagReadonly(FarmPendingTag).GetString();
                return !string.IsNullOrEmpty(s);
            }
            catch { return false; }
        }

        private static bool TryDeliverPending(GameItem fish)
        {
            if (fish == null) return false;
            string pending = "";
            try
            {
                if (!fish.IsTag(FarmPendingTag)) return false;
                pending = fish.GetTagReadonly(FarmPendingTag).GetString();
            }
            catch { return false; }
            if (string.IsNullOrEmpty(pending)) return false;
            if (!IsMaterialId(pending)) { ClearPending(fish); return true; }
            GameItem item = CreateMaterial(pending);
            if (item == null) return false;
            bool placed = false;
            try { placed = TryAddToPlayerBag(item) && item.parentInventory != null; }
            catch { placed = false; }
            if (!placed)
            {
                try { item.Destroy(); } catch { }
                return false;
            }
            ClearPending(fish);
            return true;
        }

        private static void ClearPending(GameItem fish)
        {
            try { fish.ModifyTag(FarmPendingTag, s => { s.Enable().SetString(""); }); } catch { }
        }

        // ------------------------------------------------------------------ 活体触须开锁器

        public static int LockpickUsesOf(GameItem item)
        {
            if (item == null) return 0;
            try
            {
                if (item.IsTag(LockpickUsesTag)) return Mathf.Max(0, item.GetTagReadonly(LockpickUsesTag).GetInt());
            }
            catch { }
            return 5;
        }

        private static void SetLockpickUses(GameItem item, int n)
        {
            if (item == null) return;
            int v = Mathf.Max(0, n);
            try { item.ModifyTag(LockpickUsesTag, s => { s.Enable().SetInt(v); }); } catch { }
            RefreshLockpickText(item);
            if (v <= 0) MarkLockpickSpent(item);
            RefreshReworkedValue(item);
        }

        private static void RefreshLockpickText(GameItem item)
        {
            if (item == null) return;
            int v = LockpickUsesOf(item);
            try
            {
                string id = item.identifier == ReworkLockpickId ? ReworkLockpickId : LockpickId;
                item.shortDescription = v > 0
                    ? Loc.T("item." + id + ".desc") + "\n" + Loc.T("lockpick.uses", v)
                    : Loc.T("item." + id + ".spentDesc");
                item.SetName(Loc.T(v > 0 ? "item." + id + ".name" : "item." + id + ".spentName"));
            }
            catch { }
        }

        private static void MarkLockpickSpent(GameItem item)
        {
            if (item == null) return;
            try { item.RemoveGameItemType("WEAPON"); } catch { }
            try { item.RemoveGameItemType("TOOL"); } catch { }
            try { item.SetGameItemType("LUXURY_ITEM"); } catch { }
            try { item.EnableTag("DREDGE_LOCKPICK_SPENT_TAG"); } catch { }
            RefreshLockpickText(item);
        }

        private static bool CanUnlockTarget(GameItem pick, GameItem target)
        {
            if (pick == null || target == null) return false;
            if (pick.identifier == ReworkLockpickId && GalaxyFishingUI.IsAtGalaxyLocation()) return false;
            if (LockpickUsesOf(pick) <= 0) return false;
            try { return LockHelper.IsCurrentlyLocked(target); }
            catch { return false; }
        }

        private static void TryUnlockTarget(GameItem pick, GameItem target)
        {
            if (!CanUnlockTarget(pick, target)) return;
            try
            {
                LockHelper.UnlockContainer(target, false);
                SetLockpickUses(pick, LockpickUsesOf(pick) - 1);
                try { StoreUIManager.Instance.Notify(Loc.T("lockpick.unlocked", LockpickUsesOf(pick))); } catch { }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] lockpick unlock failed: " + e.Message); }
        }

        private static void AttachLockpick(GameItem item)
        {
            if (item == null) return;
            try
            {
                RefreshLockpickText(item);
                if (LockpickUsesOf(item) <= 0)
                {
                    MarkLockpickSpent(item);
                    return;
                }
                item.maySelectSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => LockpickUsesOf(s) > 0;
                item.canSelectSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => LockpickUsesOf(s) > 0;
                item.mayThisTargetItemFunc = (GameItem s, GameItem t) => CanUnlockTarget(s, t);
                item.canThisTargetItemFunc = (GameItem s, GameItem t) => CanUnlockTarget(s, t);
                item.onThisTargetItemFunc = (GameItem s, GameItem t) =>
                {
                    try { TryUnlockTarget(s, t); }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] lockpick target failed: " + e.Message); }
                };
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] attach lockpick failed: " + e.Message); }
        }
    }

    /// <summary>物品类型行：[畸变素材] / [畸变造物] / [畸变]。</summary>
    [HarmonyPatch(typeof(TypeHelper), nameof(TypeHelper.GetTypeDisplayName))]
    internal static class DredgeTypeDisplayPatch
    {
        private static bool Prefix(string typeConst, ref string __result)
        {
            if (typeConst == DredgeMaterials.MaterialTag) { __result = Loc.T("type.dredge_material"); return false; }
            if (typeConst == DredgeMaterials.CraftedTag) { __result = Loc.T("type.dredge_crafted"); return false; }
            if (typeConst == DredgeMaterials.AberrantTag) { __result = Loc.T("type.dredge_aberrant"); return false; }
            return true;
        }
    }

    /// <summary>养殖箱过夜结算后统一结算素材副产物（原版养殖箱、科技鱼箱、循环水养殖机均走 TickTank）。</summary>
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.TickTank))]
    internal static class DredgeFarmByproductPatch
    {
        private static void Postfix(GameGridInventory tankGrid)
        {
            try { DredgeMaterials.OnTankTick(tankGrid); }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] farm byproduct postfix failed: " + e.Message); }
        }
    }

    /// <summary>旧日封箱与收藏家/邪教分物品定价：成品 ×1.5、素材 ×0.8（收藏家）；素材 ×1.1（邪教）；鱼不加价。</summary>
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetNegociatedValue))]
    internal static class DredgeMaterialPricePatch
    {
        private static void Postfix(GameItem __instance, ref long __result)
        {
            if (__instance == null) return;
            try
            {
                PlayerStore ps = PlayerStore.Instance;
                if (ps == null || ps.currentClientInstance == null) return;
                StoreClient bp = ps.currentClientInstance.GetClientBlueprint();
                if (bp == null) return;
                string cid = bp.identifier ?? "";
                double mul = 1.0;
                if (cid == DredgeNpcs.NobleId)
                {
                    if (DredgeMaterials.IsCrafted(__instance)) mul = 1.5;
                    else if (DredgeMaterials.IsMaterial(__instance)) mul = 0.8;
                }
                else if (cid == CultNpc.ClientId)
                {
                    if (DredgeMaterials.IsMaterial(__instance)) mul = 1.1;
                }
                if (mul != 1.0)
                {
                    __result = (long)Math.Floor(__result * mul);
                    if (DredgeMaterials.IsMaterial(__instance)) __result = Math.Min(300L, __result);
                }
            }
            catch { }
        }
    }
}
