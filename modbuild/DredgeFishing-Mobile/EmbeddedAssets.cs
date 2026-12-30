using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.9 单 DLL 内嵌资源：全部 460 张贴图与 8 份本地化 CSV 编译进 DredgeFishing.dll。
    ///
    /// 背景：创意工坊订阅的模组目录只加载 manifest + DLL（+ preview）即可工作，
    /// 不需要额外扫描散装的 Textures/ 与 Localization/ 子目录，单 DLL 分发更省心。
    ///
    /// 做法：在 IMod.Init（比 ModLoader.LoadModAssets 更早）把内嵌资源直接写进 LoadedMod 的
    /// Sprites / PaperSprites / Textures / Localization；后续原版 ItemArt 与 mod 自身的
    /// LoadUiSprite / LoadSceneTexture / LoadShowcaseSprite / LoadItemSprite / Loc 全部能命中。
    /// 资源名（MSBuild 默认 LogicalName）：DredgeFishing.EmbeddedAssets.Textures.Items.&lt;key&gt;.png 等。
    /// v3.11.57：8 份 CSV 同时以 loose 文件放在模组目录 Localization/（ModLoader.LoadLocalization 载入，
    /// 供 ModHelper.GetLocalized 与第三方翻译包读取）；内嵌表只做单 DLL 兜底，且不再覆盖磁盘载入的词典。
    /// </summary>
    internal static class EmbeddedAssets
    {
        private const string Marker = "EmbeddedAssets.";
        private const string TexturesMarker = "Textures.";
        private const string LocalizationMarker = "Localization.";
        private const string PngExt = ".png";

        // v3.29.3 修复：缺少 "Blessings" 导致 Textures/Blessings/bless_*.png 没进 _relResources，
        // LoadBytes 返回 null，邪神赐福卡牌图标在 UI 里渲染成白色方块。
        private static readonly string[] SubFolders = { "Items", "Paper", "UI", "Scene", "Showcase", "TankFish", "Achievements", "Blessings" };

        private static Assembly _asm;
        private static bool _indexed;
        private static bool _spritesDone;
        private static bool _csvDone;

        // key -> resource name
        private static readonly Dictionary<string, string> _itemResources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _paperResources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> _rootResources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // 相对路径（Textures/Items/x.png 等） -> resource name
        private static readonly Dictionary<string, string> _relResources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // lang -> resource name
        private static readonly Dictionary<string, string> _csvResources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static Assembly Asm
        {
            get
            {
                if (_asm == null) _asm = Assembly.GetExecutingAssembly();
                return _asm;
            }
        }

        private static GameObject _watcherGo;

        /// <summary>
        /// ModLoader 在调用 Init 之后才把 LoadedMod 加进 ModLoader.Mods，所以 Init 当下找不到自己；
        /// 这里挂一个常驻每帧重试的监听器，LoadedMod 一出现就完成内嵌贴图注册并应用格子 PPU。
        /// </summary>
        public static void InstallWatcher()
        {
            try
            {
                if (_watcherGo != null) return;
                _watcherGo = new GameObject("DredgeFishing Embedded Asset Watcher");
                UnityEngine.Object.DontDestroyOnLoad(_watcherGo);
                _watcherGo.AddComponent<DredgeFishingEmbeddedWatcher>();
            }
            catch { _watcherGo = null; }
        }

        /// <summary>在 Init / 游戏读档时调用；可重复调用，直到成功写入 LoadedMod 为止。</summary>
        public static void EnsureLoaded()
        {
            BuildIndex();
            LoadedMod loaded = FindSelfMod();
            if (loaded == null) return;

            if (!_csvDone)
            {
                if (RegisterLocalization(loaded)) _csvDone = true;
            }
            if (!_spritesDone)
            {
                // [mobile] 移植版 ModLoader 已从散装 Textures/ 载入贴图时，保留它用 AOT 创建的
                // Sprite / Texture，不再用内嵌贴图覆盖（解释执行下自建 Sprite 在玩家 APK 上会显示成「?」）。
                bool looseLoaded = (loaded.Sprites != null && loaded.Sprites.Count > 0)
                    || (loaded.PaperSprites != null && loaded.PaperSprites.Count > 0)
                    || (loaded.Textures != null && loaded.Textures.Count > 0);
                if (looseLoaded || RegisterSprites(loaded)) _spritesDone = true;
            }
        }

        public static bool IsReady
        {
            get { return _spritesDone && _csvDone; }
        }

        private static LoadedMod FindSelfMod()
        {
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods == null) return null;
                for (int i = 0; i < mods.Count; i++)
                {
                    LoadedMod m = mods[i];
                    if (m != null && m.Manifest != null && m.Manifest.ID == DredgeFishingMod.ModId) return m;
                }
            }
            catch { }
            return null;
        }

        // ------------------------------------------------------------ index

        private static void BuildIndex()
        {
            if (_indexed) return;
            _indexed = true;
            try
            {
                string[] names = Asm.GetManifestResourceNames();
                for (int i = 0; i < names.Length; i++)
                {
                    string res = names[i];
                    int mi = res.IndexOf(Marker, StringComparison.OrdinalIgnoreCase);
                    if (mi < 0) continue;
                    string rel = res.Substring(mi + Marker.Length); // Textures.Items.xxx.png / Localization.zh.csv

                    if (rel.StartsWith(LocalizationMarker, StringComparison.OrdinalIgnoreCase))
                    {
                        string file = rel.Substring(LocalizationMarker.Length);
                        if (!file.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) continue;
                        string lang = file.Substring(0, file.Length - 4);
                        _csvResources[lang] = res;
                        continue;
                    }

                    if (!rel.StartsWith(TexturesMarker, StringComparison.OrdinalIgnoreCase)) continue;
                    string sub = rel.Substring(TexturesMarker.Length);

                    string folder = "";
                    string filePart = sub;
                    for (int f = 0; f < SubFolders.Length; f++)
                    {
                        string prefix = SubFolders[f] + ".";
                        if (sub.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                        {
                            folder = SubFolders[f];
                            filePart = sub.Substring(prefix.Length);
                            break;
                        }
                    }
                    if (!filePart.EndsWith(PngExt, StringComparison.OrdinalIgnoreCase)) continue;

                    string relPath = folder.Length == 0
                        ? "Textures/" + filePart
                        : "Textures/" + folder + "/" + filePart;
                    _relResources[relPath] = res;

                    string key = filePart.Substring(0, filePart.Length - PngExt.Length);
                    if (folder == "Items") _itemResources[key] = res;
                    else if (folder == "Paper") _paperResources[key] = res;
                    else if (folder.Length == 0) _rootResources[key] = res;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] embedded index failed: " + e.Message);
            }
        }

        // ------------------------------------------------------------ public byte access

        /// <summary>读取内嵌音频（EmbeddedAssets/Audio/*.wav）原始字节；fileName 形如 "chest_creak.wav"。</summary>
        public static byte[] LoadAudioBytes(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            try
            {
                string[] names = Asm.GetManifestResourceNames();
                string suffix = ".Audio." + fileName.Replace('\\', '/').Replace('/', '.');
                for (int i = 0; i < names.Length; i++)
                {
                    if (names[i].EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                        return ReadResource(names[i]);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] embedded audio load failed (" + fileName + "): " + e.Message);
            }
            return null;
        }

        /// <summary>读取内嵌贴图原始字节；relPath 形如 "Textures/UI/tank_bg.png"（相对 mod 目录、'/' 分隔）。</summary>
        public static byte[] LoadBytes(string relPath)
        {
            if (string.IsNullOrEmpty(relPath)) return null;
            BuildIndex();
            string normalized = relPath.Replace('\\', '/');
            string res;
            if (!_relResources.TryGetValue(normalized, out res)) return null;
            return ReadResource(res);
        }

        public static Dictionary<string, string> LoadLocalizationCsv(string lang)
        {
            if (string.IsNullOrEmpty(lang)) return null;
            BuildIndex();
            string res;
            if (!_csvResources.TryGetValue(lang, out res)) return null;
            string text = ReadResourceText(res);
            if (string.IsNullOrEmpty(text)) return null;
            return Loc.ParseCsvLines(text);
        }

        // ------------------------------------------------------------ registration

        private static bool RegisterLocalization(LoadedMod loaded)
        {
            bool ok = false;
            foreach (KeyValuePair<string, string> kv in _csvResources)
            {
                try
                {
                    // v3.11.57：模组目录已有 loose Localization/<lang>.csv 时 ModLoader 已把它载入 loaded.Localization
                    // （翻译包也以这份词典为准）。内嵌表只做单 DLL 分发兜底，不能覆盖磁盘载入的词典。
                    if (loaded.Localization != null)
                    {
                        Dictionary<string, string> existing;
                        if (loaded.Localization.TryGetValue(kv.Key, out existing) && existing != null && existing.Count > 0)
                        {
                            ok = true;
                            continue;
                        }
                    }
                    Dictionary<string, string> dict = LoadLocalizationCsv(kv.Key);
                    if (dict == null || dict.Count == 0) continue;
                    if (loaded.Localization == null)
                        loaded.Localization = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
                    loaded.Localization[kv.Key] = dict;
                    ok = true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] embedded csv failed (" + kv.Key + "): " + e.Message);
                }
            }
            return ok;
        }

        private static bool RegisterSprites(LoadedMod loaded)
        {
            if (_itemResources.Count == 0 && _paperResources.Count == 0 && _rootResources.Count == 0) return false;
            int items = 0, paper = 0, root = 0;

            foreach (KeyValuePair<string, string> kv in _itemResources)
            {
                try
                {
                    byte[] bytes = ReadResource(kv.Value);
                    if (bytes == null) continue;
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(tex, bytes, false))
                    {
                        UnityEngine.Object.Destroy(tex);
                        continue;
                    }
                    tex.name = "dredge_item_" + kv.Key;
                    tex.filterMode = FilterMode.Point;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.Apply(false, false);
                    Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    sp.name = kv.Key;
                    loaded.Sprites[kv.Key] = sp;
                    items++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] embedded item sprite failed (" + kv.Key + "): " + e.Message);
                }
            }

            foreach (KeyValuePair<string, string> kv in _paperResources)
            {
                try
                {
                    byte[] bytes = ReadResource(kv.Value);
                    if (bytes == null) continue;
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!ImageConversion.LoadImage(tex, bytes, false))
                    {
                        UnityEngine.Object.Destroy(tex);
                        continue;
                    }
                    tex.name = "dredge_paper_" + kv.Key;
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    tex.Apply(false, true);
                    Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    sp.name = kv.Key;
                    loaded.PaperSprites[kv.Key] = sp;
                    loaded.Textures["Paper/" + kv.Key] = tex;
                    paper++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] embedded paper sprite failed (" + kv.Key + "): " + e.Message);
                }
            }

            foreach (KeyValuePair<string, string> kv in _rootResources)
            {
                try
                {
                    byte[] bytes = ReadResource(kv.Value);
                    if (bytes == null) continue;
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (!ImageConversion.LoadImage(tex, bytes, false))
                    {
                        UnityEngine.Object.Destroy(tex);
                        continue;
                    }
                    tex.name = "dredge_root_" + kv.Key;
                    loaded.Textures[kv.Key] = tex;
                    root++;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] embedded root texture failed (" + kv.Key + "): " + e.Message);
                }
            }

            Debug.Log("[DredgeFishing] embedded assets registered: itemSprites=" + items +
                      " paperSprites=" + paper + " rootTextures=" + root +
                      " csv=" + _csvResources.Count);
            return items > 0 || paper > 0 || root > 0;
        }

        // ------------------------------------------------------------ raw IO

        private static byte[] ReadResource(string name)
        {
            try
            {
                using (Stream s = Asm.GetManifestResourceStream(name))
                {
                    if (s == null) return null;
                    long len = s.Length;
                    byte[] buf = new byte[len];
                    int off = 0;
                    while (off < buf.Length)
                    {
                        int n = s.Read(buf, off, buf.Length - off);
                        if (n <= 0) break;
                        off += n;
                    }
                    if (off != buf.Length) Array.Resize(ref buf, off);
                    return buf;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] embedded resource read failed (" + name + "): " + e.Message);
                return null;
            }
        }

        private static string ReadResourceText(string name)
        {
            byte[] b = ReadResource(name);
            if (b == null) return null;
            try { return Encoding.UTF8.GetString(b); }
            catch { return null; }
        }
    }

    /// <summary>首帧起重试内嵌资源注册（等 LoadedMod 入表），成功后自毁。</summary>
    public sealed class DredgeFishingEmbeddedWatcher : MonoBehaviour
    {
        private void Update()
        {
            if (EmbeddedAssets.IsReady)
            {
                Destroy(gameObject);
                return;
            }
            EmbeddedAssets.EnsureLoaded();
            if (EmbeddedAssets.IsReady)
            {
                try { DredgeFishingMod.EnsureSpritePPU(); } catch { }
                Destroy(gameObject);
            }
        }
    }
}