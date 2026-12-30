using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.5 多国语言本地化层：完全跟随游戏内置的语言设置（主菜单语言下拉）。
    /// 游戏内置 8 种语言：zh / en / ru / de / ja / fr / es / pl；玩家切成什么语言，mod 就显示什么语言。
    /// v3.11.57 起遵循 ModLoader 官方本地化机制（让第三方翻译包可以覆盖）：
    ///   - 词条以 loose CSV 随包放在模组目录 Localization/&lt;lang&gt;.csv（ModLoader.LoadLocalization 载入 loadedMod.Localization），
    ///     同时仍内嵌进 DLL 做单 DLL 分发兜底；全部 230 条鱼的名称/介绍也导出成 fish.&lt;Id&gt;.name / .desc 键；
    ///   - T / FishName / FishDesc / manifest 名称简介统一先走 ModHelper.GetLocalized（当前 SelectedLocale → en 兜底），
    ///     翻译包往 loadedMod.Localization 注入的额外语言（如韩语 ko）可直接生效；
    ///   - 游戏未内置的语言（ko / it / ptBR …）不再强行归到英文，保留其 locale 代码交给 ModHelper / 翻译包解析；
    ///     无译文时回退内置英文表 → 中文表。
    /// 规则与 ModLoader.ParseCsvValue 一致：每行 "key,value"；# 开头为注释；值里字面 \n 表示换行。
    /// 当前语言优先读游戏自己已初始化的 LocalizationSettings.SelectedLocale（经 LocHelper.GetCurrentLocaleCode），
    /// 读不到（例如初始化最初半秒）时先按系统语言判断，等游戏本地化就绪后再自动切到游戏语言。
    /// 注意：Init 阶段不访问 LocalizationSettings（v2.13.0 的根因），由 Watcher 在启动后延迟启用查询。
    /// </summary>
    public static class Loc
    {
        public const string LangZh = "zh";
        public const string LangEn = "en";
        public const int GradeCount = 8;

        // 游戏语言下拉（MainMenuUIController.LOCALE_DROPDOWN）的全部 8 个 locale，也是随包分发的 CSV 文件名。
        // 翻译包新增的额外 locale（ko / it / ptBR …）不在此列，由 Normalize 保留原码后交给 ModHelper / 翻译包解析。
        public static readonly string[] SupportedLanguages = { "zh", "en", "ru", "de", "ja", "fr", "es", "pl" };

        // 当前语言 → (key → value)
        static Dictionary<string, Dictionary<string, string>> _tables;
        static bool _loaded;
        static bool _warnedMissing;
        static ModManifest _manifest;
        static string _appliedLang;
        static GameObject _watcherGo;

        // ---------------------------------------------------------------- language

        static string _cachedCode;
        static float _cachedAt = float.NegativeInfinity;
        static string _gameLocale;
        static bool _allowGameLocaleQuery;
        const float CacheSeconds = 0.5f;

        static string CurrentLocaleCode()
        {
            float now = Time.unscaledTime;
            if (_cachedCode != null && now >= _cachedAt && now - _cachedAt < CacheSeconds) return _cachedCode;
            string code = ResolveLocaleCode();
            _cachedCode = code;
            _cachedAt = now;
            return code;
        }

        // 语言跟随游戏本体：等主菜单的 LocalizationSettings 初始化完成后，查询游戏当前 SelectedLocale。
        // 不直接读 ES3("locale") 文件（ES3.LoadString 会被 ModScanner 判成 files 能力，启用时弹危险写入警告）。
        // Init 阶段（_allowGameLocaleQuery=false）先用系统语言兜底；Watcher 启动几帧后再开始查询并自动切换。
        static string ResolveLocaleCode()
        {
            if (_allowGameLocaleQuery)
            {
                try
                {
                    string code = LocHelper.GetCurrentLocaleCode();
                    if (!string.IsNullOrEmpty(code))
                    {
                        _gameLocale = code;
                        return code;
                    }
                }
                catch { }
            }
            if (!string.IsNullOrEmpty(_gameLocale)) return _gameLocale;
            try
            {
                SystemLanguage l = Application.systemLanguage;
                if (l == SystemLanguage.Chinese || l == SystemLanguage.ChineseSimplified || l == SystemLanguage.ChineseTraditional)
                    return LangZh;
            }
            catch { }
            return LangEn;
        }

        /// <summary>
        /// 把游戏 locale 代码（zh-Hans / en-GB / ja_JP …）归一化：命中游戏原生 8 语言时返回对应短码；
        /// 其它语言（翻译包新增的 ko / it / ptBR …）保留原始 locale 代码，交给 ModHelper.GetLocalized / 翻译包解析。
        /// </summary>
        public static string Normalize(string code)
        {
            if (string.IsNullOrEmpty(code)) return LangEn;
            string raw = code.Trim();
            string c = raw.ToLowerInvariant().Replace('_', '-');
            for (int i = 0; i < SupportedLanguages.Length; i++)
            {
                string lang = SupportedLanguages[i];
                if (c == lang || c.StartsWith(lang + "-", StringComparison.Ordinal)) return lang;
            }
            return raw;
        }

        /// <summary>当前语言代码：原生 8 语言之一，或翻译包新增的额外 locale（如 ko）。语言切换后自动刷新。</summary>
        public static string CurrentLanguage
        {
            get
            {
                string lang = Normalize(CurrentLocaleCode());
                if (lang != _appliedLang)
                {
                    _appliedLang = lang;
                    // 语言变了：同步 manifest 的名称 / 简介（游戏模组列表直接读 manifest）。
                    ApplyManifest();
                }
                return lang;
            }
        }

        /// <summary>当前是否中文环境（zh* 一律视为中文）。</summary>
        public static bool IsChinese
        {
            get { return CurrentLanguage == LangZh; }
        }

        /// <summary>当前是否日文环境。</summary>
        public static bool IsJapanese
        {
            get { return CurrentLanguage == "ja"; }
        }

        // ---------------------------------------------------------------- tables

        static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            if (_tables == null) _tables = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods != null)
                {
                    for (int i = 0; i < mods.Count; i++)
                    {
                        LoadedMod m = mods[i];
                        if (m == null || m.Manifest == null || m.Manifest.ID != DredgeFishingMod.ModId) continue;
                        if (m.Localization != null)
                        {
                            foreach (KeyValuePair<string, Dictionary<string, string>> kv in m.Localization)
                            {
                                if (kv.Value == null || kv.Value.Count == 0) continue;
                                string lang = Normalize(kv.Key);
                                if (!_tables.ContainsKey(lang) || _tables[lang].Count == 0) _tables[lang] = kv.Value;
                            }
                        }
                        break;
                    }
                }
            }
            catch { }
            // 兜底读盘：内存里没有的语言直接读 Localization/<lang>.csv。
            for (int i = 0; i < SupportedLanguages.Length; i++)
            {
                string lang = SupportedLanguages[i];
                if (_tables.ContainsKey(lang) && _tables[lang] != null && _tables[lang].Count > 0) continue;
                Dictionary<string, string> d = LoadCsv(lang);
                if (d != null && d.Count > 0) _tables[lang] = d;
            }
            // 一套词条都没读到（例如 Init 时 ModLoader 还没把本地化挂上、目录又没同步）：下次调用时重试。
            if (_tables.Count == 0) _loaded = false;
        }

        // 只读 DLL 内嵌 CSV（不访问磁盘，模组不需要 files 能力）；规则与 ModLoader.ParseCsvValue 一致。
        static Dictionary<string, string> LoadCsv(string lang)
        {
            try
            {
                Dictionary<string, string> embedded = EmbeddedAssets.LoadLocalizationCsv(lang);
                if (embedded != null && embedded.Count > 0) return embedded;
            }
            catch { }
            return null;
        }

        internal static Dictionary<string, string> ParseCsvLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            return ParseCsvLines(text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'));
        }

        internal static Dictionary<string, string> ParseCsvLines(string[] lines)
        {
            if (lines == null) return null;
            Dictionary<string, string> dict = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                if (string.IsNullOrWhiteSpace(raw) || raw.TrimStart().StartsWith("#")) continue;
                int comma = raw.IndexOf(',');
                if (comma <= 0) continue;
                string key = raw.Substring(0, comma).Trim();
                if (key.Length == 0) continue;
                string val = raw.Substring(comma + 1).Trim();
                if (val.Length >= 2 && val[0] == '"' && val[val.Length - 1] == '"')
                    val = val.Substring(1, val.Length - 2).Replace("\"\"", "\"");
                val = val.Replace("\\n", "\n");
                dict[key] = val;
            }
            return dict;
        }

        // ---------------------------------------------------------------- lookup

        static string Lookup(string lang, string key)
        {
            if (_tables == null || string.IsNullOrEmpty(lang) || string.IsNullOrEmpty(key)) return null;
            Dictionary<string, string> t;
            if (!_tables.TryGetValue(lang, out t) || t == null) return null;
            string val;
            return t.TryGetValue(key, out val) ? val : null;
        }

        // 官方本地化通道：ModHelper.GetLocalized 按游戏当前 SelectedLocale（如 ko）→ en 读取 loadedMod.Localization。
        // 第三方翻译包（如韩语包）注入 loadedMod.Localization 的额外语言就在这一步生效；
        // 缺 key 时 ModHelper 返回 key 本身，这里视为未命中。Init 最初半秒 _allowGameLocaleQuery=false 时不碰 LocalizationSettings，走内置表兜底。
        static string GameLocalized(string key)
        {
            if (!_allowGameLocaleQuery || string.IsNullOrEmpty(key)) return null;
            try
            {
                string val = ModHelper.GetLocalized(DredgeFishingMod.ModId, key);
                if (!string.IsNullOrEmpty(val) && !string.Equals(val, key, StringComparison.Ordinal)) return val;
            }
            catch { }
            return null;
        }

        // 通用键查找（不打印缺失告警）：官方 Localization 表（当前 locale → en）→ 内置表（当前语言 → 英文 → 可选中文）。
        static string LookupLocalizedKey(string key, string lang, bool zhFallback)
        {
            if (string.IsNullOrEmpty(key)) return null;
            EnsureLoaded();
            string val = GameLocalized(key);
            if (!string.IsNullOrEmpty(val)) return val;
            val = Lookup(lang, key);
            if (!string.IsNullOrEmpty(val)) return val;
            if (lang != LangEn)
            {
                val = Lookup(LangEn, key);
                if (!string.IsNullOrEmpty(val)) return val;
            }
            if (zhFallback && lang != LangZh)
            {
                val = Lookup(LangZh, key);
                if (!string.IsNullOrEmpty(val)) return val;
            }
            return null;
        }

        /// <summary>取本地化词条：官方 Localization 表（当前 locale → en）→ 内置表（当前语言 → 英文 → 中文）→ key 本身。</summary>
        public static string T(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            EnsureLoaded();
            string lang = CurrentLanguage;
            string val = LookupLocalizedKey(key, lang, true);
            if (val != null) return val;
            if (!_warnedMissing)
            {
                _warnedMissing = true;
                Debug.LogWarning("[DredgeFishing] localization key missing: " + key + " (" + lang + ")");
            }
            return key;
        }

        /// <summary>取本地化词条并按 InvariantCulture 做 string.Format（占位符 {0} {1} …）。</summary>
        public static string T(string key, params object[] args)
        {
            string fmt = T(key);
            if (args == null || args.Length == 0) return fmt;
            try { return string.Format(CultureInfo.InvariantCulture, fmt, args); }
            catch { return fmt; }
        }

        // ---------------------------------------------------------------- manifest

        /// <summary>启动时调用：把 manifest.Name / Description 换成当前语言的名称与简介（游戏原样显示 manifest，没有本地化机制）。</summary>
        public static void Init(ModManifest manifest)
        {
            try
            {
                _manifest = manifest;
                EnsureLoaded();
                _appliedLang = Normalize(CurrentLocaleCode());
                ApplyManifest();
                try
                {
                    Debug.Log("[DredgeFishing] locale: " + CurrentLocaleCode() + " -> " + _appliedLang +
                              " | tables: zh=" + (Lookup(LangZh, "mod.name") != null) +
                              " en=" + (Lookup(LangEn, "mod.name") != null) +
                              " ru=" + (Lookup("ru", "mod.name") != null) +
                              " de=" + (Lookup("de", "mod.name") != null) +
                              " ja=" + (Lookup("ja", "mod.name") != null) +
                              " fr=" + (Lookup("fr", "mod.name") != null) +
                              " es=" + (Lookup("es", "mod.name") != null) +
                              " pl=" + (Lookup("pl", "mod.name") != null));
                }
                catch { }
                InstallWatcher();
            }
            catch { }
        }

        // 不走 T / CurrentLanguage，避免重入；先走官方 Localization 表（可被翻译包覆盖），再用内置表兜底。
        static void ApplyManifest()
        {
            if (_manifest == null) return;
            try
            {
                string name = GameLocalized("mod.name");
                if (string.IsNullOrEmpty(name)) name = Lookup(_appliedLang, "mod.name");
                if (string.IsNullOrEmpty(name)) name = Lookup(LangEn, "mod.name");
                if (!string.IsNullOrEmpty(name)) _manifest.Name = name;

                string desc = GameLocalized("manifest.desc");
                if (string.IsNullOrEmpty(desc)) desc = Lookup(_appliedLang, "manifest.desc");
                if (string.IsNullOrEmpty(desc)) desc = Lookup(LangEn, "manifest.desc");
                if (!string.IsNullOrEmpty(desc)) _manifest.Description = desc;
            }
            catch { }
        }

        // 语言切换监视：游戏只在主菜单改语言（写 ES3 "locale"），这里每帧读缓存值，
        // 变了就立刻刷新 manifest 名称/简介，并让 UiFont() 重选字体。
        static void InstallWatcher()
        {
            try
            {
                if (_watcherGo != null) return;
                _watcherGo = new GameObject("DredgeFishing Locale Watcher");
                UnityEngine.Object.DontDestroyOnLoad(_watcherGo);
                _watcherGo.AddComponent<DredgeFishingLocaleWatcher>();
            }
            catch { _watcherGo = null; }
        }

        internal static void Tick()
        {
            try
            {
                // 启动后等几帧，让 MainMenu 的 LocalizationSettings.InitializationOperation 先完成；
                // 之后才开始查询 SelectedLocale 并跟随玩家在主菜单切换语言。
                if (!_allowGameLocaleQuery && Time.frameCount >= 10 && Time.unscaledTime >= 0.5f)
                {
                    _allowGameLocaleQuery = true;
                    _cachedCode = null;
                }
                string lang = CurrentLanguage; // 语言变化时内部会调 ApplyManifest
                if (lang != _fontLang) _ = UiFont(); // 预先换好新语言字体
            }
            catch { }
        }

        // ---------------------------------------------------------------- ui font

        static Font _uiFont;
        static string _fontLang;
        static bool _fontFromGame;

        /// <summary>
        /// 当前语言下 legacy UI Text 用的游戏内置字体（能渲染该语言正文）。
        /// 游戏 FontLoader 的角色映射：zh → simplifiedChineseFont；ja → japaneseFont；ko → koreanFont；
        /// en / fr / de / es / pl / ru → 西文字体（notoSans 等）。这里带缺字校验 + 系统字体兜底，随语言切换自动重选。
        /// </summary>
        public static Font UiFont()
        {
            string lang = CurrentLanguage;
            // 上次只能用系统字体兜底、如今游戏字体已就绪 → 重选一次，换回游戏内置字体。
            if (_uiFont != null && _fontLang == lang && (_fontFromGame || FontLoader.Instance == null)) return _uiFont;

            Font f = null;
            try
            {
                FontLoader fl = FontLoader.Instance;
                if (fl != null)
                {
                    _fontFromGame = true;
                    if (lang == LangZh)
                    {
                        f = PickFont(fl.simplifiedChineseFont, '鱼')
                            ?? PickFont(fl.lubrifont, '鱼')
                            ?? PickFont(fl.notoSans, 'A')
                            ?? PickFont(fl.japaneseFont, 'あ');
                    }
                    else if (lang == "ja")
                    {
                        f = PickFont(fl.japaneseFont, 'あ')
                            ?? PickFont(fl.simplifiedChineseFont, '鱼')
                            ?? PickFont(fl.notoSans, 'A');
                    }
                    else if (lang == "ko")
                    {
                        // 韩语（翻译包新增的额外 locale）：用游戏 FontLoader 自带的韩文字体（Hangul 字形）
                        f = PickFont(fl.koreanFont, '한')
                            ?? PickFont(fl.notoSans, '한')
                            ?? PickFont(fl.notoSans_Normal, '한')
                            ?? PickFont(fl.simplifiedChineseFont, '한')
                            ?? AnySourceFont(fl.koreanFont)
                            ?? AnySourceFont(fl.notoSans);
                    }
                    else
                    {
                        char probe = ProbeChar(lang);
                        f = PickFont(fl.notoSans, probe)
                            ?? PickFont(fl.westernFont, probe)
                            ?? PickFont(fl.notoSans_Normal, probe)
                            ?? PickFont(fl.notoSerif, probe)
                            ?? PickFont(fl.lubrifont, probe)
                            ?? PickFont(fl.simplifiedChineseFont, probe)
                            ?? PickFont(fl.japaneseFont, probe);
                        if (f == null)
                        {
                            // 缺字校验全部不过时，仍优先用游戏西文字体源字体（notoSans），而不是直接掉到系统字体。
                            f = AnySourceFont(fl.notoSans) ?? AnySourceFont(fl.westernFont)
                                ?? AnySourceFont(fl.notoSans_Normal) ?? AnySourceFont(fl.lubrifont);
                        }
                    }
                }
            }
            catch { f = null; }
            if (f == null)
            {
                _fontFromGame = false;
                try
                {
                    f = Font.CreateDynamicFontFromOSFont(new[]
                    {
                        "Segoe UI", "Arial", "Microsoft YaHei UI", "Microsoft YaHei",
                        "Malgun Gothic", "Noto Sans KR",
                        "Yu Gothic UI", "Meiryo", "MS Gothic"
                    }, 22);
                }
                catch { f = null; }
            }
            if (f == null) { try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { } }
            if (f == null) { try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { } }
            _uiFont = f;
            _fontLang = lang;
            return _uiFont;
        }

        static char ProbeChar(string lang)
        {
            switch (lang)
            {
                case "ru": return 'Ж';
                case "pl": return 'ł';
                case "de": return 'ü';
                case "fr": return 'é';
                case "es": return 'ñ';
                case "ko": return '한';
                default: return 'A';
            }
        }

        static Font PickFont(TMP_FontAsset asset, char probe)
        {
            if (asset == null || asset.sourceFontFile == null) return null;
            Font f = asset.sourceFontFile;
            try { if (!f.HasCharacter(probe)) return null; }
            catch { return null; }
            return f;
        }

        static Font AnySourceFont(TMP_FontAsset asset)
        {
            return asset != null ? asset.sourceFontFile : null;
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>品级名：0 普通 … 5 棱彩 6 传说 7 畸变。</summary>
        public static string GradeName(int tier)
        {
            if (tier < 0) tier = 0;
            if (tier >= GradeCount) tier = GradeCount - 1;
            return T("grade." + tier);
        }

        static string FirstNonEmpty(params string[] vals)
        {
            for (int i = 0; i < vals.Length; i++)
            {
                if (!string.IsNullOrEmpty(vals[i])) return vals[i];
            }
            return "";
        }

        /// <summary>鱼名（显示用）：先查本地化键 fish.&lt;Id&gt;.name（随 CSV 分发，可被翻译包覆盖），缺键时回退 FishRecord 内置字段。</summary>
        public static string FishName(FishRecord f)
        {
            if (f == null) return "";
            string lang = CurrentLanguage;
            if (!string.IsNullOrEmpty(f.Id))
            {
                string val = LookupLocalizedKey("fish." + f.Id + ".name", lang, false);
                if (!string.IsNullOrEmpty(val)) return val;
            }
            switch (lang)
            {
                case LangZh: return FirstNonEmpty(f.Name, f.NameEn);
                case "ru": return FirstNonEmpty(f.NameRu, f.NameEn, f.Name);
                case "de": return FirstNonEmpty(f.NameDe, f.NameEn, f.Name);
                case "ja": return FirstNonEmpty(f.NameJa, f.NameEn, f.Name);
                case "fr": return FirstNonEmpty(f.NameFr, f.NameEn, f.Name);
                case "es": return FirstNonEmpty(f.NameEs, f.NameEn, f.Name);
                case "pl": return FirstNonEmpty(f.NamePl, f.NameEn, f.Name);
                default: return FirstNonEmpty(f.NameEn, f.Name);
            }
        }

        /// <summary>鱼的官方介绍（显示用）：先查本地化键 fish.&lt;Id&gt;.desc（随 CSV 分发，可被翻译包覆盖），缺键时回退 FishRecord 内置字段。</summary>
        public static string FishDesc(FishRecord f)
        {
            if (f == null) return "";
            string lang = CurrentLanguage;
            if (!string.IsNullOrEmpty(f.Id))
            {
                string val = LookupLocalizedKey("fish." + f.Id + ".desc", lang, false);
                if (!string.IsNullOrEmpty(val)) return val;
            }
            switch (lang)
            {
                case LangZh: return FirstNonEmpty(f.Desc, f.DescEn);
                case "ru": return FirstNonEmpty(f.DescRu, f.DescEn, f.Desc);
                case "de": return FirstNonEmpty(f.DescDe, f.DescEn, f.Desc);
                case "ja": return FirstNonEmpty(f.DescJa, f.DescEn, f.Desc);
                case "fr": return FirstNonEmpty(f.DescFr, f.DescEn, f.Desc);
                case "es": return FirstNonEmpty(f.DescEs, f.DescEn, f.Desc);
                case "pl": return FirstNonEmpty(f.DescPl, f.DescEn, f.Desc);
                default: return FirstNonEmpty(f.DescEn, f.Desc);
            }
        }

        /// <summary>鱼卵 / 胎生幼体名称："鳀鱼鱼卵" / "Anchovy Roe"；"锯鳐幼体" / "Sawfish Fry"。</summary>
        public static string RoeName(FishRecord f, bool fry)
        {
            return T(fry ? "roe.name.fry" : "roe.name.roe", FishName(f));
        }

        /// <summary>v3.11.44 鱼卵名称（带受精状态）：胎生幼体不分受精；卵生 "鳀鱼受精鱼卵" / "鳀鱼未受精鱼卵"。</summary>
        public static string RoeName(FishRecord f, bool fry, bool fertilized)
        {
            if (fry) return T("roe.name.fry", FishName(f));
            return T(fertilized ? "roe.name.fert" : "roe.name.unfert", FishName(f));
        }

        /// <summary>工具名（钓鱼竿 / 科技鱼箱）。</summary>
        public static string ToolName(ToolData.ToolDef def)
        {
            if (def == null) return "";
            return T("tool.name." + def.Id);
        }

        /// <summary>特色肉块名称：中文 "小蟹肉"，英文 "Small Crab Meat"。</summary>
        public static string MeatName(MeatDef d)
        {
            if (d == null) return "";
            string cat = T("meat." + d.CategoryKey + ".name");
            if (string.IsNullOrEmpty(d.SizeKey)) return cat;
            return T("meat.compose", T("meat.size." + d.SizeKey), cat);
        }

        public static string MeatDesc(MeatDef d)
        {
            if (d == null) return "";
            return T("meat." + d.CategoryKey + ".desc");
        }

        /// <summary>活动时段短标签（鱼描述里的 白昼/黑夜/昼夜/未知）。</summary>
        public static string ActiveShort(string active)
        {
            switch (active)
            {
                case "day": return T("active.short.day");
                case "night": return T("active.short.night");
                case "both": return T("active.short.both");
                default: return T("active.short.unknown");
            }
        }

        /// <summary>图鉴里的活动时段标签（白昼活跃 / 黑夜活跃 / 昼夜活跃 / ？？？）。</summary>
        public static string ActiveCodexLabel(string active)
        {
            switch (active)
            {
                case "day": return T("codex.active.day");
                case "night": return T("codex.active.night");
                case "both": return T("codex.active.both");
                default: return T("common.locked");
            }
        }
    }

    /// <summary>常驻语言切换监视器：游戏主菜单换成别的语言后，mod 的 manifest 名称/简介与字体立刻跟随。</summary>
    public sealed class DredgeFishingLocaleWatcher : MonoBehaviour
    {
        private void Update()
        {
            Loc.Tick();
        }
    }
}