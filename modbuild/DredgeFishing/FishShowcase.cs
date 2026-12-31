using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

namespace DredgeFishing
{
    // 钓获鱼的单件聚焦展示弹窗（v2.0 全量重做：抽奖式版式 + 全动态特效；v2.1 只重做背后光效，UI 版式保持不变；
    // v2.5 畸变档背景特效重做为「深渊召唤」：透视魔法阵缓缓旋转 + 触手自下而上乱舞 + 底部魔雾；
    // v2.7 棱彩/畸变改用预渲染 PNG 贴图舞台；v2.8 其余六档（0-4/6）全部改为主题 PNG 贴图舞台，畸形入场去掉触手只留帷幕撕开）。
    // v2.10.1：整个展示界面缩小到 80%（参考分辨率 1200×760 → 1500×950），取消自动关闭，展示一直停留到玩家自己点「确定」。
    // v2.10.2：再缩到 70%（参考分辨率 1200×760 → 1714×1086），1080p 下面板约 1165×739 像素；鱼贴图改为 DREDGE 原图 128px/格。
    // 设计要点：
    //  1. 不再使用任何烘焙静态底图：所有光效贴图（辉光 / 光环 / 珠链环 / 刻度环 / 双弧环 / 神光射线 /
    //     星芒 / 彗星尾 / 镜头光斑 / 菱形晶石 / 九宫圆角面板 / 斜切缎带 / 扫光带 / 暗角）全部由 ShowcaseSprites
    //     在运行时用代码生成，所有运动（三层神光、三层光环、地面涟漪、粒子母题、揭示冲击波、
    //     光柱、扫光、浮动、呼吸）均由 Update 每帧驱动 —— 八档背后光环全部是动态的。
    //  2. 版式按网游抽奖结算风格排布（面板 1040×660，以面板中心为原点，y 向上）：
    //       顶部品级缎带 线—◆—品级—◆—线          y = +292
    //       鱼名（大号粗体 + 描边 + 投影）          y = +252
    //       稀有度菱形（数量 = 档位+1，逐个弹出+流光） y = +216
    //       中央舞台：主光晕 / 三层神光 / 珠链外环 / 刻度环 / 双弧流光环 / 主环(带辉晕) /
    //                 内弧环 / 核心细环 / 地面柔光+镜头光斑+透视涟漪 / 揭示光柱 / 主角 / 星芒 / 母题
    //       左上角 新发现 / 已发现 斜切徽章（新发现带扫光）
    //       信息条：标价 / 掉落概率 两枚圆角胶囊     y = -224
    //       居中大号“确定”按钮（扫光 + 呼吸辉光 + 悬停/按压）y = -286
    public static class FishShowcase
    {
        private static GameObject _current;

        public static void Present(GameItem item, FishRecord f, bool trophy=false)
        {
            if (item == null || f == null) return;
            try
            {
                if (_current != null) UnityEngine.Object.Destroy(_current);

                // 「新发现」按当前存档的图鉴记录判定：调用前 RecordCatchToCodex 已把本次捕获登记进图鉴，
                // 所以累计次数 <= 1 就是本存档第一次钓到（不再用全局跨存档的 discoveredFish）。
                bool isNew = CodexBook.CountOf(f.Id) <= 1;

                GameObject go = new GameObject("DredgeFishing Fish Showcase");
                FishShowcaseController comp = go.AddComponent<FishShowcaseController>();
                comp.Trophy=trophy;
                comp.Configure(item, f, isNew);
                _current = go;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] showcase open failed: " + e.Message);
            }
        }

        // 所有钓获鱼都进展示；低档位时长更短、特效更简。
        public static bool ShouldShowcase(FishRecord f)
        {
            return f != null;
        }

        // 银河钓场钩到的原版杂物（垃圾 / 金属零件等，v3.1）：
        // 不进图鉴、没有品级标签，固定按「普通」（第 0 档）特效展示，图标取原版图集。
        public static void PresentVanillaJunk(GameItem item)
        {
            if (item == null) return;
            Sprite icon = null;
            string name = null;
            long value = 0L;
            try { icon = SeaChests.LoadItemIcon(item); } catch { }
            try { name = item.GetDisplayName(); } catch { }
            try { value = item.unitValue; } catch { }
            PresentVanillaJunk(icon, name, value);
        }

        // 可堆叠杂物入包时可能被并进已有堆叠、新生成的那件随即销毁，所以这里只收已缓存好的图标 / 名称 / 标价。
        public static void PresentVanillaJunk(Sprite icon, string displayName, long value)
        {
            if (string.IsNullOrEmpty(displayName)) return;
            try
            {
                if (_current != null) UnityEngine.Object.Destroy(_current);

                // 合成一条只用于展示（名称 / 标价 / 图标）的临时记录，不写进图鉴。
                FishRecord fake = new FishRecord
                {
                    Id = displayName,
                    Name = displayName,
                    NameEn = displayName,
                    Desc = "",
                    DescEn = "",
                    W = 1,
                    H = 1,
                    Mask = "1",
                    Value = value,
                    Weight = 0,
                    Aberration = false,
                    Sprite = displayName
                };

                GameObject go = new GameObject("DredgeFishing Fish Showcase");
                FishShowcaseController comp = go.AddComponent<FishShowcaseController>();
                comp.ConfigureVanillaJunk(icon, fake, value);
                _current = go;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] showcase open failed: " + e.Message);
            }
        }

        // 特殊藏品（深空遗珍，v3.6）：不进图鉴、不显示新发现徽章，按各自品级做聚焦展示，
        // 掉落概率按「宝箱 / 金钥判定后 × 权重占比」的两位小数百分比文本传入。
        public static void PresentTreasure(Sprite icon, string displayName, long value, int tier, string dropText)
        {
            if (string.IsNullOrEmpty(displayName)) return;
            try
            {
                if (_current != null) UnityEngine.Object.Destroy(_current);

                FishRecord fake = new FishRecord
                {
                    Id = displayName,
                    Name = displayName,
                    NameEn = displayName,
                    Desc = "",
                    DescEn = "",
                    W = 1,
                    H = 1,
                    Mask = "1",
                    Value = value,
                    Weight = 0,
                    Aberration = false,
                    Sprite = displayName
                };

                GameObject go = new GameObject("DredgeFishing Fish Showcase");
                FishShowcaseController comp = go.AddComponent<FishShowcaseController>();
                comp.ConfigureTreasure(icon, fake, value, tier, dropText);
                _current = go;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] showcase open failed: " + e.Message);
            }
        }

        // 品级定级（v2.11.3）：钓获时现场掷定并写入 DREDGE_GRADE_TAG —— 同一鱼种七个品级皆可出现；
        // 畸变变种固定第 8 档。旧存档里没有标签的鱼退回按标价/占格估档，且不再落进畸变档。
        public static int ComputeTier(GameItem item, FishRecord f)
        {
            if (f == null) return 0;
            if (f.Aberration) return 7;
            if (item != null)
            {
                try
                {
                    if (item.IsTag(DredgeFishingMod.GradeTag))
                    {
                        int g = item.GetTagReadonly(DredgeFishingMod.GradeTag).GetInt();
                        if (g >= 0 && g <= 6) return g;
                    }
                }
                catch { }
            }
            long price = item != null && item.unitValue > 0L ? item.unitValue : f.Value;
            int tier = ShowcaseStyle.FeedbackTier(price);
            int footprint = Math.Max(1, f.SizeCells > 0 ? f.SizeCells : f.W * f.H);
            if (footprint >= 6) tier = Math.Max(tier, 5);
            else if (footprint >= 3) tier = Math.Max(tier, 3);
            return Math.Max(0, Math.Min(6, tier));
        }
    }

    internal enum ShowcaseMotif
    {
        Halo, Motes, Orbits, Shards, Stars, Ribbons, HaloGold, Tentacle
    }

    // 八档反馈样式（配色/音高移植自开箱时刻 ValueStyle）。
    internal sealed class ShowcaseStyle
    {
        public readonly int ColorRgb;
        public readonly ShowcaseMotif Motif;
        public readonly int Particles;
        public readonly float Pop;
        public readonly double Pitch;
        // 原自动关闭时长（v2.10.1 起已取消自动关闭，仅保留字段与数据）。
        public readonly double Duration;
        // 合成音效片段长度（与开箱时刻 FeedbackSynthesis 原版一致）。
        public readonly double ClipSeconds;

        private static readonly ShowcaseStyle[] Styles = new ShowcaseStyle[8]
        {
            // 0 普通（白）：极简光环，短展示
            new ShowcaseStyle(11123652, ShowcaseMotif.Halo, 8, 0.22f, 392.0, 0.9, 0.24),
            // 1 良好（青）
            new ShowcaseStyle(9232064, ShowcaseMotif.Motes, 12, 0.25f, 440.0, 1.2, 0.30),
            // 2 精良（蓝）
            new ShowcaseStyle(8044019, ShowcaseMotif.Orbits, 22, 0.28f, 493.88, 1.5, 0.34),
            // 3 珍稀（紫，畸变保底档）
            new ShowcaseStyle(12886260, ShowcaseMotif.Shards, 14, 0.31f, 523.25, 1.9, 0.40),
            // 4 稀有（粉）
            new ShowcaseStyle(15768782, ShowcaseMotif.Stars, 18, 0.34f, 587.33, 2.2, 0.46),
            // 5 棱彩：v2.7 全息彩虹环系（银冰蓝底色 #CCE8FF，突出红橙黄绿青蓝紫彩虹彩度）
            new ShowcaseStyle(13428991, ShowcaseMotif.Ribbons, 48, 0.37f, 659.25, 2.6, 0.54),
            // 6 传说：金辉光环（金环王冠 + 上浮金粒）
            new ShowcaseStyle(16765517, ShowcaseMotif.HaloGold, 32, 0.40f, 783.99, 3.0, 0.65),
            // 7 畸变（紫档）：暗黑触手乱舞（8 条 × 6 段，尖端紫荧光）
            new ShowcaseStyle(10116351, ShowcaseMotif.Tentacle, 48, 0.52f, 1046.5, 3.4, 1.15)
        };

        public Color Tint
        {
            get
            {
                return new Color(
                    (float)((ColorRgb >> 16) & 0xFF) / 255f,
                    (float)((ColorRgb >> 8) & 0xFF) / 255f,
                    (float)(ColorRgb & 0xFF) / 255f);
            }
        }

        private ShowcaseStyle(int color, ShowcaseMotif motif, int particles, float pop, double pitch, double duration, double clipSeconds)
        {
            ColorRgb = color; Motif = motif; Particles = particles; Pop = pop; Pitch = pitch;
            Duration = duration; ClipSeconds = clipSeconds;
        }

        public static ShowcaseStyle ForTier(int tier)
        {
            return Styles[Math.Max(0, Math.Min(7, tier))];
        }

        // 档位换算（移植自 RewardMath.FeedbackTier）。
        public static int FeedbackTier(long value)
        {
            if (value >= 500L) return 7;
            return (int)(Math.Min(300L, Math.Max(0L, value)) / 50);
        }
    }

    // 合成反馈音效（移植自开箱时刻 FeedbackSynthesis / RevealAudio）。
    internal static class ShowcaseSynth
    {
        public const int SampleRate = 44100;

        public static AudioClip Reveal(int tier)
        {
            tier = Math.Max(0, Math.Min(7, tier));
            ShowcaseStyle style = ShowcaseStyle.ForTier(tier);
            double root = style.Pitch;
            int level = tier;
            float[] samples = Render(style.ClipSeconds, t =>
            {
                double whoosh = Math.Sin(Math.PI * 2.0 * (110.0 * t - 48.0 * t * t)) * Math.Exp(-t * 48.0) * 0.34;
                return whoosh + level switch
                {
                    0 => Note(t, root, 20.0) * 0.48,
                    1 => Note(t, root, 16.0) * 0.43 + Note(t - 0.065, root * 1.25, 18.0) * 0.35,
                    2 => Note(t, root, 15.0) * 0.40 + Note(t - 0.045, root * 1.5, 13.0) * 0.38
                         + Math.Sin(t * root * Math.PI * 4.01) * Math.Exp(-t * 25.0) * 0.08,
                    3 => Note(t, root, 13.0) * 0.38 + Note(t - 0.055, root * 1.25, 14.0) * 0.31
                         + Note(t - 0.11, root * 1.5, 12.0) * 0.34,
                    4 => Note(t, root, 13.0) * 0.34 + Note(t - 0.04, root * 4.0 / 3.0, 15.0) * 0.28
                         + Note(t - 0.095, root * 1.5, 13.0) * 0.29 + Note(t - 0.15, root * 2.0, 11.0) * 0.35,
                    5 => Note(t, root * 0.5, 14.0) * 0.30 + Note(t, root, 10.0) * 0.32
                         + Note(t - 0.05, root * 1.25, 11.0) * 0.27 + Note(t - 0.10, root * 1.5, 10.0) * 0.26
                         + Note(t - 0.17, root * 2.0, 9.0) * 0.35,
                    7 => Note(t, root * 0.25, 5.0) * 0.30 + Note(t, root, 5.0) * 0.32
                         + Note(t - 0.12, root * 1.25, 6.0) * 0.28 + Note(t - 0.24, root * 1.5, 5.0) * 0.30
                         + Note(t - 0.36, root * 2.0, 4.0) * 0.28,
                    _ => Note(t, root * 0.5, 12.0) * 0.24 + Note(t, root, 9.0) * 0.31
                         + Note(t - 0.04, root * 1.25, 10.0) * 0.25 + Note(t - 0.09, root * 1.5, 9.0) * 0.26
                         + Note(t - 0.15, root * 2.0, 8.0) * 0.30 + Note(t - 0.23, root * 3.0, 9.0) * 0.27
                };
            });
            return CreateClip("Reveal " + tier, samples);
        }

        private static double Note(double t, double frequency, double decay)
        {
            if (t < 0.0) return 0.0;
            double n = Math.PI * 2.0 * frequency * t;
            return (Math.Sin(n) + Math.Sin(n * 2.0) * 0.2 + Math.Sin(n * 3.005) * 0.07)
                * (1.0 - Math.Exp(-t * 380.0)) * Math.Exp(-t * decay);
        }

        private static readonly System.Collections.Generic.Dictionary<string,float[]> _creakSamples = new System.Collections.Generic.Dictionary<string,float[]>();

        // 内嵌的中世纪木门吱呀音（EmbeddedAssets/Audio/chest_creak.wav）：所有材质宝箱统一使用。
        // 以 16-bit PCM WAV 原始字节内嵌进 DLL，运行时解码成单声道浮点采样，避免外部文件依赖。
        private static float[] LoadChestCreakSamples(string fileName)
        {
            if (_creakSamples.TryGetValue(fileName, out var cached)) return cached;
            try
            {
                byte[] bytes = EmbeddedAssets.LoadAudioBytes(fileName);
                if (bytes == null || bytes.Length < 44) return null;
                if (bytes[0] != (byte)'R' || bytes[1] != (byte)'I' || bytes[2] != (byte)'F' || bytes[3] != (byte)'F') return null;
                int pos = 12;
                int channels = 0, sampleRate = 0, bits = 0, format = 0;
                int dataPos = -1, dataLen = 0;
                while (pos + 8 <= bytes.Length)
                {
                    string id = "" + (char)bytes[pos] + (char)bytes[pos + 1] + (char)bytes[pos + 2] + (char)bytes[pos + 3];
                    int size = BitConverter.ToInt32(bytes, pos + 4);
                    int body = pos + 8;
                    if (size < 0) break;
                    if (id == "fmt " && body + 16 <= bytes.Length)
                    {
                        format = BitConverter.ToInt16(bytes, body);
                        channels = BitConverter.ToInt16(bytes, body + 2);
                        sampleRate = BitConverter.ToInt32(bytes, body + 4);
                        bits = BitConverter.ToInt16(bytes, body + 14);
                    }
                    else if (id == "data")
                    {
                        dataPos = body;
                        dataLen = Math.Min(size, bytes.Length - body);
                        break;
                    }
                    pos = body + size + (size & 1);
                }
                if (format != 1 || bits != 16 || channels <= 0 || sampleRate <= 0 || dataPos < 0 || dataLen < 2)
                    return null;
                int frames = dataLen / (2 * channels);
                float[] mono = new float[frames];
                int p = dataPos;
                for (int i = 0; i < frames; i++)
                {
                    float sum = 0f;
                    for (int c = 0; c < channels; c++)
                    {
                        short v = (short)(bytes[p] | (bytes[p + 1] << 8));
                        sum += v / 32768f;
                        p += 2;
                    }
                    mono[i] = sum / channels;
                }
                _creakSamples[fileName] = mono;
                return mono;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] chest creak wav decode failed: " + e.Message);
                return null;
            }

        }

        // 开箱音效：v3.11.21 起全部材质统一播放中世纪木门吱呀声（内嵌 WAV）。
        // 仅当内嵌音频缺失时退回旧的程序合成木箱声，保证永远不会静音。
        public static AudioClip ChestOpen(string kind)
        {
            string k = kind == "stone" || kind == "silver" || kind == "gold" || kind == "aberrant" ? kind : "wood";
            float[] creak = LoadChestCreakSamples("chest_open_" + k + ".wav") ?? LoadChestCreakSamples("chest_creak.wav");
            if (creak != null && creak.Length > 0)
            {
                AudioClip clip = AudioClip.Create("Crate Reveal / " + k, creak.Length, 1, SampleRate, false);
                clip.SetData(creak, 0);
                return clip;
            }
            return ChestOpenLegacy("wood");
        }

        private static AudioClip ChestOpenLegacy(string kind)
        {
            string k = string.IsNullOrEmpty(kind) ? "wood" : kind.ToLowerInvariant();
            double seconds;
            int seed;
            switch (k)
            {
                case "stone": seconds = 0.92; seed = 137; break;
                case "silver": seconds = 0.78; seed = 271; break;
                case "gold": seconds = 0.92; seed = 409; break;
                default: k = "wood"; seconds = 0.78; seed = 97; break;
            }
            int n = (int)(SampleRate * seconds);
            float[] samples = new float[n];
            for (int i = 0; i < n; i++)
            {
                double t = i / (double)SampleRate;
                double envelope = Math.Min(1.0, i / 88.0) * Math.Min(1.0, (n - 1 - i) / 1600.0);
                double w;
                double gain;
                if (k == "stone") { w = StoneChestWave(i, t); gain = 0.95; }
                else if (k == "silver") { w = IronChestWave(i, t, seed); gain = 1.35; }
                else if (k == "gold") { w = GoldChestWave(i, t, seed); gain = 1.45; }
                else { w = WoodChestWave(i, t, seed); gain = 1.05; }
                samples[i] = (float)(Math.Tanh(w * gain) * 0.86 * envelope);
            }
            return CreateClip("Chest " + k, samples);
        }

        private static double SampleHash(int i, int seed)
        {
            unchecked
            {
                uint x = (uint)(i * 747796405 + seed * 289133645);
                x ^= x >> 15;
                x *= 2246822519u;
                x ^= x >> 13;
                x *= 3266489917u;
                x ^= x >> 16;
                return (x & 0xFFFFFFu) / 8388607.5 - 1.0;
            }
        }

        private static double SmoothNoise(int i, int seed, int span)
        {
            double sum = 0.0, weightSum = 0.0;
            for (int k = -span; k <= span; k++)
            {
                double weight = 1.0 - Math.Abs(k) / (double)(span + 1);
                sum += SampleHash(i + k, seed) * weight;
                weightSum += weight;
            }
            return sum / weightSum;
        }

        private static double MetalRing(double t, double bright, double decay)
        {
            if (t < 0.0) return 0.0;
            double p = Math.PI * 2.0 * t;
            double body = Math.Sin(p * 286.0) * 0.34 + Math.Sin(p * 431.0) * 0.26
                + Math.Sin(p * 742.0) * 0.22 + Math.Sin(p * 1187.0) * 0.16
                + Math.Sin(p * 1831.0) * bright * 0.10 + Math.Sin(p * 2647.0) * bright * 0.06;
            return body * Math.Exp(-t * decay) * 0.64 * (1.0 - Math.Exp(-t * 900.0));
        }

        private static double WoodChestWave(int i, double t, int seed)
        {
            // 木板开盖的闷响
            double thump = Math.Sin(Math.PI * 2.0 * (88.0 * t + 22.0 * t * t)) * Math.Exp(-t * 28.0) * 0.34;
            double creak = 0.0;
            // 两段木板/铰链嘎吱（stick-slip 摩擦音）
            for (int b = 0; b < 2; b++)
            {
                double start = b == 0 ? 0.055 : 0.36;
                double dur = b == 0 ? 0.25 : 0.30;
                double u = (t - start) / dur;
                if (u <= 0.0 || u >= 1.0) continue;
                double baseF = b == 0 ? 132.0 : 178.0;
                double f = baseF + (b == 0 ? 86.0 : 58.0) * Math.Sin(u * Math.PI * 0.92) + 11.0 * Math.Sin(u * 42.0);
                double ph = Math.PI * 2.0 * f * (t - start) + 0.9 * Math.Sin(Math.PI * 2.0 * 9.0 * t + b * 1.7);
                double tone = Math.Sin(ph) + 0.46 * Math.Sin(2.02 * ph) + 0.28 * Math.Sin(3.03 * ph) + 0.16 * Math.Sin(4.05 * ph);
                double grain = 0.58 + 0.42 * Math.Sin(Math.PI * 2.0 * (38.0 + 20.0 * u) * t + b * 0.8);
                grain = Math.Pow(Math.Max(0.0, grain), 1.4);
                double env = Math.Pow(Math.Sin(u * Math.PI), 0.62);
                creak += tone * grain * env * (b == 0 ? 0.30 : 0.26);
            }
            // 木头纤维的细碎摩擦
            double rub = SmoothNoise(i, seed, 4) * 1.8 * Math.Max(0.0, Math.Sin((t - 0.04) / 0.62 * Math.PI)) * 0.10;
            // 箱盖掀起到位的木质轻磕
            double stopT = t - 0.60;
            double stop = stopT < 0.0 ? 0.0 : Math.Sin(Math.PI * 2.0 * 71.0 * stopT) * Math.Exp(-stopT * 30.0) * 0.28;
            return thump + creak + rub + stop;
        }

        private static double StoneChestWave(int i, double t)
        {
            // 沉重石盖的闷响
            double hitT = t - 0.025;
            double hit = hitT < 0.0 ? 0.0 : Math.Sin(Math.PI * 2.0 * (43.0 * hitT + 12.0 * hitT * hitT)) * Math.Exp(-hitT * 12.5) * 0.62;
            // 石板摩擦：重低通噪声 + 低频隆隆
            double slideEnv = Math.Min(1.0, Math.Max(0.0, (t - 0.02) / 0.12)) * Math.Min(1.0, Math.Max(0.0, (0.76 - t) / 0.20));
            double slide = SmoothNoise(i, 137, 22) * 3.4 * slideEnv * 0.42;
            double grit = SmoothNoise(i, 141, 12) * 2.6 * Math.Max(0.0, Math.Sin(Math.Max(0.0, t - 0.05) / 0.62 * Math.PI)) * 0.09;
            double sub = (Math.Sin(Math.PI * 2.0 * 38.0 * t) * 0.6 + Math.Sin(Math.PI * 2.0 * 57.0 * t + 0.8) * 0.4)
                * Math.Min(1.0, t / 0.10) * Math.Exp(-t * 3.2) * 0.22;
            // 石盖合上的第二声闷响
            double stopT = t - 0.66;
            double stop = stopT < 0.0 ? 0.0 : Math.Sin(Math.PI * 2.0 * (50.0 * stopT + 10.0 * stopT * stopT)) * Math.Exp(-stopT * 16.0) * 0.54;
            return hit + slide + grit + sub + stop;
        }

        private static double IronChestWave(int i, double t, int seed)
        {
            double creak = 0.0;
            double u = (t - 0.025) / 0.38;
            if (u > 0.0 && u < 1.0)
            {
                double f = 234.0 + 132.0 * u + 15.0 * Math.Sin(Math.PI * 2.0 * 8.5 * t);
                double ph = Math.PI * 2.0 * f * (t - 0.025) + 0.85 * Math.Sin(Math.PI * 2.0 * 11.0 * t);
                double tone = Math.Sin(ph) + 0.52 * Math.Sin(2.71 * ph) + 0.34 * Math.Sin(4.13 * ph) + 0.18 * Math.Sin(5.92 * ph);
                double slip = 0.48 + 0.52 * Math.Sin(Math.PI * 2.0 * (31.0 + 17.0 * u) * t);
                slip = Math.Pow(Math.Max(0.0, slip), 1.3);
                double env = Math.Pow(Math.Sin(u * Math.PI), 0.58);
                creak = tone * slip * env * 0.22;
            }
            double fric = SampleHash(i, seed) * 0.055 * (u > 0.0 && u < 1.0 ? Math.Sin(u * Math.PI) : 0.0);
            double clankA = MetalRing(t - 0.31, 0.65, 13.5);
            double clankB = MetalRing(t - 0.54, 0.40, 17.0) * 0.55;
            return creak + fric + clankA + clankB;
        }

        private static double GoldChestWave(int i, double t, int seed)
        {
            double u = (t - 0.02) / 0.42;
            double creak = 0.0;
            if (u > 0.0 && u < 1.0)
            {
                double f = 322.0 + 188.0 * u + 20.0 * Math.Sin(Math.PI * 2.0 * 7.2 * t);
                double ph = Math.PI * 2.0 * f * (t - 0.02) + 0.75 * Math.Sin(Math.PI * 2.0 * 9.8 * t);
                double tone = Math.Sin(ph) + 0.48 * Math.Sin(2.38 * ph) + 0.30 * Math.Sin(3.91 * ph);
                double slip = 0.52 + 0.48 * Math.Sin(Math.PI * 2.0 * (25.0 + 15.0 * u) * t);
                slip = Math.Pow(Math.Max(0.0, slip), 1.25);
                double env = Math.Pow(Math.Sin(u * Math.PI), 0.55);
                creak = tone * slip * env * 0.16;
            }
            double fric = SampleHash(i, seed) * 0.04 * (u > 0.0 && u < 1.0 ? Math.Sin(u * Math.PI) : 0.0);
            double clank = MetalRing(t - 0.37, 1.25, 10.0) * 0.78;
            double tw = t - 0.37;
            double glint = tw <= 0.0 ? 0.0 : (Math.Sin(Math.PI * 2.0 * 1318.0 * tw) * 0.075
                + Math.Sin(Math.PI * 2.0 * 1976.0 * tw) * 0.055
                + Math.Sin(Math.PI * 2.0 * 2637.0 * tw) * 0.04) * Math.Exp(-tw * 6.0) * (1.0 - Math.Exp(-tw * 300.0));
            double weight = Math.Sin(Math.PI * 2.0 * 69.0 * t) * Math.Exp(-t * 7.0) * 0.18;
            return creak + fric + clank + glint + weight;
        }

        private static float[] Render(double seconds, Func<double, double> wave)
        {
            float[] array = new float[(int)(44100.0 * seconds)];
            for (int i = 0; i < array.Length; i++)
            {
                double envelope = Math.Min(1.0, (double)i / 88.0) * Math.Min(1.0, (double)(array.Length - 1 - i) / 880.0);
                array[i] = (float)(Math.Tanh(wave((double)i / 44100.0) * 1.3) * 0.82 * envelope);
            }
            return array;
        }

        private static AudioClip CreateClip(string name, float[] samples)
        {
            AudioClip clip = AudioClip.Create("Crate Reveal / " + name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }

    // ---------- 运行时程序化贴图工厂 ----------
    // 全部白色/灰度 + alpha 蒙版，由 Image.color 染色；九宫贴图带 border。
    // 结果按 key 缓存并 HideAndDontSave，不随场景卸载。
    internal static class ShowcaseSprites
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        private static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }

        private static float Smooth(float e0, float e1, float x)
        {
            float t = Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static Sprite Make(string key, int w, int h, Func<float, float, Color> fn, Vector4 border)
        {
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.HideAndDontSave;
            Color[] px = new Color[w * h];
            for (int j = 0; j < h; j++)
            {
                float y = ((j + 0.5f) / h) * 2f - 1f;
                for (int i = 0; i < w; i++)
                {
                    float x = ((i + 0.5f) / w) * 2f - 1f;
                    Color c = fn(x, y);
                    px[j * w + i] = new Color(Clamp01(c.r), Clamp01(c.g), Clamp01(c.b), Clamp01(c.a));
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, border);
            sp.hideFlags = HideFlags.HideAndDontSave;
            Cache[key] = sp;
            return sp;
        }

        // v2.7：改为加载预渲染 PNG 特效贴图（Textures/Showcase/<fileName>），与预览脚本共用同一批素材，
        // 运行时只做旋转 / 缩放 / 位移 / 染色 / 透明度，画质不再受程序化生成上限限制。
        private static Sprite BlankSprite()
        {
            if (Cache.TryGetValue("__blank", out Sprite b) && b != null) return b;
            Texture2D t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            t.SetPixel(0, 0, new Color(1f, 1f, 1f, 0f));
            t.Apply(false, true);
            t.hideFlags = HideFlags.HideAndDontSave;
            Sprite sp = Sprite.Create(t, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect);
            sp.hideFlags = HideFlags.HideAndDontSave;
            Cache["__blank"] = sp;
            return sp;
        }

        private static Sprite FileSprite(string key, string fileName)
        {
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            Sprite sp = DredgeFishingMod.LoadShowcaseSprite(fileName);
            if (sp == null)
            {
                // 缺图时用 1×1 透明 Sprite 兜底，避免 Image 以空 sprite 画出整块纯色矩形。
                sp = BlankSprite();
            }
            sp.hideFlags = HideFlags.HideAndDontSave;
            Cache[key] = sp;
            return sp;
        }

        public static Sprite PrismRingMainTex { get { return FileSprite("p_ring_main", "p_ring_main.png"); } }
        public static Sprite PrismRingOrbitTex { get { return FileSprite("p_ring_orbit", "p_ring_orbit.png"); } }
        public static Sprite PrismRingFineTex { get { return FileSprite("p_ring_fine", "p_ring_fine.png"); } }
        public static Sprite PrismAuraTex { get { return FileSprite("p_aura", "p_aura.png"); } }
        public static Sprite PrismSweepTex { get { return FileSprite("p_sweep", "p_sweep.png"); } }
        public static Sprite PrismStarTex { get { return FileSprite("p_star", "p_star.png"); } }
        public static Sprite PrismGemTex { get { return FileSprite("p_gem", "p_gem.png"); } }
        public static Sprite PrismPillarTex { get { return FileSprite("p_pillar", "p_pillar.png"); } }
        public static Sprite PrismFloorTex { get { return FileSprite("p_floor", "p_floor.png"); } }
        public static Sprite PrismRippleTex { get { return FileSprite("p_ripple", "p_ripple.png"); } }
        public static Sprite PrismRibbonTex { get { return FileSprite("p_ribbon", "p_ribbon.png"); } }
        public static Sprite AbyssVortexTex { get { return FileSprite("a_vortex", "a_vortex.png"); } }
        public static Sprite AbyssMistTex { get { return FileSprite("a_mist", "a_mist.png"); } }
        public static Sprite AbyssCircleOuterTex { get { return FileSprite("a_circle_outer", "a_circle_outer.png"); } }
        public static Sprite AbyssCircleInnerTex { get { return FileSprite("a_circle_inner", "a_circle_inner.png"); } }
        public static Sprite AbyssFloorGlowTex { get { return FileSprite("a_floorglow", "a_floorglow.png"); } }
        public static Sprite AbyssEyeTex { get { return FileSprite("a_eye", "a_eye.png"); } }
        public static Sprite AbyssEye2Tex { get { return FileSprite("a_eye2", "a_eye2.png"); } }
        public static Sprite AbyssArcTex { get { return FileSprite("a_arc", "a_arc.png"); } }

        // v2.9.3 触手软体分段：把触手贴图沿高度切成 AbyssArmBands 段（除根段外每段底部向下多带 Overlap 比例高度遮住弯折缝），
        // 每段是独立 Sprite（pivot 落在该段与下一段的接头上），运行时由 C# 逐段 FK 弯曲驱动；12 段让卷尖/S 形更圆顺。
        public const int AbyssArmBands = 16;
        public const float AbyssBandOverlap = 0.26f;
        private static Sprite[] _abyssArmBandCache;

        // Filter in source coordinates so both sides of the first joint agree.
        // Only runs on cache misses. Premultiplied RGB prevents dark transparent fringes.
        private static void SoftenArmBase(Color[] pixels, Color[] source, int w, int bandPx, int y0)
        {
            int radius=Math.Max(1,bandPx/5);
            int rows=source.Length/w;
            int lo=w/4, hi=w-lo;
            var tmp=new Color[(hi-lo)*rows];
            for(int y=0;y<rows;y++)
            {
                Color sum=Color.clear;
                for(int x=lo-radius;x<hi+radius;x++)
                {
                    Color v=source[y*w+x];
                    v.r*=v.a; v.g*=v.a; v.b*=v.a;
                    source[y*w+x]=v;
                    sum+=v;
                    if(x>lo+radius) sum-=source[y*w+x-2*radius-1];
                    if(x>=lo+radius) tmp[(x-radius-lo)*rows+y]=sum;
                }
            }
            int size=2*radius+1;
            for(int x=lo;x<hi;x++)
            {
                int start=(x-lo)*rows;
                Color sum=Color.clear;
                float dx=(x+.5f-w*.5f)/(w*.192f);
                float bottom=bandPx*(.98f-.96f*Mathf.Sqrt(Mathf.Max(0f,1f-dx*dx)));
                for(int y=0;y<rows-radius;y++)
                {
                    if(y==0) for(int n=0;n<radius;n++) sum+=tmp[start+n];
                    sum+=tmp[start+y+radius];
                    if(y>radius) sum-=tmp[start+y-radius-1];
                    if(y<y0) continue;
                    int i=(y-y0)*w+x;
                    if(i>=pixels.Length) break;
                    Color blur=sum.a>.001f ? new Color(sum.r/sum.a,sum.g/sum.a,sum.b/sum.a,sum.a/(size*size)) : Color.clear;
                    float mix=1f-Smooth(.42f*bandPx,1.63f*bandPx,y);
                    Color c=Color.Lerp(pixels[i],blur,mix);
                    c.a*=Smooth(bottom,bottom+.79f*bandPx,y);
                    pixels[i]=c;
                }
            }
        }

        public static Sprite AbyssArmBand(int kind, int band)
        {
            kind &= 3;
            if (band < 0 || band >= AbyssArmBands) return BlankSprite();
            if (_abyssArmBandCache == null) _abyssArmBandCache = new Sprite[4 * AbyssArmBands];
            int idx = kind * AbyssArmBands + band;
            Sprite hit = _abyssArmBandCache[idx];
            if (hit != null) return hit;
            string[] files = { "a_arm_a.png", "a_arm_b.png", "a_arm_c.png", "a_arm_d.png" };
            string[] keys = { "a_arm_a", "a_arm_b", "a_arm_c", "a_arm_d" };
            Sprite src = FileSprite(keys[kind], files[kind]);
            if (src == null || src.texture == null)
            {
                _abyssArmBandCache[idx] = BlankSprite();
                return _abyssArmBandCache[idx];
            }
            Texture2D st = src.texture;
            int W = (int)src.rect.width;
            int H = (int)src.rect.height;
            int bandPx = H / AbyssArmBands;
            int ov = band == 0 ? 0 : (int)Math.Round(bandPx * AbyssBandOverlap);
            int joint = band * bandPx;                       // 本段接头（=本段底边对应原图的行，贴图坐标自底起算）
            int y0 = Math.Max(0, joint - ov);
            int y1 = band == AbyssArmBands - 1 ? H : (band + 1) * bandPx;
            int hh = y1 - y0;
            Color[] px = st.GetPixels(0, y0, W, hh);
            if (band < 2 && W >= 64 && bandPx >= 8)
                SoftenArmBase(px, st.GetPixels(0, 0, W, y1 + bandPx/5), W, bandPx, y0);
            Texture2D bt = new Texture2D(W, hh, TextureFormat.RGBA32, false);
            bt.wrapMode = TextureWrapMode.Clamp;
            bt.filterMode = FilterMode.Bilinear;
            bt.hideFlags = HideFlags.HideAndDontSave;
            bt.SetPixels(px);
            bt.Apply(false, true);
            float pivotY = (float)(joint - y0) / hh;         // 接头距本段底边的比例
            Sprite sp = Sprite.Create(bt, new Rect(0f, 0f, W, hh), new Vector2(0.5f, pivotY), 100f, 0u, SpriteMeshType.FullRect);
            sp.hideFlags = HideFlags.HideAndDontSave;
            _abyssArmBandCache[idx] = sp;
            return sp;
        }

        // v2.8：0-4 / 6 档主题 PNG（Textures/Showcase/t{k}_*.png）
        public static Sprite TierTex(int tier, string part)
        {
            string k = "t" + tier + "_" + part;
            return FileSprite(k, k + ".png");
        }

        // 径向柔光（峰值在圆心）
        public static Sprite Glow
        {
            get
            {
                return Make("glow", 128, 128, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float a = Mathf.Pow(Clamp01(1f - r), 2.2f);
                    return new Color(1f, 1f, 1f, a);
                }, Vector4.zero);
            }
        }

        // 实心柔边圆盘
        public static Sprite Disc
        {
            get
            {
                return Make("disc", 128, 128, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float a = 1f - Smooth(0.42f, 1f, r);
                    return new Color(1f, 1f, 1f, a);
                }, Vector4.zero);
            }
        }

        // 实线光环（高斯亮带）
        public static Sprite Ring
        {
            get
            {
                return Make("ring", 256, 256, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float d = (r - 0.84f) / 0.045f;
                    float a = Mathf.Exp(-d * d * 1.15f);
                    return new Color(1f, 1f, 1f, a);
                }, Vector4.zero);
            }
        }

        // 珠链外环（64 颗渐隐光珠串在细晕线上，旋转时呈现珠光流转感）
        public static Sprite SegRing
        {
            get
            {
                return Make("segring", 512, 512, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float ang = Mathf.Atan2(y, x) / (2f * Mathf.PI) + 0.5f;
                    float seg = ang * 64f;
                    float f = seg - Mathf.Floor(seg);
                    float bead = Mathf.Pow(Mathf.Sin(f * Mathf.PI), 2.2f);
                    float d = (r - 0.90f) / 0.0115f;
                    float a = Mathf.Exp(-d * d) * bead;
                    float d2 = (r - 0.90f) / 0.0040f;
                    float line = Mathf.Exp(-d2 * d2) * 0.26f;
                    return new Color(1f, 1f, 1f, Clamp01(Mathf.Max(a, line)));
                }, Vector4.zero);
            }
        }

        // 刻度环（四段细弧 + 5°/15° 疏密刻度，机械罗盘感）
        public static Sprite TickRing
        {
            get
            {
                return Make("tickring", 512, 512, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float deg = Mathf.Atan2(y, x) * Mathf.Rad2Deg + 180f;   // 0..360
                    float q = deg % 90f;
                    float arcOn = (q > 12f && q < 78f) ? 1f : 0f;
                    float da = (r - 0.948f) / 0.0048f;
                    float a = Mathf.Exp(-da * da) * arcOn * 0.85f;

                    float t5 = deg % 5f;
                    float c5 = Mathf.Min(t5, 5f - t5);
                    float am = 1f - Smooth(0.20f, 0.48f, c5);
                    if (am > 0.001f)
                    {
                        float t15 = deg % 15f;
                        float c15 = Mathf.Min(t15, 15f - t15);
                        bool longTick = c15 < 2.5f;
                        float r0 = longTick ? 0.866f : 0.898f;
                        float r1 = 0.930f;
                        float inTick = Smooth(r0 - 0.006f, r0 + 0.006f, r) * (1f - Smooth(r1 - 0.006f, r1 + 0.006f, r));
                        a = Mathf.Max(a, inTick * am * (longTick ? 0.95f : 0.50f));
                    }
                    return new Color(1f, 1f, 1f, Clamp01(a));
                }, Vector4.zero);
            }
        }

        // 双弧流光环（两段对称渐隐弧线，反向旋转时极具动感）
        public static Sprite ArcRing
        {
            get
            {
                return Make("arcring", 512, 512, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float deg = Mathf.Atan2(y, x) * Mathf.Rad2Deg + 180f;   // 0..360
                    float a = 0f;
                    for (int s = 0; s < 2; s++)
                    {
                        float start = s * 180f + 10f;
                        const float span = 118f;
                        float u = (deg - start + 360f) % 360f;
                        if (u > span) continue;
                        float f = u / span;
                        float taper = Mathf.Pow(Mathf.Sin(f * Mathf.PI), 0.85f);
                        float width = 0.010f + 0.012f * Mathf.Sin(f * Mathf.PI);
                        float d = (r - 0.86f) / width;
                        float core = Mathf.Exp(-d * d);
                        float dg = (r - 0.86f) / (width * 2.6f);
                        float glow = Mathf.Exp(-dg * dg) * 0.35f;
                        a = Mathf.Max(a, Mathf.Clamp01(core + glow) * taper);
                    }
                    return new Color(1f, 1f, 1f, Clamp01(a));
                }, Vector4.zero);
            }
        }

        // 华丽法阵 / 星盘纹章（v3.11.21 宝箱开箱演出用）：多重同心环 + 刻度 + 点珠 + 八芒星几何线。
        // 纯白 alpha 蒙版，由 Image.color 染成主题金/宝石色，正反旋转叠放。
        public static Sprite Sigil
        {
            get { return Make("sigil", 512, 512, SigilAlpha, Vector4.zero); }
        }

        private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float wx = px - ax, wy = py - ay;
            float len2 = vx * vx + vy * vy;
            float t = len2 > 1e-8f ? Mathf.Clamp01((wx * vx + wy * vy) / len2) : 0f;
            float dx = wx - t * vx, dy = wy - t * vy;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        private static float RingBand(float r, float radius, float width)
        {
            float d = (r - radius) / width;
            return Mathf.Exp(-d * d);
        }

        private static Color SigilAlpha(float x, float y)
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float deg = Mathf.Atan2(y, x) * Mathf.Rad2Deg + 180f; // 0..360
            float a = 0f;

            // 外圈双环 + 细内环
            a = Mathf.Max(a, RingBand(r, 0.965f, 0.006f) * 0.95f);
            a = Mathf.Max(a, RingBand(r, 0.910f, 0.007f) * 0.82f);
            a = Mathf.Max(a, RingBand(r, 0.640f, 0.006f) * 0.55f);
            a = Mathf.Max(a, RingBand(r, 0.385f, 0.006f) * 0.60f);

            // 外环之间的细密刻度（每 5°，每 30° 加长）
            float t5 = deg % 5f;
            float c5 = Mathf.Min(t5, 5f - t5);
            float tickAng = 1f - Smooth(0.36f, 0.85f, c5);
            if (tickAng > 0.001f)
            {
                float t30 = deg % 30f;
                float c30 = Mathf.Min(t30, 30f - t30);
                bool longTick = c30 < 3.0f;
                float r0 = longTick ? 0.842f : 0.882f;
                float r1 = 0.902f;
                float band = Smooth(r0 - 0.006f, r0 + 0.006f, r) * (1f - Smooth(r1 - 0.006f, r1 + 0.006f, r));
                a = Mathf.Max(a, band * tickAng * (longTick ? 0.92f : 0.42f));
            }

            // 点珠带：半径 0.838 上每 15° 一颗圆珠
            float td = deg % 15f;
            float cd = Mathf.Min(td, 15f - td);
            float bead = Mathf.Exp(-(cd * cd) / (1.55f * 1.55f)) * RingBand(r, 0.838f, 0.022f);
            a = Mathf.Max(a, bead * 0.95f);

            // 八芒星几何直线（每 45° 一点，连接隔 3 个顶点，形成 {8/3} 星形）
            float best = 1e9f;
            for (int i = 0; i < 8; i++)
            {
                float a1 = (90f + i * 45f) * Mathf.Deg2Rad;
                float a2 = (90f + ((i + 3) % 8) * 45f) * Mathf.Deg2Rad;
                float d0 = SegDist(x, y, Mathf.Cos(a1) * 0.77f, Mathf.Sin(a1) * 0.77f,
                    Mathf.Cos(a2) * 0.77f, Mathf.Sin(a2) * 0.77f);
                if (d0 < best) best = d0;
            }
            float star = 1f - Smooth(0.008f, 0.026f, best);
            a = Mathf.Max(a, star * 0.72f);

            // 内部小菱形（|x|+|y| 等值线）+ 十字细线
            float dia = Mathf.Abs(Mathf.Abs(x) + Mathf.Abs(y) - 0.335f);
            float diaA = 1f - Smooth(0.010f, 0.034f, dia);
            a = Mathf.Max(a, diaA * 0.66f);
            float cross = Mathf.Min(Mathf.Abs(x), Mathf.Abs(y));
            if (r < 0.62f)
            {
                float crA = 1f - Smooth(0.012f, 0.036f, cross + 0.012f);
                a = Mathf.Max(a, crA * 0.42f * (1f - Smooth(0.56f, 0.62f, r)));
            }

            // 四角小菱形点缀
            for (int k = 0; k < 4; k++)
            {
                float ang = (45f + k * 90f) * Mathf.Deg2Rad;
                float dx = x - Mathf.Cos(ang) * 0.762f;
                float dy = y - Mathf.Sin(ang) * 0.762f;
                float dd = Mathf.Abs(dx) + Mathf.Abs(dy);
                float da = (1f - Smooth(0.030f, 0.052f, dd)) * 0.95f;
                a = Mathf.Max(a, da);
            }

            return new Color(1f, 1f, 1f, Clamp01(a));
        }

        // 彗星尾（头部朝 +x 的亮核，拖尾向 -x 渐隐收束）
        public static Sprite Comet
        {
            get
            {
                return Make("comet", 128, 32, (x, y) =>
                {
                    float u = Clamp01((x + 1f) * 0.5f);
                    float sigma = 0.055f + 0.13f * u;
                    float taperHead = 1f - Smooth(0.40f, 0.92f, x);
                    float tail = Mathf.Pow(u, 2.6f) * Mathf.Exp(-(y * y) / (sigma * sigma)) * taperHead;
                    float hx = x - 0.72f;
                    float head = Mathf.Exp(-(hx * hx + y * y) / 0.028f);
                    return new Color(1f, 1f, 1f, Clamp01(Mathf.Max(tail, head)));
                }, Vector4.zero);
            }
        }

        // 横向镜头光斑（长条柔光痕 + 亮核）
        public static Sprite Flare
        {
            get
            {
                return Make("flare", 256, 64, (x, y) =>
                {
                    float edge = 1f - Smooth(0.72f, 1f, Mathf.Abs(x));
                    float streak = Mathf.Exp(-(x * x) / 0.42f) * Mathf.Exp(-(y * y) / 0.020f) * edge;
                    float core = Mathf.Exp(-(x * x + y * y) / 0.010f);
                    float spark = Mathf.Exp(-(y * y) / 0.10f) * Mathf.Pow(Clamp01(1f - Mathf.Abs(x)), 3f) * 0.25f * edge;
                    return new Color(1f, 1f, 1f, Clamp01(Mathf.Max(streak, core) + spark));
                }, Vector4.zero);
            }
        }

        // 带透视明暗的涟漪环（下半圈亮、上半圈淡，地面涟漪更立体）
        public static Sprite RingY
        {
            get
            {
                return Make("ringy", 256, 256, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float d = (r - 0.84f) / 0.040f;
                    float band = Mathf.Exp(-d * d);
                    float depth = Mathf.Lerp(0.30f, 1f, Smooth(0.65f, -0.65f, y));
                    return new Color(1f, 1f, 1f, band * depth);
                }, Vector4.zero);
            }
        }

        // 神光射线（自底部中心向上发散的柔边光楔，按像素等比计算角度）
        public static Sprite Beam => FileSprite("tide_shaft","tide_shaft.png");
        public static Sprite TideOrbit => FileSprite("tide_orbit","tide_orbit.png");
        public static Sprite TideVeil => FileSprite("tide_veil","tide_veil.png");

        public static Sprite Sparkle
        {
            get
            {
                return Make("sparkle", 96, 96, (x, y) =>
                {
                    float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                    float r = Mathf.Sqrt(x * x + y * y);
                    float core = Mathf.Pow(Clamp01(1f - r / 0.40f), 2.2f);
                    float spikeX = Clamp01(1f - ay * 11f) * Mathf.Pow(Clamp01(1f - ax), 1.8f);
                    float spikeY = Clamp01(1f - ax * 11f) * Mathf.Pow(Clamp01(1f - ay), 1.8f);
                    float dx = (x + y) * 0.70711f, dy = (x - y) * 0.70711f;
                    float adx = Mathf.Abs(dx), ady = Mathf.Abs(dy);
                    float diag = Mathf.Max(
                        Clamp01(1f - ady * 16f) * Mathf.Pow(Clamp01(1f - adx * 1.45f), 2.0f),
                        Clamp01(1f - adx * 16f) * Mathf.Pow(Clamp01(1f - ady * 1.45f), 2.0f)) * 0.55f;
                    float halo = Mathf.Exp(-r * r * 9f) * 0.35f;
                    float a = Mathf.Max(Mathf.Max(core, Mathf.Max(spikeX, spikeY)), Mathf.Max(diag, halo));
                    return new Color(1f, 1f, 1f, Clamp01(a));
                }, Vector4.zero);
            }
        }

        // 菱形晶石（上亮下暗 + 亮边）
        public static Sprite Diamond
        {
            get
            {
                return Make("diamond", 128, 128, (x, y) =>
                {
                    float d = Mathf.Abs(x) + Mathf.Abs(y);
                    float inside = Clamp01((0.90f - d) / 0.03f);
                    float e = (d - 0.78f) / 0.07f;
                    float rim = Mathf.Exp(-e * e);
                    float shade = 0.66f + 0.34f * ((y + 1f) * 0.5f);
                    float c = Mathf.Lerp(shade, 1f, rim * 0.9f);
                    return new Color(c, c, c, inside);
                }, Vector4.zero);
            }
        }

        // 血色暗角（白色 RGB + 边缘 alpha，乘色即为猩红血雾暗角）
        public static Sprite BloodVignette
        {
            get
            {
                return Make("blood_vignette", 256, 256, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float a = Smooth(0.52f, 1.30f, r);
                    return new Color(1f, 1f, 1f, a);
                }, Vector4.zero);
            }
        }

        // 全屏暗角
        public static Sprite Vignette
        {
            get
            {
                return Make("vignette", 256, 256, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float a = Smooth(0.55f, 1.32f, r);
                    return new Color(0f, 0f, 0f, a);
                }, Vector4.zero);
            }
        }

        // 两端淡出的细光带（缎带装饰线）
        public static Sprite LineGlow
        {
            get
            {
                return Make("lineglow", 256, 16, (x, y) =>
                {
                    float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
                    float a = Mathf.Pow(Clamp01(1f - ax), 1.2f) * Mathf.Pow(Clamp01(1f - ay), 0.8f);
                    return new Color(1f, 1f, 1f, a);
                }, Vector4.zero);
            }
        }

        // 竖向柔光扫光带
        public static Sprite SheenBand
        {
            get
            {
                return Make("sheen", 64, 64, (x, y) =>
                {
                    float a = Mathf.Exp(-(x * x) / (0.34f * 0.34f));
                    return new Color(1f, 1f, 1f, a);
                }, Vector4.zero);
            }
        }

        // ---------- v2.6 畸变档入场：黑幕两半（锯齿撕裂边 + 发光边缘，760×920 画布） ----------

        private static float TriWave(float v)
        {
            return 4f * Mathf.Abs(v - Mathf.Floor(v) - 0.5f) - 1f;
        }

        private static float CurtainEdgeX(float vv, out float dOut, out bool ok)
        {
            float jag = 0.36f * Mathf.Sin(2f * Mathf.PI * 0.9f * vv + 0.6f) + 0.34f * TriWave(4.2f * vv + 0.25f) + 0.30f * TriWave(9.7f * vv + 1.7f);
            ok = true;
            dOut = 0f;
            return 700f + 46f * jag;
        }

        public static Sprite CurtainBody
        {
            get
            {
                return Make("curtain_body", 380, 460, (x, y) =>
                {
                    float px = (x * 0.5f + 0.5f) * 760f;
                    float vv = (y + 1f) * 0.5f;
                    float d = 0f; bool ok;
                    float xe = CurtainEdgeX(vv, out d, out ok);
                    d = px - xe;
                    float a = Clamp01(-d / 1.6f + 0.5f);
                    float tk = Mathf.Exp(-Mathf.Max(0f, -d) / 190f);
                    return new Color((4f + 26f * tk) / 255f, (4f + 13f * tk) / 255f, (9f + 52f * tk) / 255f, a);
                }, Vector4.zero);
            }
        }

        public static Sprite CurtainRim
        {
            get
            {
                return Make("curtain_rim", 380, 460, (x, y) =>
                {
                    float px = (x * 0.5f + 0.5f) * 760f;
                    float vv = (y + 1f) * 0.5f;
                    float d = 0f; bool ok;
                    float xe = CurtainEdgeX(vv, out d, out ok);
                    d = px - xe;
                    float wide = Mathf.Exp(-(d / 46f) * (d / 46f)) * 0.50f;
                    float mid = Mathf.Exp(-(d / 15f) * (d / 15f)) * 0.85f;
                    float core = Mathf.Exp(-(d / 4.2f) * (d / 4.2f));
                    float denom = wide + mid + core + 1e-6f;
                    float ra = Clamp01(wide + mid + core);
                    float r = (150f * wide + 212f * mid + 255f * core) / denom / 255f;
                    float g = (110f * wide + 190f * mid + 252f * core) / denom / 255f;
                    float b = (255f * wide + 255f * mid + 255f * core) / denom / 255f;
                    return new Color(r, g, b, ra);
                }, Vector4.zero);
            }
        }

        private static float RoundRectSdf(float px, float py, float w, float h, float radius)
        {
            float hx = w * 0.5f - radius, hy = h * 0.5f - radius;
            float dx = Mathf.Abs(px - w * 0.5f) - hx;
            float dy = Mathf.Abs(py - h * 0.5f) - hy;
            float ax = Mathf.Max(dx, 0f), ay = Mathf.Max(dy, 0f);
            return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
        }

        // 九宫：圆角填充（顶亮底略暗，alpha 调制）
        public static Sprite RoundFill
        {
            get
            {
                const int S = 80;
                return Make("roundfill", S, S, (x, y) =>
                {
                    float px = (x * 0.5f + 0.5f) * S;
                    float py = (y * 0.5f + 0.5f) * S;
                    float dist = RoundRectSdf(px, py, S, S, 16f);
                    float a = Clamp01(0.5f - dist);
                    a *= Mathf.Lerp(0.86f, 1f, py / S);
                    return new Color(1f, 1f, 1f, a);
                }, new Vector4(22f, 22f, 22f, 22f));
            }
        }

        // 九宫：圆角描边（2px 亮边）
        public static Sprite RoundBorder
        {
            get
            {
                const int S = 80;
                return Make("roundborder", S, S, (x, y) =>
                {
                    float px = (x * 0.5f + 0.5f) * S;
                    float py = (y * 0.5f + 0.5f) * S;
                    float dist = RoundRectSdf(px, py, S, S, 16f);
                    float band = Mathf.Abs(dist + 1.25f) - 1.25f;
                    float a = Clamp01(0.5f - band);
                    return new Color(1f, 1f, 1f, a);
                }, new Vector4(22f, 22f, 22f, 22f));
            }
        }

        private static float SlantSdf(float px, float py, float w, float h, float slant)
        {
            float left = slant * (py / h);
            float right = w - slant + slant * (py / h);
            float dLeft = left - px;
            float dRight = px - right;
            float dTop = py - h;
            float dBottom = -py;
            return Mathf.Max(Mathf.Max(dLeft, dRight), Mathf.Max(dTop, dBottom));
        }

        // 九宫（仅左右切）：斜切缎带填充
        public static Sprite TagFill
        {
            get
            {
                const int W = 96, H = 36;
                return Make("tagfill", W, H, (x, y) =>
                {
                    float px = (x * 0.5f + 0.5f) * W;
                    float py = (y * 0.5f + 0.5f) * H;
                    float d = SlantSdf(px, py, W, H, 10f);
                    float a = Clamp01(0.5f - d);
                    a *= Mathf.Lerp(0.80f, 1f, py / H);
                    return new Color(1f, 1f, 1f, a);
                }, new Vector4(24f, 0f, 24f, 0f));
            }
        }

        // 九宫（仅左右切）：斜切缎带描边
        public static Sprite TagBorder
        {
            get
            {
                const int W = 96, H = 36;
                return Make("tagborder", W, H, (x, y) =>
                {
                    float px = (x * 0.5f + 0.5f) * W;
                    float py = (y * 0.5f + 0.5f) * H;
                    float d = SlantSdf(px, py, W, H, 10f);
                    float band = Mathf.Abs(d + 1.25f) - 1.25f;
                    float a = Clamp01(0.5f - band);
                    return new Color(1f, 1f, 1f, a);
                }, new Vector4(24f, 0f, 24f, 0f));
            }
        }
    }

    // ---------- 展示界面控制器 ----------
    public sealed class FishShowcaseController : MonoBehaviour
    {
        // v2.10.1 展示界面整体缩放：1 = 旧版 1200×760 参考分辨率（1080p 按宽匹配缩放 1.6×，面板 1664×1056 几乎撑满屏幕、贴图发糊）。
        // 0.80 → 参考分辨率 1500×950（1080p 缩放 1.28×，面板约 1331×845）。
        // v2.10.2 再缩到 0.70 → 参考分辨率 1714×1086（1080p 缩放 1.12×，面板约 1165×739，四周露出更多暗场背景）。
        private const float UiScale = 0.70f;
        private const float PanelW = 1040f;
        private const float PanelH = 660f;
        private const float RibbonY = 292f;
        private const float NameY = 252f;
        private const float PipY = 216f;
        private const float ChipY = -224f;
        private const float ButtonY = -286f;
        private const float HeroY = 12f;
        private const float GroundY = -118f;
        private const float StageY = 6f;
        private const float BurstY = 18f;   // 舞台坐标系中的主角中心

        private static readonly Color TextMain = new Color(0.96f, 0.975f, 0.99f, 1f);
        private static readonly Color TextMuted = new Color(0.62f, 0.69f, 0.77f, 1f);
        private static readonly Color ChipDark = new Color(0.035f, 0.055f, 0.09f, 0.82f);
        private static readonly Color BtnInk = new Color(0.05f, 0.075f, 0.12f, 1f);

        private static readonly Color[] PrismColors =
        {
            new Color(1.00f, 0.337f, 0.376f),   // 红
            new Color(1.00f, 0.620f, 0.267f),   // 橙
            new Color(1.00f, 0.894f, 0.345f),   // 黄
            new Color(0.424f, 0.910f, 0.525f),  // 绿
            new Color(0.345f, 0.839f, 1.00f),   // 青
            new Color(0.667f, 0.478f, 1.00f)    // 紫
        };

        // 畸变档「深渊召唤」：魔法阵中心与地面透视压扁（触手自 v2.9 起改用 PNG 贴图）
        private const float MagicY = -84f;          // 魔法阵中心（舞台坐标）
        private const float MagicSquash = 0.36f;   // 地面透视压扁

        // 畸变档入场：黑幕 → 两只章鱼巨触手 → 撕开帷幕（门边光效）
        private const float IntroLead = 0.32f;
        private const float IntroTear = 0.98f;
        private const float IntroLen = IntroLead + IntroTear;
        private const float IntroRevealStart = 0.66f;
        private const float IntroCurtainW = 760f;
        private const float IntroCurtainH = 920f;

        private sealed class IntroRay
        {
            public Image Image;
            public float Seed;
            public int Kind;    // 0 主光 / 1 青 / 2 品红 / 3 紫
            public int Index;
        }

        private sealed class IntroDebris
        {
            public Image Image;
            public Image Core;
            public float R1, R2, R3;
            public bool Star;
        }

        private sealed class Particle
        {
            public RectTransform Rect;
            public Image Image;
            public Color Color;
            public float Seed;
        }

        private sealed class Dust
        {
            public RectTransform Rect;
            public Image Image;
            public Color Tint;
            public float X, Y, Speed, Sway, Phase, Twinkle, BaseAlpha;
        }

        // 数据
        private FishRecord _fish;
        private bool _isNew;
        private bool _vanillaJunk;   // 原版杂物（垃圾 / 金属零件等）：无图鉴徽章，图标取原版图集
        private Sprite _icon;
        private int _tier;
        private ShowcaseStyle _style;
        private Color _tint;
        private Color _bright;
        private Color _deep;
        private long _price;
        private string _lengthReadout, _weightReadout;
        private float _dropPct;
        private string _dropOverride;   // 非空时覆盖概率文本（如特殊藏品的两位小数百分比 "0.11%"）
        private float _phaseStart;
        private float _closeT;
        private bool _closing;
        private bool _revealPlayed;
        private float _revealAt;
        private bool _inputLocked;

        // 根 / 背景
        private CanvasGroup _group;
        private RectTransform _panel;
        private Image _dim, _bgGlow, _vignette, _flash;
        private readonly List<Dust> _dust = new List<Dust>();
        private readonly List<Dust> _bokeh = new List<Dust>();

        // 舞台
        private RectTransform _stage;
        private RectTransform _motifRoot;
        private Image _aura, _auraCore, _ringOuter, _ringMid, _ringInner, _ringCore, _groundGlow, _groundShadow;
        private Image _tickRing, _arcRing, _groundFlare, _shockRing2, _pillar;
        private readonly List<Image> _raysBack = new List<Image>();
        private readonly List<float> _rayBackPhase = new List<float>();
        private readonly List<Image> _rays = new List<Image>();
        private readonly List<float> _rayPhase = new List<float>();
        private readonly List<Image> _raysFront = new List<Image>();
        private readonly List<float> _rayFrontPhase = new List<float>();
        private readonly List<Image> _ripples = new List<Image>();
        private RectTransform _hero;
        private Image _heroImg, _heroFlash, _shockRing;
        private readonly List<Particle> _twinkles = new List<Particle>();
        private readonly List<Particle> _burst = new List<Particle>();
        private readonly List<Image> _burstStreaks = new List<Image>();
        private readonly List<float> _burstStreakSeed = new List<float>();
        private readonly List<Image> _burstConfetti = new List<Image>();
        private readonly List<float> _burstConfettiSeed = new List<float>();
        private readonly List<Particle> _motif = new List<Particle>();
        private readonly List<Image> _motifExtras = new List<Image>();   // 母题附加层：轨道导线 / 王冠弧环 / 触手尖辉光

        // v2.9 畸变档「克苏鲁狂舞」舞台：PNG 贴图（血色心跳暗角 / 漩涡 / 雾带 / 邪眼 / 光池 / 召唤阵双环 / 电弧
        // / 12 条腐化触手（4 种贴图 a/b/c/d）+ 尖端辉光 / 上浮孢子 / 毒液滴）
        private sealed class AbyssArm
        {
            public Image[] Bands;
            public Image GlowColor;
            public Image GlowCore;
            public bool Far;
            public bool Flip;
            public int Kind;               // 0=a 1=b 2=c 3=d
            public int Arch;               // v2.9.3 姿态原型 0=claw 1=fern 2=sway 3=lash
            public float X, Y, K, Rot, Sway, Freq, Ph, Alpha, Delay;
            public Color Tint;
        }
        private sealed class AbyssEye
        {
            public Image Eye;
            public Image Glow;
            public float X, Y, Size, Seed, Period, Phase;
            public Color Tint;
        }
        private sealed class AbyssArc
        {
            public Image Img;
            public float X, Y, Len, Seed, Rate, BaseRot;
            public Color Tint;
        }
        private sealed class AbyssMote
        {
            public Image Img;
            public float Seed, Spd, Swing, Size;
            public Color Tint;
        }
        private sealed class AbyssDrip
        {
            public Image Img;
            public float Phase, Seed;
        }
        // v3.43.1：触手根部柔雾/暗影遮罩（压住根部与地面的接缝，让根部圆润模糊、看不出从哪钻出）
        private sealed class AbyssRootHaze
        {
            public Image Img;
            public Color BaseColor;
            public float BaseAlpha, Phase, X, Y, Drift;
        }
        private Image _abVeil, _abVortex, _abMistA, _abMistB, _abFloorGlow, _abCircleOut, _abCircleIn, _abCoreGlow, _abRootMist;
        private RectTransform _abCircleOutSquash, _abCircleInSquash;
        private readonly List<AbyssArm> _abyssArms = new List<AbyssArm>();
        private readonly List<AbyssRootHaze> _abRootHaze = new List<AbyssRootHaze>();
        private readonly List<AbyssEye> _abyssEyes = new List<AbyssEye>();
        private readonly List<AbyssArc> _abyssArcs = new List<AbyssArc>();
        private readonly List<AbyssMote> _abyssMotes = new List<AbyssMote>();
        private readonly List<AbyssDrip> _abyssDrips = new List<AbyssDrip>();
        private readonly Vector2[] _abyssTipBuf = new Vector2[16];

        // v2.7 棱彩档「棱光」舞台：PNG 贴图（彩晕 / 光柱 / 双飘带 / 宝石轨道环 / 刻度细环 / 彩虹主环 / 高光扫掠 / 棱镜水晶 / 法阵地 / 涟漪）
        private RectTransform _p5RayRoot;
        private PrismStreamers _streamers;
        private Image _p5Aura, _p5Pillar, _p5Orbit, _p5Fine, _p5Main, _p5Sweep, _p5Floor, _p5Flare;
        private readonly List<Image> _p5Gems = new List<Image>();
        private readonly List<Image> _p5Ripples = new List<Image>();

        // v2.8 普通/良好/精良/珍稀/稀有/传说 档「主题舞台」：PNG 贴图（t{k}_*：彩晕 / 光柱 / 主环 / 轨道环 / 刻度环 / 徽章水晶 / 法阵地 / 涟漪）
        private RectTransform _tkRayRoot;
        private TierBackdrop _tierBackdrop;
        private Image _tkAura, _tkPillar, _tkOrbit, _tkFine, _tkMain, _tkSweep, _tkFloor, _tkFlare;
        private readonly List<Image> _tkGems = new List<Image>();
        private readonly List<Image> _tkRipples = new List<Image>();
        private static readonly int[] TierGemCount = { 4, 8, 6, 8, 10, 0, 12, 0 };
        private static readonly float[] TierAuraSpeed = { 5f, 7f, 8f, 10f, 11f, 0f, 13f, 0f };       // 彩晕旋转 °/s
        private static readonly float[] TierOrbitSpeed = { 9f, 12f, 13f, 15f, 16f, 0f, 18f, 0f };      // 轨道环 °/s
        private static readonly float[] TierFineSpeed = { 16f, 20f, 22f, 25f, 27f, 0f, 30f, 0f };      // 刻度环 °/s
        private static readonly float[] TierMainSpeed = { 6f, 9f, 10f, 12f, 14f, 0f, 16f, 0f };       // 主环 °/s
        private static readonly float[] TierSweepSpeed = { 96f, 112f, 120f, 130f, 138f, 0f, 150f, 0f }; // 高光扫掠 °/s
        private static readonly float[] TierGemOrbit = { 0.26f, 0.34f, 0.38f, 0.42f, 0.46f, 0f, 0.52f, 0f }; // 徽章公转 rad/s
        private static readonly float[] TierGemRadius = { 212f, 232f, 238f, 244f, 248f, 0f, 254f, 0f };
        private static readonly float[] TierGemSize = { 30f, 34f, 36f, 38f, 40f, 0f, 42f, 0f };

        // v2.8 畸变档入场：黑幕 → 黑暗中漩涡与紫雾 + 门缝渐亮 → 像撕开幕布一样把黑暗撕开（无触手） → 展示界面出现
        private RectTransform _introRoot;
        private CanvasGroup _introGroup;
        private Image _introBlack, _introVortex, _introMist, _introSeamThin, _introSeamCore;
        private Image _introGlowWide, _introGlowMid, _introGlowCore;
        private RectTransform _introCurtainL, _introCurtainR;
        private Image _introRimL, _introRimR;
        private readonly List<IntroRay> _introRays = new List<IntroRay>();
        private readonly List<IntroDebris> _introDebris = new List<IntroDebris>();

        // 头部
        private Text _watermark, _tierText, _nameText;
        private readonly List<Image> _pipFill = new List<Image>();
        private readonly List<Image> _pipGlow = new List<Image>();

        // 徽章
        private RectTransform _badgeRoot;
        private CanvasGroup _badgeGroup;
        private Image _badgeGlow, _badgeFill, _badgeBorder, _badgeSheen, _badgeIcon;
        private Text _badgeText;

        // 信息条
        private RectTransform _statsRoot;
        private CanvasGroup _statsGroup;
        private Text _priceValue, _probValue;
        private long _shownPrice = -1;
        private string _probCached;

        // 按钮
        private RectTransform _btnRoot;
        private CanvasGroup _btnGroup;
        private Image _btnGlow, _btnShadow, _btnBody, _btnTop, _btnSheen, _btnBorder;
        private Text _btnText;
        private bool _confirmHover, _confirmPress;

        // 音频
        private AudioSource _source;
        private AudioClip _revealClip;

        internal bool Trophy;
        public void Configure(GameItem item, FishRecord f, bool isNew)
        {
            long price = item != null && item.unitValue > 0L ? item.unitValue : f.Value;
            _lengthReadout = DredgeFishingMod.GetFloatTag(item,"DREDGE_CM_TAG",0f).ToString("0.##")+" cm";
            int grams = AquacultureHelper.GetWeightGrams(item);
            _weightReadout = grams>=1000 ? (grams/1000d).ToString("0.###")+" kg" : grams+" g";
            ConfigureInternal(item, f, isNew, false, -1, -1, price, DredgeFishingMod.LoadItemSprite(f));
        }

        // 原版杂物（垃圾 / 金属零件等）：固定「普通」档（tier 0），不进图鉴、不显示新发现徽章。
        public void ConfigureVanillaJunk(Sprite icon, FishRecord f, long value)
        {
            ConfigureInternal(null, f, false, true, 0, DredgeFishingMod.VanillaJunkChancePercent,
                value > 0L ? value : f.Value, icon);
        }

        // 特殊藏品：按各自品级做聚焦展示（无图鉴徽章），概率文本由调用方按权重算好覆盖。
        public void ConfigureTreasure(Sprite icon, FishRecord f, long value, int tier, string dropText)
        {
            ConfigureInternal(null, f, false, true, tier, 0,
                value > 0L ? value : f.Value, icon, dropText);
        }

        private void ConfigureInternal(GameItem item, FishRecord f, bool isNew,
            bool vanillaJunk, int forcedTier, int forcedDropPct, long price, Sprite icon,
            string dropOverride = null)
        {
            _fish = f;
            _isNew = isNew;
            _vanillaJunk = vanillaJunk;
            _price = price;
            _dropPct = forcedDropPct >= 0 ? forcedDropPct : DredgeFishingMod.CatchProbability(f);
            _dropOverride = dropOverride;
            _tier = forcedTier >= 0 ? forcedTier : FishShowcase.ComputeTier(item, f);
            _style = ShowcaseStyle.ForTier(_tier);
            _tint = _style.Tint;
            _bright = Color.Lerp(_tint, Color.white, 0.5f);
            _deep = Color.Lerp(_tint, new Color(0.03f, 0.05f, 0.09f), 0.62f);
            _icon = icon;

            // （首次钓获的登记已在 RecordCatchToCodex → CodexBook.RecordCatch 里按存档完成。）
            EnsureEventSystem();
            BuildAudio();
            BuildLayout();

            _phaseStart = Time.unscaledTime;
            _revealPlayed = false;
            _revealAt = _tier == 7 ? IntroLead : 0f;
        }

        // ---------- 布局 ----------

        private void BuildLayout()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1200f / UiScale, 760f / UiScale);

            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = true;
            _group.interactable = true;

            BuildBackdrop();
            BuildPanel();
            BuildStage();
            BuildHeader();
            BuildBadge();
            BuildStats();
            BuildButton();

            // 揭示闪白置于最上层（在面板之后创建，保证最后绘制）。
            _flash = FullImage("Flash", new Color(1f, 1f, 1f, 0f));
            _flash.transform.SetAsLastSibling();

            // v2.6 畸变档：黑幕 / 触手撕裂入场，盖在整个界面之上。
            if (_tier == 7) BuildIntro();
        }

        private void BuildBackdrop()
        {
            _dim = FullImage("Dim", new Color(0.015f, 0.025f, 0.045f, 0.87f));

            _bgGlow = CImage(transform, "Backdrop glow", 0f, 30f, 2100f, 1500f, Alpha(_tint, 0.2f));
            _bgGlow.sprite = ShowcaseSprites.Glow;

            System.Random rnd = new System.Random(7919 + _tier * 977);

            // 大颗虚化光斑（景深）
            for (int i = 0; i < 6; i++)
            {
                float sz = 150f + (float)rnd.NextDouble() * 190f;
                Image orb = CImage(transform, "Bokeh " + i, 0f, 0f, sz, sz, Alpha(_tint, 0.05f));
                orb.sprite = ShowcaseSprites.Glow;
                Dust d = new Dust
                {
                    Rect = orb.rectTransform,
                    Image = orb,
                    Tint = i % 2 == 0 ? _tint : _bright,
                    X = ((float)rnd.NextDouble() * 2f - 1f) * 820f,
                    Y = ((float)rnd.NextDouble() * 2f - 1f) * 500f,
                    Speed = 5f + (float)rnd.NextDouble() * 9f,
                    Sway = 0.25f + (float)rnd.NextDouble() * 0.35f,
                    Phase = (float)rnd.NextDouble() * 6.28f,
                    Twinkle = 0.4f + (float)rnd.NextDouble() * 0.5f,
                    BaseAlpha = 0.035f + (float)rnd.NextDouble() * 0.035f
                };
                _bokeh.Add(d);
            }

            // 背景流光：斜向缓缓划过的彗星光尾（只在面板外圈可见，增加氛围层次）
            for (int i = 0; i < 5; i++)
            {
                float sz = 110f + (float)rnd.NextDouble() * 70f;
                Image streak = CImage(transform, "Streak " + i, 0f, 0f, sz, 14f, Alpha(_tint, 0.10f));
                streak.sprite = ShowcaseSprites.Comet;
                streak.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f + ((float)rnd.NextDouble() * 2f - 1f) * 14f);
                Dust d = new Dust
                {
                    Rect = streak.rectTransform,
                    Image = streak,
                    Tint = i % 2 == 0 ? _bright : _tint,
                    X = ((float)rnd.NextDouble() * 2f - 1f) * 820f,
                    Y = ((float)rnd.NextDouble() * 2f - 1f) * 470f,
                    Speed = 26f + (float)rnd.NextDouble() * 18f,
                    Sway = 0.2f + (float)rnd.NextDouble() * 0.25f,
                    Phase = (float)rnd.NextDouble() * 6.28f,
                    Twinkle = 0.5f + (float)rnd.NextDouble() * 0.4f,
                    BaseAlpha = 0.10f + (float)rnd.NextDouble() * 0.07f
                };
                _bokeh.Add(d);
            }

            // 细碎浮尘
            for (int i = 0; i < 46; i++)
            {
                float sz = 3f + (float)rnd.NextDouble() * 5f;
                Image dot = CImage(transform, "Dust " + i, 0f, 0f, sz, sz, Alpha(Color.white, 0.3f));
                dot.sprite = ShowcaseSprites.Glow;
                Dust d = new Dust
                {
                    Rect = dot.rectTransform,
                    Image = dot,
                    Tint = i % 3 == 0 ? Color.white : (i % 3 == 1 ? _tint : _bright),
                    X = ((float)rnd.NextDouble() * 2f - 1f) * 800f,
                    Y = ((float)rnd.NextDouble() * 2f - 1f) * 480f,
                    Speed = 10f + (float)rnd.NextDouble() * 24f,
                    Sway = 0.5f + (float)rnd.NextDouble() * 0.9f,
                    Phase = (float)rnd.NextDouble() * 6.28f,
                    Twinkle = 1.2f + (float)rnd.NextDouble() * 2.2f,
                    BaseAlpha = 0.18f + (float)rnd.NextDouble() * 0.30f
                };
                _dust.Add(d);
            }

            _vignette = FullImage("Vignette", new Color(1f, 1f, 1f, 0.85f));
            _vignette.sprite = ShowcaseSprites.Vignette;
        }

        private void BuildPanel()
        {
            _panel = CNode(transform, "Showcase panel", 0f, 0f, PanelW, PanelH);

            // 底部投影
            Image shadow = CImage(_panel, "Panel shadow", 0f, -8f, PanelW + 26f, PanelH + 26f, new Color(0f, 0f, 0f, 0.5f));
            shadow.sprite = ShowcaseSprites.RoundFill; shadow.type = Image.Type.Sliced;

            // 面板填充（深蓝底按品级微微染色）
            Color fillCol = Color.Lerp(new Color(0.055f, 0.08f, 0.13f, 1f), _deep, 0.35f);
            Image fill = CImage(_panel, "Panel fill", 0f, 0f, PanelW, PanelH, new Color(fillCol.r, fillCol.g, fillCol.b, 0.97f));
            fill.sprite = ShowcaseSprites.RoundFill; fill.type = Image.Type.Sliced;

            // 顶部品级氛围柔光
            Image haze = CImage(_panel, "Panel haze", 0f, 50f, 980f, 600f, Alpha(_tint, 0.11f));
            haze.sprite = ShowcaseSprites.Glow;

            // 背景大号品级水印（英文品级名较长时按长度缩小字号，避免溢出面板）
            string wmText = Loc.GradeName(_tier);
            int wmSize = wmText.Length <= 7 ? 236 : Mathf.Clamp(Mathf.RoundToInt(236f * 7f / wmText.Length), 110, 236);
            _watermark = CText(_panel, "Watermark", wmText, 0f, 6f, 900f, 280f, wmSize,
                Alpha(_tint, 0.045f), TextAnchor.MiddleCenter);
            _watermark.fontStyle = FontStyle.Bold;

            // 圆角描边（外粗内细）
            Image border = CImage(_panel, "Panel border", 0f, 0f, PanelW, PanelH, Alpha(_tint, 0.62f));
            border.sprite = ShowcaseSprites.RoundBorder; border.type = Image.Type.Sliced;
            Image innerLine = CImage(_panel, "Panel inner line", 0f, 0f, PanelW - 12f, PanelH - 12f, Alpha(_bright, 0.16f));
            innerLine.sprite = ShowcaseSprites.RoundBorder; innerLine.type = Image.Type.Sliced;

            // 四角阶梯角标
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    float cx = sx * (PanelW * 0.5f - 18f);
                    float cy = sy * (PanelH * 0.5f - 18f);
                    Image h1 = CImage(_panel, "Corner h", cx - sx * 30f, cy, 64f, 3f, Alpha(_bright, 0.85f));
                    Image v1 = CImage(_panel, "Corner v", cx, cy - sy * 30f, 3f, 64f, Alpha(_bright, 0.85f));
                    Image h2 = CImage(_panel, "Corner h2", cx - sx * 42f, cy - sy * 9f, 44f, 2f, Alpha(_tint, 0.4f));
                    Image v2 = CImage(_panel, "Corner v2", cx - sx * 9f, cy - sy * 42f, 2f, 44f, Alpha(_tint, 0.4f));
                    Image gem = CImage(_panel, "Corner gem", cx - sx * 15f, cy - sy * 15f, 9f, 9f, _bright);
                    gem.sprite = ShowcaseSprites.Diamond;
                }
            }
        }

        private void BuildStage()
        {
            _stage = CNode(_panel, "Stage", 0f, StageY, PanelW, PanelH);

            _aura = CImage(_stage, "Aura", 0f, 0f, 700f, 700f, Alpha(_tint, 0.22f));
            _aura.sprite = ShowcaseSprites.Glow;

            _auraCore = CImage(_stage, "Aura core", 0f, 0f, 360f, 360f, Alpha(_bright, 0.16f));
            _auraCore.sprite = ShowcaseSprites.Disc;

            // 远景柔光扇（大而宽、极慢旋转，撑起层次）
            const int backCount = 7;
            for (int k = 0; k < backCount; k++)
            {
                Image ray = CImage(_stage, "Ray soft " + k, 0f, 0f, 250f, 560f, Alpha(_tint, 0.05f));
                ray.sprite = ShowcaseSprites.Beam;
                ray.rectTransform.pivot = new Vector2(0.5f, 0f);
                ray.rectTransform.anchoredPosition = Vector2.zero;
                ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / backCount) + 14f);
                _raysBack.Add(ray);
                _rayBackPhase.Add(k * 0.83f + 0.4f);
            }

            // 中层神光（主体）
            int rayCount = 12 + _tier;
            for (int k = 0; k < rayCount; k++)
            {
                Image ray = CImage(_stage, "Ray " + k, 0f, 0f, 88f, 500f, Alpha(_tint, 0.12f));
                ray.sprite = ShowcaseSprites.Beam;
                ray.rectTransform.pivot = new Vector2(0.5f, 0f);
                ray.rectTransform.anchoredPosition = Vector2.zero;
                ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / rayCount));
                _rays.Add(ray);
                _rayPhase.Add(k * 0.61f + 0.23f * (k % 3));
            }

            // 前景细光芒（锐、亮、快一档，旋转视差）
            const int frontCount = 5;
            for (int k = 0; k < frontCount; k++)
            {
                Image ray = CImage(_stage, "Ray fine " + k, 0f, 0f, 38f, 430f, Alpha(_bright, 0.10f));
                ray.sprite = ShowcaseSprites.Beam;
                ray.rectTransform.pivot = new Vector2(0.5f, 0f);
                ray.rectTransform.anchoredPosition = Vector2.zero;
                ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / frontCount) + 40f);
                _raysFront.Add(ray);
                _rayFrontPhase.Add(k * 1.27f + 0.9f);
            }

            _ringOuter = CImage(_stage, "Ring outer", 0f, 0f, 508f, 508f, Alpha(_bright, 0.42f));
            _ringOuter.sprite = ShowcaseSprites.SegRing;

            _tickRing = CImage(_stage, "Ring tick", 0f, 0f, 540f, 540f, Alpha(_bright, 0.30f));
            _tickRing.sprite = ShowcaseSprites.TickRing;

            _arcRing = CImage(_stage, "Ring arc", 0f, 0f, 440f, 440f, Alpha(_bright, 0.5f));
            _arcRing.sprite = ShowcaseSprites.ArcRing;

            _ringMid = CImage(_stage, "Ring mid", 0f, 0f, 372f, 372f, Alpha(_bright, 0.85f));
            _ringMid.sprite = ShowcaseSprites.Ring;
            // 主环外圈辉晕（子节点，随主环一起弹出/呼吸）
            Image bloom = CImage(_ringMid.transform, "Ring mid bloom", 0f, 0f, 398f, 398f, Alpha(_tint, 0.20f));
            bloom.sprite = ShowcaseSprites.Ring;

            _ringInner = CImage(_stage, "Ring inner", 0f, 0f, 262f, 262f, Alpha(_tint, 0.55f));
            _ringInner.sprite = ShowcaseSprites.ArcRing;

            _ringCore = CImage(_stage, "Ring core", 0f, 0f, 214f, 214f, Alpha(_tint, 0.34f));
            _ringCore.sprite = ShowcaseSprites.Ring;

            // 地面
            _groundGlow = CImage(_stage, "Ground glow", 0f, GroundY, 460f, 120f, Alpha(_tint, 0.6f));
            _groundGlow.sprite = ShowcaseSprites.Glow;

            _groundFlare = CImage(_stage, "Ground flare", 0f, GroundY + 4f, 540f, 56f, Alpha(_bright, 0.3f));
            _groundFlare.sprite = ShowcaseSprites.Flare;

            for (int r = 0; r < 3; r++)
            {
                Image rip = CImage(_stage, "Ripple " + r, 0f, GroundY, 420f, 100f, Alpha(_bright, 0f));
                rip.sprite = ShowcaseSprites.RingY;
                _ripples.Add(rip);
            }

            _groundShadow = CImage(_stage, "Ground shadow", 0f, GroundY, 250f, 46f, new Color(0f, 0f, 0f, 0.5f));
            _groundShadow.sprite = ShowcaseSprites.Disc;

            // 揭示光柱：自地面向上冲起的柔光楔，揭示瞬间闪现后快速消散
            _pillar = CImage(_stage, "Light pillar", 0f, GroundY, 130f, 470f, new Color(1f, 1f, 1f, 0f));
            _pillar.sprite = ShowcaseSprites.Beam;
            _pillar.rectTransform.pivot = new Vector2(0.5f, 0f);
            _pillar.rectTransform.anchoredPosition = new Vector2(0f, GroundY);

            // v2.6 棱彩档：全息彩虹环系（替换经典环系与地面光效）
            if (_tier == 5) BuildPrismStage();
            // v2.8 其余档（普通/良好/精良/珍稀/稀有/传说）：主题 PNG 贴图舞台（替换经典环系与地面光效）
            else if (_tier != 7) BuildTierStage();

            // 母题粒子统一挂在主角之下：光环/缎带/触手等永远在鱼身后，不遮鱼。
            _motifRoot = CNode(_stage, "Motif", 0f, 0f, PanelW, PanelH);

            // 主角
            _hero = CNode(_stage, "Hero", 0f, HeroY, 440f, 270f);
            _heroFlash = CImage(_hero, "Hero flash", 0f, 0f, 380f, 380f, new Color(1f, 1f, 1f, 0f));
            _heroFlash.sprite = ShowcaseSprites.Glow;
            _shockRing = CImage(_hero, "Shock ring", 0f, 0f, 360f, 360f, new Color(1f, 1f, 1f, 0f));
            _shockRing.sprite = ShowcaseSprites.Ring;
            _shockRing2 = CImage(_hero, "Shock ring 2", 0f, 0f, 360f, 360f, new Color(1f, 1f, 1f, 0f));
            _shockRing2.sprite = ShowcaseSprites.Ring;
            _heroImg = CImage(_hero, "Icon", 0f, 0f, 240f, 240f, Color.white);
            _heroImg.preserveAspect = true;
            _heroImg.raycastTarget = false;
            if (_icon != null)
            {
                _heroImg.sprite = _icon;
                float sw = Mathf.Max(1f, _icon.rect.width), sh = Mathf.Max(1f, _icon.rect.height);
                float s = Mathf.Min(400f / sw, 244f / sh);
                // 像素鱼：放大时取 0.5 的整数倍（最近邻采样保持锐利，又不至于把 1 格小鱼放得过大）。
                if (s >= 1f) s = Mathf.Max(1f, Mathf.Floor(s * 2f) * 0.5f);
                _heroImg.rectTransform.sizeDelta = new Vector2(sw * s, sh * s);
            }
            else
            {
                _heroImg.sprite = ShowcaseSprites.Diamond;
                _heroImg.color = _bright;
                _heroImg.rectTransform.sizeDelta = new Vector2(120f, 120f);
            }

            // 闪烁星芒（黄金角分布；星形 + 小光点混排）
            for (int i = 0; i < 24; i++)
            {
                float ang = i * 2.39996f;
                float rad = 160f + ((i * 37) % 100) / 100f * 195f;
                float x = Mathf.Cos(ang) * rad * 1.22f;
                float y = 20f + Mathf.Sin(ang) * rad * 0.50f;
                bool dot = i % 3 == 0;
                // v2.7/2.8 棱彩与传说档：闪烁星芒换成棱镜星（PNG 贴图 × 棱彩色 / 金辉色）
                bool starTex = _tier == 5 || _tier == 6;
                float sz = starTex ? (dot ? 12f * 1.3f : 18f * 2.4f) : (dot ? 12f : 18f);
                Image sp = CImage(_stage, "Twinkle " + i, x, y, sz, sz, new Color(1f, 1f, 1f, 0f));
                sp.sprite = starTex ? ShowcaseSprites.PrismStarTex : (dot ? ShowcaseSprites.Glow : ShowcaseSprites.Sparkle);
                _twinkles.Add(MakeParticle(sp, Frac(i * 0.6180339f + 0.11f)));
            }

            BuildMotif();
            BuildRevealBurst();

            // 畸变档走自研「深渊召唤」舞台：经典椭圆环/神光/涟漪/光柱全部关闭，只留 aura / 闪白 / 冲击环 / 星芒 / 爆散
            if (_style.Motif == ShowcaseMotif.Tentacle) HideClassicStage();
        }

        private void HideClassicStage()
        {
            for (int i = 0; i < _raysBack.Count; i++) _raysBack[i].gameObject.SetActive(false);
            for (int i = 0; i < _rays.Count; i++) _rays[i].gameObject.SetActive(false);
            for (int i = 0; i < _raysFront.Count; i++) _raysFront[i].gameObject.SetActive(false);
            for (int i = 0; i < _ripples.Count; i++) _ripples[i].gameObject.SetActive(false);
            if (_ringOuter != null) _ringOuter.gameObject.SetActive(false);
            if (_tickRing != null) _tickRing.gameObject.SetActive(false);
            if (_arcRing != null) _arcRing.gameObject.SetActive(false);
            if (_ringMid != null) _ringMid.gameObject.SetActive(false);
            if (_ringInner != null) _ringInner.gameObject.SetActive(false);
            if (_ringCore != null) _ringCore.gameObject.SetActive(false);
            if (_groundGlow != null) _groundGlow.gameObject.SetActive(false);
            if (_groundFlare != null) _groundFlare.gameObject.SetActive(false);
            if (_groundShadow != null) _groundShadow.gameObject.SetActive(false);
            if (_pillar != null) _pillar.gameObject.SetActive(false);
        }

        // v2.7 棱彩档「棱光」舞台：PNG 贴图（旋转彩晕 / 棱彩光柱 / 三层彩光射线 / 双飘带 / 宝石轨道环 / 刻度细环 /
        // 彩虹主环 / 高光扫掠 / 8 枚棱镜水晶轨道 / 棱彩法阵地 + 涟漪 + 镜头光斑），取代经典环系与地面光效。
        private void BuildPrismStage()
        {
            if (_ringOuter != null) _ringOuter.gameObject.SetActive(false);
            if (_tickRing != null) _tickRing.gameObject.SetActive(false);
            if (_arcRing != null) _arcRing.gameObject.SetActive(false);
            if (_ringMid != null) _ringMid.gameObject.SetActive(false);
            if (_ringInner != null) _ringInner.gameObject.SetActive(false);
            if (_ringCore != null) _ringCore.gameObject.SetActive(false);
            if (_groundGlow != null) _groundGlow.gameObject.SetActive(false);
            if (_groundFlare != null) _groundFlare.gameObject.SetActive(false);
            if (_groundShadow != null) _groundShadow.gameObject.SetActive(false);
            if (_pillar != null) _pillar.gameObject.SetActive(false);
            for (int i = 0; i < _ripples.Count; i++) _ripples[i].gameObject.SetActive(false);

            _p5Aura = CImage(_stage, "Prism aura", 0f, 0f, 744f, 744f, new Color(1f, 1f, 1f, 0f));
            _p5Aura.sprite = ShowcaseSprites.PrismAuraTex;

            _p5Pillar = CImage(_stage, "Prism pillar", 0f, 4f, 400f, 560f, new Color(1f, 1f, 1f, 0f));
            _p5Pillar.sprite = ShowcaseSprites.PrismPillarTex;

            // 三层彩光射线：把经典舞台的 7 / 17 / 5 束光搬进棱彩舞台，夹在光柱与环系之间
            _p5RayRoot = CNode(_stage, "Prism rays", 0f, 0f, PanelW, PanelH);
            for (int j = 0; j < _raysBack.Count; j++) AdoptRay(_raysBack[j]);
            for (int j = 0; j < _rays.Count; j++) AdoptRay(_rays[j]);
            for (int j = 0; j < _raysFront.Count; j++) AdoptRay(_raysFront[j]);

            _streamers=CNode(_stage,"Prism silk",0f,0f,908f,420f).gameObject.AddComponent<PrismStreamers>();
            _streamers.raycastTarget=false;
            _p5Orbit = CImage(_stage, "Prism orbit", 0f, 0f, 604f, 604f, new Color(1f, 1f, 1f, 0f));
            _p5Orbit.sprite = ShowcaseSprites.PrismRingOrbitTex;

            _p5Fine = CImage(_stage, "Prism fine", 0f, 0f, 452f, 452f, new Color(1f, 1f, 1f, 0f));
            _p5Fine.sprite = ShowcaseSprites.PrismRingFineTex;

            _p5Main = CImage(_stage, "Prism main", 0f, 0f, 438f, 438f, new Color(1f, 1f, 1f, 0f));
            _p5Main.sprite = ShowcaseSprites.PrismRingMainTex;

            _p5Sweep = CImage(_stage, "Prism sweep", 0f, 0f, 438f, 438f, new Color(1f, 1f, 1f, 0f));
            _p5Sweep.sprite = ShowcaseSprites.TideOrbit;

            // 棱镜水晶轨道（8 枚，偶数位大 / 奇数位小）
            for (int k = 0; k < 8; k++)
            {
                float gsz = k % 2 == 0 ? 40f : 28f;
                Image gem = CImage(_stage, "Prism gem " + k, 0f, 0f, gsz, gsz, new Color(1f, 1f, 1f, 0f));
                gem.sprite = ShowcaseSprites.PrismGemTex;
                _p5Gems.Add(gem);
            }

            _p5Floor = CImage(_stage, "Prism floor", 0f, GroundY, 620f, 228f, new Color(1f, 1f, 1f, 0f));
            _p5Floor.sprite = ShowcaseSprites.PrismFloorTex;

            for (int r = 0; r < 3; r++)
            {
                Image rip = CImage(_stage, "Prism ripple " + r, 0f, GroundY, 470f, 117.5f, new Color(1f, 1f, 1f, 0f));
                rip.sprite = ShowcaseSprites.PrismRippleTex;
                _p5Ripples.Add(rip);
            }

            _p5Flare = CImage(_stage, "Prism flare", 0f, GroundY + 4f, 520f, 46f, new Color(1f, 1f, 1f, 0f));
            _p5Flare.sprite = ShowcaseSprites.Flare;
        }

        // 把经典射线移到棱彩射线容器下（保持底中 pivot、贴舞台中心）
        private void AdoptRay(Image ray)
        {
            if (ray == null) return;
            ray.rectTransform.SetParent(_p5RayRoot, false);
            ray.rectTransform.anchoredPosition = Vector2.zero;
        }

        // v2.8 普通/良好/精良/珍稀/稀有/传说 档「主题舞台」：PNG 贴图（旋转彩晕 / 光柱 / 三层神光 / 徽章轨道环 /
        // 刻度细环 / 主题主环 / 高光扫掠 / 徽章水晶轨道 / 主题法阵地 + 涟漪 + 镜头光斑），取代经典环系与地面光效。
        private void BuildTierStage()
        {
            if (_ringOuter != null) _ringOuter.gameObject.SetActive(false);
            if (_tickRing != null) _tickRing.gameObject.SetActive(false);
            if (_arcRing != null) _arcRing.gameObject.SetActive(false);
            if (_ringMid != null) _ringMid.gameObject.SetActive(false);
            if (_ringInner != null) _ringInner.gameObject.SetActive(false);
            if (_ringCore != null) _ringCore.gameObject.SetActive(false);
            if (_groundGlow != null) _groundGlow.gameObject.SetActive(false);
            if (_groundFlare != null) _groundFlare.gameObject.SetActive(false);
            if (_groundShadow != null) _groundShadow.gameObject.SetActive(false);
            if (_pillar != null) _pillar.gameObject.SetActive(false);
            for (int i = 0; i < _ripples.Count; i++) _ripples[i].gameObject.SetActive(false);

            _tkAura = CImage(_stage, "Tier aura", 0f, 0f, 728f, 728f, new Color(1f, 1f, 1f, 0f));
            _tkAura.sprite = ShowcaseSprites.TierTex(_tier, "aura");

            _tkPillar = CImage(_stage, "Tier pillar", 0f, 4f, 396f, 556f, new Color(1f, 1f, 1f, 0f));
            _tkPillar.sprite = ShowcaseSprites.TierTex(_tier, "pillar");

            // 三层神光：把经典舞台的 7 / (12+tier) / 5 束光搬进主题舞台，夹在光柱与环系之间
            _tkRayRoot = CNode(_stage, "Tier rays", 0f, 0f, PanelW, PanelH);
            for (int j = 0; j < _raysBack.Count; j++) AdoptTierRay(_raysBack[j]);
            for (int j = 0; j < _rays.Count; j++) AdoptTierRay(_rays[j]);
            for (int j = 0; j < _raysFront.Count; j++) AdoptTierRay(_raysFront[j]);

            _tierBackdrop = CNode(_stage, "Tier signature backdrop", 0f, 0f, PanelW, PanelH).gameObject.AddComponent<TierBackdrop>();
            _tierBackdrop.Configure(_tier);

            _tkOrbit = CImage(_stage, "Tier orbit", 0f, 0f, 604f, 604f, new Color(1f, 1f, 1f, 0f));
            _tkOrbit.sprite = ShowcaseSprites.TierTex(_tier, "ring_orbit");

            _tkFine = CImage(_stage, "Tier fine", 0f, 0f, 460f, 460f, new Color(1f, 1f, 1f, 0f));
            _tkFine.sprite = ShowcaseSprites.TierTex(_tier, "ring_fine");

            _tkMain = CImage(_stage, "Tier main", 0f, 0f, 440f, 440f, new Color(1f, 1f, 1f, 0f));
            _tkMain.sprite = ShowcaseSprites.TierTex(_tier, "ring_main");

            _tkSweep = CImage(_stage, "Tier sweep", 0f, 0f, 440f, 440f, new Color(1f, 1f, 1f, 0f));
            _tkSweep.sprite = ShowcaseSprites.TideOrbit;

            int gemN = TierGemCount[Mathf.Clamp(_tier, 0, 7)];
            for (int k = 0; k < gemN; k++)
            {
                float gsz = TierGemSize[Mathf.Clamp(_tier, 0, 7)] * (k % 2 == 0 ? 1f : 0.72f);
                Image gem = CImage(_stage, "Tier gem " + k, 0f, 0f, gsz, gsz, new Color(1f, 1f, 1f, 0f));
                gem.sprite = ShowcaseSprites.TierTex(_tier, "gem");
                _tkGems.Add(gem);
            }

            _tkFloor = CImage(_stage, "Tier floor", 0f, GroundY, 608f, 228f, new Color(1f, 1f, 1f, 0f));
            _tkFloor.sprite = ShowcaseSprites.TierTex(_tier, "floor");

            for (int r = 0; r < 3; r++)
            {
                Image rip = CImage(_stage, "Tier ripple " + r, 0f, GroundY, 462f, 115.5f, new Color(1f, 1f, 1f, 0f));
                rip.sprite = ShowcaseSprites.TierTex(_tier, "ripple");
                _tkRipples.Add(rip);
            }

            _tkFlare = CImage(_stage, "Tier flare", 0f, GroundY + 4f, 510f, 45f, new Color(1f, 1f, 1f, 0f));
            _tkFlare.sprite = ShowcaseSprites.Flare;
        }

        private void AdoptTierRay(Image ray)
        {
            if (ray == null) return;
            ray.rectTransform.SetParent(_tkRayRoot, false);
            ray.rectTransform.anchoredPosition = Vector2.zero;
        }

        private void BuildMotif()
        {
            int n = _style.Particles;
            switch (_style.Motif)
            {
                case ShowcaseMotif.Halo:
                    for (int i = 0; i < n; i++)
                    {
                        Image im = CImage(_motifRoot, "Halo mote " + i, 0f, 0f, 16f, 16f, _bright);
                        im.sprite = ShowcaseSprites.Glow;
                        _motif.Add(MakeParticle(im, Frac(i * 0.6180339f + 0.07f)));
                    }
                    break;
                case ShowcaseMotif.Motes:
                    for (int i = 0; i < n; i++)
                    {
                        float sz = 10f + (i % 4) * 3f;
                        Image im = CImage(_motifRoot, "Mote " + i, 0f, 0f, sz, sz, _bright);
                        im.sprite = ShowcaseSprites.Glow;
                        _motif.Add(MakeParticle(im, Frac(i * 0.6180339f + 0.07f)));
                    }
                    break;
                case ShowcaseMotif.Orbits:
                {
                    // 轨道导线（椭圆细环，位于光点之下，缓慢呼吸）
                    Image g1 = CImage(_motifRoot, "Orbit guide a", 0f, 14f, 452f, 326f, Alpha(_bright, 0.10f));
                    g1.sprite = ShowcaseSprites.Ring;
                    _motifExtras.Add(g1);
                    Image g2 = CImage(_motifRoot, "Orbit guide b", 0f, 14f, 543f, 391f, Alpha(_bright, 0.08f));
                    g2.sprite = ShowcaseSprites.Ring;
                    _motifExtras.Add(g2);
                    for (int i = 0; i < n; i++)
                    {
                        Image im = CImage(_motifRoot, "Orbit " + i, 0f, 0f, 12f, 12f, _bright);
                        im.sprite = ShowcaseSprites.Glow;
                        _motif.Add(MakeParticle(im, Frac(i * 0.6180339f + 0.07f)));
                    }
                    break;
                }
                case ShowcaseMotif.Shards:
                    for (int i = 0; i < n; i++)
                    {
                        float sz = 20f + (i % 3) * 6f;
                        Image im = CImage(_motifRoot, "Shard " + i, 0f, 0f, sz, sz, _bright);
                        im.sprite = ShowcaseSprites.Diamond;
                        _motif.Add(MakeParticle(im, Frac(i * 0.6180339f + 0.07f)));
                    }
                    break;
                case ShowcaseMotif.Stars:
                    for (int i = 0; i < n; i++)
                    {
                        float sz = 20f + (i % 4) * 5f;
                        Image im = CImage(_motifRoot, "Star " + i, 0f, 0f, sz, sz, _bright);
                        im.sprite = ShowcaseSprites.Sparkle;
                        _motif.Add(MakeParticle(im, Frac(i * 0.6180339f + 0.07f)));
                    }
                    break;
                case ShowcaseMotif.Ribbons:
                    // v2.7 棱彩档：14 枚上升的彩色棱镜星尘（PNG 四芒星 × 棱彩色，UpdateMotif 中驱动）
                    for (int i = 0; i < 14; i++)
                    {
                        float baseSz = 16f + 14f * Frac(i * 0.6180339f + 0.17f);
                        Image im = CImage(_motifRoot, "Prism star " + i, 0f, 0f, baseSz, baseSz, PrismColors[i % 6]);
                        im.sprite = ShowcaseSprites.PrismStarTex;
                        _motif.Add(MakeParticle(im, Frac(i * 0.6180339f + 0.17f)));
                    }
                    break;
                case ShowcaseMotif.HaloGold:
                    // v2.8 传说档：金弧环由主题 PNG 舞台（王冠主环）取代，母题只保留金辉星芒与上浮金粒
                    for (int i = 0; i < n; i++)
                    {
                        bool crown = i < 16;
                        float sz = crown ? 22f : 12f;
                        Image im = CImage(_motifRoot, "Gold " + i, 0f, 0f, sz, sz, new Color(1f, 0.86f, 0.42f));
                        im.sprite = crown ? ShowcaseSprites.PrismStarTex : ShowcaseSprites.Glow;
                        _motif.Add(MakeParticle(im, Frac(i * 0.6180339f + 0.07f)));
                    }
                    break;
                case ShowcaseMotif.Tentacle:
                    BuildAbyss();
                    break;
            }
        }

        // ---------- 畸变档「克苏鲁狂舞」：魔法阵 + 12 条腐化触手狂舞 + 邪眼/电弧/孢子/毒液滴/心跳血暗角 ----------

        // 触手贴图（a/b/c/d，v2.9.3 直身锥形）尖端锚点（归一化 x、y，自底边起算）与贴图像素高度；与预览脚本 ARM_TIP / 贴图实际尺寸一致
        // v3.38.2：触手改用「邪神赐福」界面同源的暗铜古神触手，并两次缩细（约原宽 48%，512×{1296,1152,1344,960}，逐行居中到 x=0.5），尖端锚点为贴图顶点。
        private static readonly float[] AbyssTipX = { 0.4994f, 0.4989f, 0.4986f, 0.4994f };
        private static readonly float[] AbyssTipY = { 0.9992f, 0.9991f, 0.9993f, 0.9990f };
        private static readonly float[] AbyssArmH = { 1296f, 1152f, 1344f, 960f };

        private void BuildAbyss()
        {
            // v2.9 畸变档舞台：PNG 贴图（心跳血色暗角 / 深渊漩涡 / 对飘雾带 / 暗处邪眼 / 地面光池 / 符文召唤阵双环 / 电弧 / 12 条触手 / 孢子 / 毒液滴）
            _abVeil = CImage(_motifRoot, "Abyss veil", 0f, 0f, PanelW + 80f, PanelH + 80f, new Color(0.55f, 0.05f, 0.30f, 0f));
            _abVeil.sprite = ShowcaseSprites.BloodVignette;

            _abVortex = CImage(_motifRoot, "Abyss vortex", 0f, -16f, 780f, 780f, new Color(1f, 1f, 1f, 0f));
            _abVortex.sprite = ShowcaseSprites.AbyssVortexTex;

            _abMistA = CImage(_motifRoot, "Abyss mist a", 0f, -70f, 900f, 320f, new Color(1f, 1f, 1f, 0f));
            _abMistA.sprite = ShowcaseSprites.AbyssMistTex;
            _abMistB = CImage(_motifRoot, "Abyss mist b", 0f, 46f, 940f, 340f, new Color(1f, 1f, 1f, 0f));
            _abMistB.sprite = ShowcaseSprites.AbyssMistTex;
            _abMistB.rectTransform.localScale = new Vector3(1f, -1f, 1f);

            // 暗处邪眼（雾带之上、魔法阵与触手之下）：毒绿瞳 7 枚 + 血红瞳 2 枚，周期浮现、盯视、眨眼、淡出
            AddAbyssEye(-345f, 168f, 80f, 0.00f, 4.3f, 0.13f, false);
            AddAbyssEye(348f, 158f, 86f, 0.45f, 5.1f, 0.37f, true);
            AddAbyssEye(-306f, 32f, 62f, 0.20f, 3.7f, 0.61f, false);
            AddAbyssEye(318f, 20f, 70f, 0.72f, 4.6f, 0.83f, false);
            AddAbyssEye(-228f, 214f, 54f, 0.55f, 4.0f, 0.27f, false);
            AddAbyssEye(246f, 208f, 58f, 0.15f, 4.9f, 0.52f, false);
            AddAbyssEye(-356f, -82f, 66f, 0.80f, 5.4f, 0.71f, true);
            AddAbyssEye(360f, -92f, 72f, 0.35f, 4.2f, 0.94f, false);
            AddAbyssEye(32f, 232f, 50f, 0.62f, 3.9f, 0.18f, false);

            _abFloorGlow = CImage(_motifRoot, "Abyss floor glow", 0f, MagicY - 10f, 660f, 250f, new Color(1f, 1f, 1f, 0f));
            _abFloorGlow.sprite = ShowcaseSprites.AbyssFloorGlowTex;

            // 召唤阵：先让方形贴图在自身平面上旋转，再由父节点压扁成地面透视椭圆；
            // 不能直接压扁 RectTransform 后再绕 Z 旋转，否则椭圆会跟着转成竖立的圆环。
            _abCircleOutSquash = CNode(_motifRoot, "Abyss circle outer squash", 0f, MagicY, 508f, 508f);
            _abCircleOutSquash.localScale = new Vector3(1f, MagicSquash, 1f);
            _abCircleOut = CImage(_abCircleOutSquash, "Abyss circle outer", 0f, 0f, 508f, 508f, new Color(1f, 1f, 1f, 0f));
            _abCircleOut.sprite = ShowcaseSprites.AbyssCircleOuterTex;
            _abCircleInSquash = CNode(_motifRoot, "Abyss circle inner squash", 0f, MagicY, 508f, 508f);
            _abCircleInSquash.localScale = new Vector3(1f, MagicSquash, 1f);
            _abCircleIn = CImage(_abCircleInSquash, "Abyss circle inner", 0f, 0f, 508f, 508f, new Color(1f, 1f, 1f, 0f));
            _abCircleIn.sprite = ShowcaseSprites.AbyssCircleInnerTex;

            _abCoreGlow = CImage(_motifRoot, "Abyss core glow", 0f, MagicY - 2f, 260f, 90f, Alpha(new Color(150f / 255f, 242f / 255f, 1f), 0f));
            _abCoreGlow.sprite = ShowcaseSprites.Glow;

            // 电弧：自魔法阵边缘短促迸出的紫白闪电（pivot 底中，向外劈）
            AddAbyssArc(-190f, -58f, 310f, 42f, 0.37f, 2.3f, true);
            AddAbyssArc(190f, -60f, 300f, -42f, 0.61f, 2.9f, false);
            AddAbyssArc(-92f, -128f, 250f, 72f, 0.83f, 2.1f, false);
            AddAbyssArc(95f, -128f, 260f, -72f, 1.07f, 2.6f, true);
            AddAbyssArc(0f, -150f, 170f, 176f, 0.47f, 3.1f, false);

            // 12 条腐化章鱼触手（先远层 5 条，后近层 7 条）：直身锥形贴图 + 16 段 FK，自阵内钻出 → 弯曲、摇曳、卷尖、乱探
            // v3.38.2：12 条触手根部在法阵内左右对称、近远交替排开（约每 37~43px 一根，最外到 ±230px），外圈向外扇开；
            // 配合约再缩窄 30% 的触手贴图，彼此留出明显空隙、不再叠成一堆。
            // 姿态原型 arch：0=claw 内卷利爪 / 1=fern 外展卷须 / 2=sway S形扭摆 / 3=lash 甩鞭乱探（与预览脚本 STAGE_ARMS 同表）
            // (far, kind, x, y, k, rot, flip, sway, freq, ph, alpha, tr, tg, tb, delay, arch)
            AddAbyssArm(true, 2, -230f, -102f, 0.200f, -44f, true, 10.0f, 1.35f, 1.6f, 0.64f, 0.52f, 0.44f, 0.82f, 0.20f, 1);
            AddAbyssArm(true, 0, -155f, -108f, 0.215f, -29f, false, 8.5f, 1.05f, 2.4f, 0.72f, 0.60f, 0.52f, 0.88f, 0.14f, 2);
            AddAbyssArm(true, 2, -75f, -106f, 0.225f, -14f, true, 8.0f, 1.25f, 4.2f, 0.68f, 0.54f, 0.46f, 0.84f, 0.18f, 3);
            AddAbyssArm(true, 1, 75f, -110f, 0.225f, 14f, false, 9.0f, 1.15f, 0.6f, 0.72f, 0.60f, 0.52f, 0.88f, 0.10f, 2);
            AddAbyssArm(true, 2, 155f, -104f, 0.215f, 29f, true, 9.5f, 1.10f, 5.1f, 0.66f, 0.54f, 0.46f, 0.84f, 0.22f, 1);
            AddAbyssArm(true, 3, 230f, -102f, 0.200f, 44f, false, 10.0f, 1.30f, 3.1f, 0.64f, 0.52f, 0.44f, 0.82f, 0.24f, 1);
            AddAbyssArm(false, 0, -196f, -92f, 0.265f, -38f, true, 12.0f, 1.35f, 1.2f, 0.98f, 1f, 1f, 1f, 0.02f, 1);
            AddAbyssArm(false, 2, -112f, -100f, 0.255f, -24f, true, 12.5f, 1.70f, 3.4f, 0.92f, 0.96f, 0.94f, 1f, 0.06f, 2);
            AddAbyssArm(false, 3, -32f, -109f, 0.240f, -8f, false, 11.0f, 1.45f, 2.9f, 0.95f, 0.92f, 0.90f, 1f, 0.11f, 3);
            AddAbyssArm(false, 3, 32f, -113f, 0.235f, 8f, true, 10.0f, 1.40f, 3.9f, 0.88f, 0.90f, 0.88f, 1f, 0.13f, 3);
            AddAbyssArm(false, 1, 112f, -110f, 0.255f, 24f, true, 11.5f, 1.55f, 5.6f, 0.95f, 0.92f, 0.90f, 1f, 0.08f, 0);
            AddAbyssArm(false, 2, 196f, -94f, 0.265f, 38f, false, 12.0f, 1.20f, 4.4f, 0.92f, 0.96f, 0.94f, 1f, 0.05f, 0);

            // v3.43.1：触手根部柔雾/暗影遮罩（在全部触手之后、魔法阵与核心辉光之前绘制）：
            // 贴图根部已做圆角+羽化柔焦，再叠一层暗紫柔边暗影与薄紫雾，让根部与地面融在一起、看不出从哪钻出。
            AddAbyssRootHaze(-150f, -94f, 210f, 82f, 0.40f, new Color(0.36f, 0.20f, 0.58f), 4.1f, 5f);
            AddAbyssRootHaze(-50f, -95f, 230f, 86f, 0.44f, new Color(0.36f, 0.20f, 0.58f), 5.6f, 5f);
            AddAbyssRootHaze(60f, -95f, 230f, 86f, 0.44f, new Color(0.36f, 0.20f, 0.58f), 1.9f, 5f);
            AddAbyssRootHaze(160f, -94f, 210f, 82f, 0.40f, new Color(0.36f, 0.20f, 0.58f), 3.3f, 5f);
            AddAbyssRootHaze(0f, -100f, 520f, 105f, 0.72f, new Color(0.045f, 0.015f, 0.08f), 0.3f, 7f);
            AddAbyssRootHaze(-186f, -98f, 150f, 72f, 0.86f, new Color(0.045f, 0.015f, 0.085f), 1.1f, 4f);
            AddAbyssRootHaze(-116f, -101f, 160f, 76f, 0.88f, new Color(0.045f, 0.015f, 0.085f), 2.3f, 4f);
            AddAbyssRootHaze(-46f, -104f, 166f, 80f, 0.90f, new Color(0.045f, 0.015f, 0.085f), 3.7f, 4f);
            AddAbyssRootHaze(28f, -104f, 166f, 80f, 0.90f, new Color(0.045f, 0.015f, 0.085f), 5.1f, 4f);
            AddAbyssRootHaze(102f, -101f, 160f, 76f, 0.88f, new Color(0.045f, 0.015f, 0.085f), 0.7f, 4f);
            AddAbyssRootHaze(180f, -98f, 150f, 72f, 0.86f, new Color(0.045f, 0.015f, 0.085f), 2.9f, 4f);

            // v3.43.1：根部前景紫雾带（在触手/根部暗影之上、魔法阵之下缓慢飘动），进一步糊住触手根部与地面的交界
            _abRootMist = CImage(_motifRoot, "Abyss root mist", 0f, MagicY - 12f, 780f, 190f, new Color(0.72f, 0.58f, 1f, 0f));
            _abRootMist.sprite = ShowcaseSprites.AbyssMistTex;

            // 上浮孢子 / 余烬 22 枚
            for (int i = 0; i < 22; i++) AddAbyssMote(i);
            // 毒液滴 4 枚（从近层触手尖端滴落）
            for (int j = 0; j < 4; j++) AddAbyssDrip(j);

            // v3.38.0：把双层魔法阵与核心辉光压到触手根段之上（同一图层融合），
            // 触手根都被内阵圆环「托住」，看起来是从法阵里钻出来的，而不是贴在法阵前面。
            try { _abCircleOutSquash.SetAsLastSibling(); } catch { }
            try { _abCircleInSquash.SetAsLastSibling(); } catch { }
            try { _abCoreGlow.rectTransform.SetAsLastSibling(); } catch { }
        }

        private void AddAbyssEye(float x, float y, float size, float phase, float period, float seed, bool red)
        {
            Color tint = red ? new Color(1f,.29f,.13f) : new Color(.68f,.23f,.94f);
            var glow=CImage(_motifRoot,"Ember",x,y,size*2f,size,Alpha(tint,0f));
            glow.sprite=ShowcaseSprites.Glow;
            var eye=CImage(_motifRoot,"Watcher",x,y,size*1.48f,size*.87f,Alpha(Color.white,0f));
            eye.sprite=WatchFrame(2);
            _abyssEyes.Add(new AbyssEye { Eye=eye, Glow=glow, X=x,Y=y,Size=size,Seed=seed,Period=period,Phase=phase,Tint=tint });
        }

        private static readonly Sprite[] WatchFrames=new Sprite[3];
        private static Sprite WatchFrame(int i)
        {
            if(WatchFrames[i]==null) WatchFrames[i]=DredgeFishingMod.LoadUiSprite("sanity_eye_"+(2+i)+".png");
            return WatchFrames[i] ?? ShowcaseSprites.AbyssEyeTex;
        }

        private void AddAbyssArc(float x, float y, float len, float rot, float seed, float rate, bool cyan)
        {
            Image arc = CImage(_motifRoot, "Abyss arc", x, y, len * 0.23f, len, Alpha(Color.white, 0f));
            arc.sprite = ShowcaseSprites.AbyssArcTex;
            arc.rectTransform.pivot = new Vector2(0.5f, 0f);
            arc.rectTransform.anchoredPosition = new Vector2(x, y);
            Color tint = cyan ? new Color(0.62f, 0.95f, 1f) : new Color(1f, 0.86f, 1f);
            _abyssArcs.Add(new AbyssArc { Img = arc, X = x, Y = y, Len = len, Seed = seed, Rate = rate, BaseRot = rot, Tint = tint });
        }

        private void AddAbyssMote(int i)
        {
            float seed = (i * 0.618034f + 0.07f) % 1f;
            Color tint = i % 3 == 0 ? new Color(1f, 0.38f, 0.58f) : (i % 3 == 1 ? new Color(0.62f, 0.48f, 1f) : new Color(0.50f, 1f, 0.84f));
            float size = 10f + (i % 3) * 5f;
            Image img = CImage(_motifRoot, "Abyss mote " + i, 0f, -120f, size, size, Alpha(tint, 0f));
            img.sprite = ShowcaseSprites.Glow;
            _abyssMotes.Add(new AbyssMote { Img = img, Seed = seed, Spd = 0.16f + 0.14f * (((i * 37) % 10) / 10f), Swing = 60f + 150f * seed, Size = size, Tint = tint });
        }

        private void AddAbyssDrip(int j)
        {
            Image img = CImage(_motifRoot, "Abyss drip " + j, 0f, 0f, 12f, 12f, Alpha(new Color(0.68f, 0.30f, 0.92f), 0f));
            img.sprite = ShowcaseSprites.Glow;
            _abyssDrips.Add(new AbyssDrip { Img = img, Phase = j * 0.27f, Seed = 0.37f + j * 1.7f });
        }

        private void AddAbyssArm(bool far, int kind, float x, float y, float k, float rot, bool flip,
            float sway, float freq, float ph, float alpha, float tr, float tg, float tb, float delay, int arch)
        {
            int B = ShowcaseSprites.AbyssArmBands;
            // v3.38.2：触手根铺到法阵内侧整个直径（不再乘 0.76 挤在中心），再配合法阵压在根段之上；
            // 根部自然从法阵内伸出、彼此留出间距，y 略贴近地面椭圆中心线。
            y = MagicY + (y - MagicY) * 0.50f - 1.0f;
            Image[] bands = new Image[B];
            for (int b = 0; b < B; b++)
            {
                Sprite sp = ShowcaseSprites.AbyssArmBand(kind, b);
                float bw = sp.rect.width * k;
                float bh = sp.rect.height * k;
                Image img = CImage(_motifRoot, "Abyss arm " + kind + " b" + b, x, y, bw, bh, new Color(1f, 1f, 1f, 0f));
                img.sprite = sp;
                img.rectTransform.pivot = new Vector2(0.5f, sp.rect.height > 0f ? sp.pivot.y / sp.rect.height : 0f);
                img.rectTransform.anchoredPosition = new Vector2(x, y);
                bands[b] = img;
            }
            _abyssArms.Add(new AbyssArm
            {
                Bands = bands,
                Far = far,
                Flip = flip,
                Kind = kind,
                Arch = arch,
                X = x,
                Y = y,
                K = k,
                Rot = rot,
                Sway = sway,
                Freq = freq,
                Ph = ph,
                Alpha = alpha,
                Delay = delay,
                Tint = new Color(tr, tg, tb, 1f)
            });
        }

        // v3.43.1：一条根部柔雾/暗影（Glow 柔边光斑，颜色由 tint 决定，绘制顺序在触手之后、魔法阵之前）
        private void AddAbyssRootHaze(float x, float y, float w, float h, float alpha, Color tint, float phase, float drift)
        {
            Color c = Alpha(tint, 0f);
            Image img = CImage(_motifRoot, "Abyss root haze", x, y, w, h, c);
            img.sprite = ShowcaseSprites.Glow;
            _abRootHaze.Add(new AbyssRootHaze { Img = img, BaseColor = tint, BaseAlpha = alpha, Phase = phase, X = x, Y = y, Drift = drift });
        }

        // Root stays planted. Absolute tangents carry a delayed wave up the arm.
        private static float AbyssBandAngle(AbyssArm arm, float age, int b)
        {
            float s = (b + .5f) / ShowcaseSprites.AbyssArmBands;
            float side = Mathf.Sign(arm.Rot);
            float beat = age * arm.Freq * 1.29f + arm.Ph;
            float lean = arm.Rot * (.91f - .25f*s);
            float sway = arm.Sway * (1.24f + .31f*s) * Mathf.Sin(beat - 2.65f*s);
            float flex = arm.Sway * (1.12f + .14f*arm.Arch) * Mathf.Sin(beat*1.47f - 6.4f*s + arm.Ph);
            float hook = arm.Sway * s*s * (1.84f*Mathf.Sin(beat - 4.3f*s) - side*(1.32f + .28f*arm.Arch));
            float deg = lean + (.21f+.79f*s)*sway + Mathf.Sin(Mathf.PI*s)*flex + hook;
            return -deg * Mathf.Deg2Rad;
        }

        private void UpdateAbyss(float age, float fadeIn, float decay)
        {
            // 0) 心跳式血色暗角：咚-哒 双拍脉动 + 缓慢呼吸
            float beat = Mathf.Repeat(age * 1.35f, 1f);
            float hb = Mathf.Exp(-Mathf.Pow((beat - 0.06f) / 0.075f, 2f)) + 0.55f * Mathf.Exp(-Mathf.Pow((beat - 0.24f) / 0.075f, 2f));
            _abVeil.color = Alpha(new Color(0.55f, 0.05f, 0.30f), (0.16f + 0.26f * hb) * fadeIn);

            // 1) 深渊漩涡：逆向快旋 + 心跳放大
            float vs = 1.04f + 0.035f * Mathf.Sin(age * 1.6f) + 0.05f * hb + decay * 0.08f;
            _abVortex.rectTransform.localScale = new Vector3(vs, vs, 1f);
            _abVortex.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * 14f);
            _abVortex.color = Alpha(new Color(0.86f, 0.80f, 1f), (0.62f + 0.08f * Mathf.Sin(age * 1.9f)) * fadeIn);

            // 2) 对飘雾带：左右错向急速漂浮
            float fa = Mathf.Clamp01(age / 0.42f);
            _abMistA.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(age * 0.34f) * 54f, -70f);
            _abMistA.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5.5f * Mathf.Sin(age * 0.27f));
            _abMistA.color = Alpha(Color.white, (0.50f + 0.07f * Mathf.Sin(age * 1.5f)) * fa);
            _abMistB.rectTransform.anchoredPosition = new Vector2(-Mathf.Sin(age * 0.38f + 1.2f) * 58f, 46f);
            _abMistB.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f * Mathf.Sin(age * 0.30f + 0.5f));
            _abMistB.color = Alpha(new Color(0.66f, 0.60f, 0.96f), (0.40f + 0.07f * Mathf.Sin(age * 1.25f + 0.7f)) * fa);

            // 3) 暗处邪眼：周期浮现 → 盯视微转晃动 → 两次眨眼（纵向压扁）→ 淡出
            for (int i = 0; i < _abyssEyes.Count; i++)
            {
                AbyssEye e = _abyssEyes[i];
                float cyc = Mathf.Repeat(age / e.Period + e.Phase, 1f);
                float aIn = SmoothStep(.02f,.20f,cyc)*(1f-SmoothStep(.58f,.8f,cyc));
                float blink = Mathf.Abs(cyc-(.3f+.2f*e.Seed))*e.Period;
                float lid = aIn*SmoothStep(.038f,.12f,blink);
                Vector2 ep = new Vector2(e.X + Mathf.Sin(age*.5f+e.Seed*5.1f)*5f,e.Y+Mathf.Sin(age*.37f+e.Seed*3.3f)*4f);
                e.Eye.rectTransform.anchoredPosition=ep;
                e.Eye.sprite=WatchFrame(lid<.17f ? 2 : lid<.61f ? 1 : 0);
                e.Eye.rectTransform.localRotation=Quaternion.Euler(0f,0f,-Mathf.Sign(e.X)*(4f+7f*e.Seed));
                e.Eye.color=Alpha(Color.white,aIn*fadeIn);
                if (e.Glow != null)
                {
                    e.Glow.rectTransform.anchoredPosition = ep;
                    float gl = (0.30f + 0.20f * Mathf.Sin(age * 4.6f + e.Seed * 11f)) * (0.4f + 0.6f * lid);
                    e.Glow.color = Alpha(e.Tint, Mathf.Clamp01(aIn * gl * fadeIn));
                }
            }

            // 4) 地面光池
            float fs = 1f + 0.025f * Mathf.Sin(age * 2.2f) + 0.03f * hb;
            _abFloorGlow.rectTransform.localScale = new Vector3(fs, 1f, 1f);
            _abFloorGlow.color = Alpha(Color.white, (0.86f + 0.10f * Mathf.Sin(age * 2.0f + 0.4f) + 0.08f * hb) * fadeIn);

            // 5) 召唤阵双环（保留）：弹出 + 心跳呼吸；外符文环 -13°/s、内六芒星邪眼阵逆转 +8.5°/s
            float pop = 0.42f + 0.58f * BackOut(Mathf.Clamp01(age / 0.55f));
            float br = 1f + 0.02f * Mathf.Sin(age * 2.1f) + 0.02f * hb;
            _abCircleOut.rectTransform.localScale = new Vector3(pop * br, pop * br, 1f);
            _abCircleOut.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * 13f);
            _abCircleOut.color = Alpha(Color.white, (0.96f + 0.04f * Mathf.Sin(age * 2.6f)) * fadeIn);
            float isc = 1f + 0.022f * Mathf.Sin(age * 2.4f + 0.8f) + 0.015f * hb;
            _abCircleIn.rectTransform.localScale = new Vector3(pop * isc, pop * isc, 1f);
            _abCircleIn.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * 8.5f);
            _abCircleIn.color = Alpha(Color.white, (0.92f + 0.08f * Mathf.Sin(age * 3.0f + 0.4f)) * fadeIn);
            _abCoreGlow.color = Alpha(new Color(0.55f, 1f, 0.90f), (0.42f + 0.15f * Mathf.Sin(age * 2.8f + 1.0f) + 0.25f * hb) * fadeIn);

            // 6) 电弧：短促爆闪（每道按各自节拍闪烁，位置角度每次跳动）
            for (int i = 0; i < _abyssArcs.Count; i++)
            {
                AbyssArc a = _abyssArcs[i];
                float cyc = Mathf.Repeat(age * a.Rate + a.Seed, 1f);
                float k = 1f - cyc / 0.16f;
                float al = (cyc < 0.16f && age > 0.30f) ? Mathf.Clamp01(k) * (0.55f + 0.45f * Mathf.Sin(age * 91f + a.Seed * 43f)) * fadeIn : 0f;
                int burst = (int)(age * a.Rate + a.Seed);
                float jrot = Mathf.Sin(burst * 7.31f + a.Seed * 17f) * 22f;
                a.Img.rectTransform.anchoredPosition = new Vector2(a.X, a.Y);
                a.Img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, a.BaseRot + jrot);
                a.Img.rectTransform.sizeDelta = new Vector2(a.Len * 0.23f, a.Len * (0.72f + 0.28f * Mathf.Clamp01(k)));
                a.Img.color = Alpha(a.Tint, al);
            }

            // 7) 触手群：12 条腐化触手自阵内钻出 → 软体 FK 狂舞（沿长度分段弯曲：逐段滞后行波 + 根稳梢甩 + 扑击脉冲 + 高频颤动）
            int bands = ShowcaseSprites.AbyssArmBands;
            for (int i = 0; i < _abyssArms.Count; i++)
            {
                AbyssArm arm = _abyssArms[i];
                float gk = Mathf.Clamp01((age - arm.Delay) / 0.55f);
                float grow = 0.26f + 0.74f * EaseOutCubic(gk);
                float gs = grow;
                float al = arm.Alpha * SmoothStep(0f, 0.20f, gk) * fadeIn;
                int kd = Mathf.Clamp(arm.Kind, 0, 3);
                float hpx = AbyssArmH[kd];
                float bandPx = (int)hpx / bands;
                float rowTip = AbyssTipY[kd] * hpx;
                // 贴图段尺寸已乘过 arm.K，接点步进 / 尖端坐标也必须按同一比例 ksc（arm.K * gs）累计，
                // 否则 16 段带重叠的小图会按未缩放的段高散开成一地碎块（与预览脚本 ksc 对齐）。
                float ksc = arm.K * gs;
                float px = arm.X, py = arm.Y;
                float tx = px, ty = py;
                bool tipSet = false;
                for (int b = 0; b < bands; b++)
                {
                    float th = AbyssBandAngle(arm, age, b);
                    Image img = arm.Bands[b];
                    img.rectTransform.anchoredPosition = new Vector2(px, py);
                    img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, th * Mathf.Rad2Deg);
                    img.rectTransform.localScale = new Vector3(arm.Flip ? -gs : gs, gs, 1f);
                    img.color = Alpha(arm.Tint, al);
                    if (!tipSet && (b == bands - 1 || (rowTip >= b * bandPx && rowTip < (b + 1) * bandPx)))
                    {
                        float lx0 = AbyssTipX[kd] - 0.5f;
                        if (arm.Flip) lx0 = -lx0;
                        float lx = lx0 * 512f * ksc;
                        float ly = (rowTip - b * bandPx) * ksc;
                        tx = px + lx * Mathf.Cos(th) - ly * Mathf.Sin(th);
                        ty = py + lx * Mathf.Sin(th) + ly * Mathf.Cos(th);
                        tipSet = true;
                    }
                    if (b < bands - 1)
                    {
                        px += -Mathf.Sin(th) * bandPx * ksc;
                        py += Mathf.Cos(th) * bandPx * ksc;
                    }
                }
                if (i < _abyssTipBuf.Length) _abyssTipBuf[i] = new Vector2(tx, ty);
            }

            // 7.1) 触手根部柔雾/暗影：缓慢呼吸 + 轻微漂移，压住根部与地面的接缝
            for (int i = 0; i < _abRootHaze.Count; i++)
            {
                AbyssRootHaze hz = _abRootHaze[i];
                float ha = hz.BaseAlpha * (0.86f + 0.14f * Mathf.Sin(age * 1.55f + hz.Phase)) * fadeIn;
                hz.Img.color = Alpha(hz.BaseColor, Mathf.Clamp01(ha));
                hz.Img.rectTransform.anchoredPosition = new Vector2(
                    hz.X + Mathf.Sin(age * 0.42f + hz.Phase) * hz.Drift,
                    hz.Y + Mathf.Sin(age * 0.55f + hz.Phase * 1.3f) * hz.Drift * 0.35f);
            }
            if (_abRootMist != null)
            {
                float rfa = Mathf.Clamp01(age / 0.45f);
                _abRootMist.rectTransform.anchoredPosition = new Vector2(
                    Mathf.Sin(age * 0.36f + 0.6f) * 30f,
                    MagicY - 12f + Mathf.Sin(age * 0.50f + 0.2f) * 3f);
                _abRootMist.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 3.2f * Mathf.Sin(age * 0.28f + 1.1f));
                _abRootMist.color = Alpha(new Color(0.72f, 0.58f, 1f), (0.34f + 0.07f * Mathf.Sin(age * 1.45f + 0.4f)) * rfa * fadeIn);
            }

            // 8) 上浮孢子 / 余烬：自魔法阵升起、左右飘摆
            for (int i = 0; i < _abyssMotes.Count; i++)
            {
                AbyssMote m = _abyssMotes[i];
                float lift = Mathf.Repeat(age * m.Spd + m.Seed, 1f);
                float y = -128f + lift * 400f;
                float x = Mathf.Sin(age * 0.85f + i * 1.9f + lift * 3.2f) * m.Swing;
                float a2 = Mathf.Sin(lift * Mathf.PI) * (0.50f + 0.28f * Mathf.Sin(age * 3.1f + i * 2.3f)) * fadeIn;
                m.Img.rectTransform.anchoredPosition = new Vector2(x, y);
                float ms = m.Size * (0.7f + 0.5f * Mathf.Sin(lift * Mathf.PI));
                m.Img.rectTransform.sizeDelta = new Vector2(ms, ms);
                m.Img.color = Alpha(m.Tint, Mathf.Clamp01(a2));
            }

            // 9) 毒液滴：从近层触手尖端滴落
            for (int j = 0; j < _abyssDrips.Count; j++)
            {
                AbyssDrip dr = _abyssDrips[j];
                int ai = 5 + (j * 3) % 7;
                Vector2 tip = _abyssTipBuf[Mathf.Clamp(ai, 0, _abyssTipBuf.Length - 1)];
                float dt = Mathf.Repeat(age * 0.85f + dr.Phase, 1f);
                float dy2 = 170f * dt + 210f * dt * dt;
                float dx2 = Mathf.Sin(dt * 5.2f + dr.Seed) * 4f;
                dr.Img.rectTransform.anchoredPosition = new Vector2(tip.x + dx2, tip.y - dy2);
                float dsz = 11f + 5f * Mathf.Sin(dt * 3.1f);
                dr.Img.rectTransform.sizeDelta = new Vector2(dsz, dsz * (1f + 0.35f * dt));
                float da = Mathf.Pow(1f - dt, 1.6f) * 0.85f * fadeIn * Mathf.Clamp01(age / 0.6f);
                dr.Img.color = Alpha(new Color(0.68f, 0.30f, 0.92f), da);
            }
        }

        // ---------- v2.8 畸变档入场：黑幕 → 门缝渐亮 → 帷幕撕开（门边光效 + 色散 + 碎屑），无触手 ----------

        private void BuildIntro()
        {
            _introRoot = CNode(transform, "Abyss intro", 0f, 0f, 1200f, 760f);
            _introGroup = _introRoot.gameObject.AddComponent<CanvasGroup>();
            _introGroup.ignoreParentGroups = true;
            _introGroup.blocksRaycasts = false;
            _introGroup.interactable = false;

            _introBlack = CImage(_introRoot, "Black", 0f, 0f, 2400f, 1600f, new Color(2f / 255f, 3f / 255f, 7f / 255f, 1f));

            // 黑暗中的深渊漩涡 + 紫雾（开场前 0.32s）
            _introVortex = CImage(_introRoot, "Intro vortex", 0f, 0f, 920f, 920f, new Color(0.52f, 0.48f, 0.74f, 0.12f));
            _introVortex.sprite = ShowcaseSprites.AbyssVortexTex;
            _introMist = CImage(_introRoot, "Mist", 0f, 0f, 860f, 720f, new Color(88f / 255f, 40f / 255f, 180f / 255f, 0.05f));
            _introMist.sprite = ShowcaseSprites.Glow;

            // 门缝微光（黑暗中裂开的第一线）
            _introSeamThin = CImage(_introRoot, "Seam thin", 0f, 0f, 30f, 840f, new Color(214f / 255f, 186f / 255f, 1f, 0f));
            _introSeamThin.sprite = ShowcaseSprites.Glow;
            _introSeamCore = CImage(_introRoot, "Seam core", 0f, 0f, 9f, 780f, new Color(1f, 1f, 1f, 0f));
            _introSeamCore.sprite = ShowcaseSprites.Glow;

            // 门缝三层强光（宽紫晕 / 青白中光 / 白炽芯）
            _introGlowWide = CImage(_introRoot, "Seam wide", 0f, 0f, 640f, 780f, new Color(122f / 255f, 110f / 255f, 1f, 0f));
            _introGlowWide.sprite = ShowcaseSprites.Glow;
            _introGlowMid = CImage(_introRoot, "Seam mid", 0f, 0f, 150f, 900f, new Color(212f / 255f, 234f / 255f, 1f, 0f));
            _introGlowMid.sprite = ShowcaseSprites.Glow;
            _introGlowCore = CImage(_introRoot, "Seam core wide", 0f, 0f, 40f, 900f, new Color(1f, 1f, 1f, 0f));
            _introGlowCore.sprite = ShowcaseSprites.Glow;

            // 放射光柱：18 束（白炽主光 + 青/品红/紫棱镜色散副光）
            for (int k = 0; k < 18; k++)
            {
                float seed = Frac(k * 0.6180339f + 0.13f);
                bool main = k % 3 == 0;
                float w = main ? 30f + 44f * seed : 14f + 20f * seed;
                Image ray = CImage(_introRoot, "Intro ray " + k, 0f, 0f, w, 500f, new Color(1f, 1f, 1f, 0f));
                ray.sprite = ShowcaseSprites.Beam;
                ray.rectTransform.pivot = new Vector2(0.5f, 0f);
                ray.rectTransform.anchoredPosition = Vector2.zero;
                int kind = main ? 0 : (k % 3 == 1 ? 1 : (seed < 0.5f ? 2 : 3));
                _introRays.Add(new IntroRay { Image = ray, Seed = seed, Kind = kind, Index = k });
            }

            // 撕口飞溅的碎屑：34 枚（棱彩星屑 + 暗紫幕布碎片）
            for (int k = 0; k < 34; k++)
            {
                float r1 = Frac(k * 0.7548776f + 0.31f);
                float r2 = Frac(k * 0.382f + 0.57f);
                float r3 = Frac(k * 0.5137f + 0.19f);
                bool star = k % 4 == 0;
                Image im = CImage(_introRoot, "Intro debris " + k, 0f, 0f, 24f, 24f,
                    star ? new Color(1f, 1f, 1f, 0f) : new Color(16f / 255f, 8f / 255f, 34f / 255f, 0f));
                im.sprite = star ? ShowcaseSprites.PrismStarTex : ShowcaseSprites.Diamond;
                Image core = null;
                if (!star)
                {
                    core = CImage(im.transform, "Core", 0f, 0f, 10f, 10f, new Color(150f / 255f, 110f / 255f, 1f, 0f));
                    core.sprite = ShowcaseSprites.Diamond;
                }
                _introDebris.Add(new IntroDebris { Image = im, Core = core, R1 = r1, R2 = r2, R3 = r3, Star = star });
            }

            // 黑幕两半（760×920，锯齿发光撕裂边；右半镜像）
            _introCurtainL = CNode(_introRoot, "Curtain L", 0f, 0f, IntroCurtainW, IntroCurtainH);
            Image lBody = CImage(_introCurtainL, "Body", 0f, 0f, IntroCurtainW, IntroCurtainH, Color.white);
            lBody.sprite = ShowcaseSprites.CurtainBody;
            _introRimL = CImage(_introCurtainL, "Rim", 0f, 0f, IntroCurtainW, IntroCurtainH, Color.white);
            _introRimL.sprite = ShowcaseSprites.CurtainRim;

            _introCurtainR = CNode(_introRoot, "Curtain R", 0f, 0f, IntroCurtainW, IntroCurtainH);
            _introCurtainR.localScale = new Vector3(-1f, 1f, 1f);
            Image rBody = CImage(_introCurtainR, "Body", 0f, 0f, IntroCurtainW, IntroCurtainH, Color.white);
            rBody.sprite = ShowcaseSprites.CurtainBody;
            _introRimR = CImage(_introCurtainR, "Rim", 0f, 0f, IntroCurtainW, IntroCurtainH, Color.white);
            _introRimR.sprite = ShowcaseSprites.CurtainRim;
        }

        private void SetIntroActive(bool on)
        {
            _introVortex.enabled = !on;
            _introSeamThin.enabled = !on;
            _introSeamCore.enabled = !on;
            _introMist.enabled = true;
            _introGlowWide.enabled = on;
            _introGlowMid.enabled = on;
            _introGlowCore.enabled = on;
            for (int i = 0; i < _introRays.Count; i++) _introRays[i].Image.enabled = on;
            for (int i = 0; i < _introDebris.Count; i++)
            {
                _introDebris[i].Image.enabled = on;
                if (_introDebris[i].Core != null) _introDebris[i].Core.enabled = on;
            }
            _introCurtainL.gameObject.SetActive(on);
            _introCurtainR.gameObject.SetActive(on);
        }

        private void UpdateIntro(float t)
        {
            if (t < IntroLead)
            {
                _introBlack.enabled = true;
                _introBlack.color = new Color(2f / 255f, 3f / 255f, 7f / 255f, 1f);
                float k0 = SmoothStep(0.06f, IntroLead, t);
                SetIntroActive(false);
                _introVortex.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 34f);
                _introVortex.color = Alpha(new Color(0.52f, 0.48f, 0.74f), 0.12f + 0.24f * k0);
                _introMist.color = Alpha(new Color(88f / 255f, 40f / 255f, 180f / 255f), 0.05f + 0.11f * k0);
                _introSeamThin.rectTransform.sizeDelta = new Vector2(30f + 34f * k0, 840f);
                _introSeamThin.color = Alpha(new Color(214f / 255f, 186f / 255f, 1f), 0.50f * k0);
                _introSeamCore.rectTransform.sizeDelta = new Vector2(9f + 9f * k0, 780f);
                _introSeamCore.color = Alpha(Color.white, 0.60f * k0);
                return;
            }

            _introBlack.enabled = false;
            SetIntroActive(true);
            _introMist.color = Alpha(new Color(88f / 255f, 40f / 255f, 180f / 255f), 0f);

            float p = Mathf.Clamp01((t - IntroLead) / IntroTear);
            float pe = p * p * (3f - 2f * p);
            float dx = 790f * pe;
            float rot = 4.2f * pe;
            float seamA = Mathf.Clamp01(p / 0.09f);
            float rFade = 1f - SmoothStep(0.68f, 1f, p);

            // ---- A. 门缝强光（幕布之下、展示画面之上） ----
            _introGlowWide.rectTransform.sizeDelta = new Vector2(640f + 1100f * pe, 780f + 400f * pe);
            _introGlowWide.color = Alpha(new Color(122f / 255f, 110f / 255f, 1f), (0.30f + 0.28f * pe) * seamA * rFade);
            _introGlowMid.rectTransform.sizeDelta = new Vector2(150f + 760f * pe, 900f);
            _introGlowMid.color = Alpha(new Color(212f / 255f, 234f / 255f, 1f), (0.46f + 0.22f * pe) * seamA * rFade);
            _introGlowCore.rectTransform.sizeDelta = new Vector2(40f + 420f * pe, 900f);
            _introGlowCore.color = new Color(1f, 1f, 1f, (0.60f + 0.15f * pe) * seamA * rFade);

            // 放射光柱
            for (int i = 0; i < _introRays.Count; i++)
            {
                IntroRay ray = _introRays[i];
                int k = ray.Index;
                float seed = ray.Seed;
                float angDeg, len, w, a;
                Color col;
                if (ray.Kind == 0)
                {
                    angDeg = k * (360f / 18f) + 9f + 42f * pe + seed * 14f;
                    float flk = 0.5f + 0.5f * Mathf.Sin(t * 31f + k * 2.1f);
                    len = 460f + 760f * pe + seed * 160f;
                    a = (0.34f + 0.16f * flk) * seamA * (0.55f + 0.45f * pe) * rFade;
                    col = Color.Lerp(new Color(234f / 255f, 222f / 255f, 1f), Color.white, 0.55f + 0.40f * flk);
                    w = 30f + 44f * seed;
                }
                else
                {
                    int kk = k / 3;
                    float baseDeg = kk * 60f + 9f + 42f * pe;
                    float offDeg = Mathf.Rad2Deg * (0.16f + 0.10f * seed) * (k % 3 == 1 ? 1f : -1f);
                    angDeg = baseDeg + offDeg;
                    float flk = 0.5f + 0.5f * Mathf.Sin(t * 23f + k * 1.7f);
                    len = 380f + 620f * pe + seed * 140f;
                    Color baseCol;
                    if (k % 3 == 1) baseCol = new Color(118f / 255f, 226f / 255f, 1f);
                    else if (seed < 0.5f) baseCol = new Color(1f, 118f / 255f, 226f / 255f);
                    else baseCol = new Color(176f / 255f, 138f / 255f, 1f);
                    col = Color.Lerp(baseCol, Color.white, 0.15f);
                    a = (0.24f + 0.12f * flk) * seamA * (0.55f + 0.45f * pe) * rFade;
                    w = 14f + 20f * seed;
                }
                ray.Image.rectTransform.sizeDelta = new Vector2(w, len);
                ray.Image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angDeg - 90f);
                ray.Image.color = Alpha(col, a);
            }

            // ---- B. 碎屑 ----
            for (int k = 0; k < _introDebris.Count; k++)
            {
                IntroDebris db = _introDebris[k];
                float t0 = 0.02f + db.R1 * 0.72f;
                float tp = Mathf.Clamp01((p - t0) / 0.42f);
                bool on = tp > 0f && tp < 1f && seamA > 0.004f;
                db.Image.enabled = on;
                if (db.Core != null) db.Core.enabled = on;
                if (!on) continue;
                float e = EaseOutCubic(tp);
                float side = db.R2 > 0.44f ? 1f : -1f;
                float ey = (db.R3 - 0.5f) * 820f;
                float px = side * (10f + 560f * pe * (0.35f + 0.65f * db.R1) + e * (60f + 190f * db.R2));
                float py = -(ey * (0.55f + 0.45f * e) - 40f * tp + Mathf.Sin(tp * 6f + k) * 8f);
                if (db.Star)
                {
                    float a = (1f - tp) * 0.95f * seamA;
                    float sz = 26f + 34f * db.R3;
                    float s = sz * (0.6f + 0.6f * e);
                    db.Image.rectTransform.sizeDelta = new Vector2(s, s);
                    db.Image.rectTransform.anchoredPosition = new Vector2(px, py);
                    db.Image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * 23f + t * 150f);
                    db.Image.color = Alpha(Color.Lerp(PrismColors[k % 6], Color.white, 0.35f), a);
                }
                else
                {
                    float sz = 10f + 22f * db.R3;
                    float a = (1f - tp) * 0.88f * seamA;
                    float rotZ = k * 37f + t * 240f * (k % 2 == 0 ? 1f : -1f);
                    db.Image.rectTransform.sizeDelta = new Vector2(sz * (0.7f + 0.6f * e), sz * (0.5f + 0.5f * e));
                    db.Image.rectTransform.anchoredPosition = new Vector2(px, py);
                    db.Image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
                    db.Image.color = new Color(16f / 255f, 8f / 255f, 34f / 255f, a);
                    if (db.Core != null)
                    {
                        db.Core.rectTransform.sizeDelta = new Vector2(sz * 0.34f, sz * 0.34f);
                        db.Core.color = Alpha(Color.Lerp(new Color(150f / 255f, 110f / 255f, 1f), Color.white, 0.2f), a * 0.8f);
                    }
                }
            }

            // ---- C. 黑幕两半（绕屏幕中心旋转并向外滑开） ----
            for (int s = 0; s < 2; s++)
            {
                bool left = s == 0;
                RectTransform rt = left ? _introCurtainL : _introCurtainR;
                float cxOff = left ? -(320f + dx) : (320f + dx);
                float th = rot * Mathf.Deg2Rad;
                float ox = cxOff * Mathf.Cos(th);
                float oy = (left ? 1f : -1f) * cxOff * Mathf.Sin(th);
                rt.anchoredPosition = new Vector2(ox, oy);
                rt.localRotation = Quaternion.Euler(0f, 0f, rot);
                Image rim = left ? _introRimL : _introRimR;
                rim.color = new Color(1f, 1f, 1f, seamA);
            }
        }

        // v2.7 棱彩档三层彩光射线：复用经典舞台的 7 / 17 / 5 束光（几何尺寸沿用 250×560 / 88×500 / 38×430）
        private void UpdatePrismRays(float age, float fadeIn, float decay)
        {
            for (int k = 0; k < _raysBack.Count; k++)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(age * 1.2f + _rayBackPhase[k]);
                float len = 0.95f + 0.07f * pulse;
                _raysBack[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / 7f) + 12f + age * 3.4f);
                _raysBack[k].rectTransform.localScale = new Vector3(1f, len, 1f);
                _raysBack[k].color = Alpha(Color.Lerp(PrismColors[(k * 2) % 6], Color.white, 0.08f),
                    (0.058f + 0.045f * pulse + decay * 0.06f) * fadeIn);
            }
            int midN = _rays.Count;
            for (int k = 0; k < midN; k++)
            {
                float ph = _rayPhase[k];
                float flick = 0.5f + 0.5f * Mathf.Sin(age * 2.3f + ph);
                float fine = 0.5f + 0.5f * Mathf.Sin(age * 5.1f + ph * 2.3f);
                float len = 0.86f + 0.14f * Mathf.Sin(age * 1.6f + ph * 1.7f);
                float wob = Mathf.Sin(age * 0.9f + ph) * 1.3f;
                _rays[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / midN) + 26f + age * 7.5f + wob);
                _rays[k].rectTransform.localScale = new Vector3(1f, len, 1f);
                _rays[k].color = Alpha(Color.Lerp(PrismColors[k % 6], Color.white, 0.03f + 0.22f * flick),
                    (0.085f + 0.105f * flick + 0.030f * fine + decay * 0.10f) * fadeIn);
            }
            int frontN = _raysFront.Count;
            for (int k = 0; k < frontN; k++)
            {
                float ph = _rayFrontPhase[k];
                float flick = 0.5f + 0.5f * Mathf.Sin(age * 3.1f + ph);
                float len = 0.78f + 0.22f * Mathf.Sin(age * 2.2f + ph * 1.3f);
                _raysFront[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / frontN) + 40f + age * 11.5f);
                _raysFront[k].rectTransform.localScale = new Vector3(1f, len, 1f);
                _raysFront[k].color = Alpha(Color.Lerp(PrismColors[(k * 2 + 1) % 6], Color.white, 0.35f + 0.35f * flick),
                    (0.075f + 0.095f * flick + decay * 0.08f) * fadeIn);
            }
        }

        // v2.7 棱彩档「棱光」舞台：旋转彩晕 + 棱彩光柱 + 双飘带 + 宝石轨道环 / 刻度细环 / 彩虹主环 / 高光扫掠
        // + 8 枚棱镜水晶椭圆轨道 + 棱彩法阵地 / 涟漪 / 镜头光斑（与预览脚本 draw_prism_stage 一一对应）
        private void UpdatePrismStage(float age, float fadeIn, float decay, Color tint)
        {
            float auraS = 1f + 0.03f * Mathf.Sin(age * 1.5f) + decay * 0.10f;
            _p5Aura.rectTransform.localScale = new Vector3(auraS, auraS, 1f);
            _p5Aura.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * 13f);
            _p5Aura.color = Alpha(Color.white, (0.50f + 0.06f * Mathf.Sin(age * 1.8f + 0.4f)) * fadeIn);

            _p5Pillar.color = Alpha(Color.white, (0.46f + 0.08f * Mathf.Sin(age * 2.1f + 0.6f)) * fadeIn);

            float rp = 0.78f + 0.22f * BackOut(Mathf.Clamp01(age / 0.5f));
            float br = 1f + 0.022f * Mathf.Sin(age * 1.9f);
            float sc = rp * br;

            _streamers.Animate(age,fadeIn);

            _p5Orbit.rectTransform.localScale = new Vector3(sc, sc, 1f);
            _p5Orbit.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * 12f);
            _p5Orbit.color = Alpha(Color.white, (0.72f + 0.09f * Mathf.Sin(age * 2.4f)) * fadeIn);

            _p5Fine.rectTransform.localScale = new Vector3(sc, sc, 1f);
            _p5Fine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * 20f);
            _p5Fine.color = Alpha(Color.white, (0.85f + 0.10f * Mathf.Sin(age * 1.7f + 0.5f)) * fadeIn);

            _p5Main.rectTransform.localScale = new Vector3(sc, sc, 1f);
            _p5Main.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * 32f);
            _p5Main.color = Alpha(Color.white, (0.79f + 0.06f * Mathf.Sin(age * 2.0f)) * fadeIn);

            _p5Sweep.rectTransform.localScale = new Vector3(sc, sc, 1f);
            _p5Sweep.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * 53f + 30f);
            _p5Sweep.color = Alpha(Color.white, (0.88f + 0.10f * Mathf.Sin(age * 3.3f)) * fadeIn);

            // 棱镜水晶椭圆轨道（8 枚，沿 248 半径椭圆绕行 + 自转 + 上下浮动）
            for (int k = 0; k < _p5Gems.Count; k++)
            {
                float ang = k * (Mathf.PI * 2f / 8f) + age * 0.52f;
                float rad = 248f + 10f * Mathf.Sin(age * 1.3f + k * 0.8f);
                // Eight glints chase the outer ring as the crystals turn edge-on.
                float phase = age * 3.2f - k * (Mathf.PI / 4f);
                float flash = Mathf.Max(0f, Mathf.Cos(phase));
                flash *= flash;
                float gx = Mathf.Cos(ang) * rad;
                float gy = 4f + Mathf.Sin(ang) * rad * 0.78f + Mathf.Sin(age * 2.1f + k * 1.3f) * 5f;
                float gs = rp * (0.92f + 0.27f * flash + 0.10f * Mathf.Sin(age * 2.6f + k));
                Image gem = _p5Gems[k];
                gem.rectTransform.anchoredPosition = new Vector2(gx, gy);
                gem.rectTransform.localScale = new Vector3(gs * (0.32f + 0.68f * Mathf.Abs(Mathf.Cos(age * 2.4f + k))), gs, 1f);
                gem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(age * 46f + k * 33f));
                gem.color = Alpha(Color.white, (0.84f + 0.16f * Mathf.Sin(age * 2.2f + k)) * fadeIn);
            }

            // 棱彩法阵地：呼吸 + 3 道透视彩虹涟漪 + 镜头光斑
            float fs = 1f + 0.02f * Mathf.Sin(age * 2.0f);
            _p5Floor.rectTransform.localScale = new Vector3(fs, fs, 1f);
            _p5Floor.color = Alpha(Color.white, (0.91f + 0.07f * Mathf.Sin(age * 2.1f)) * fadeIn);
            for (int r = 0; r < _p5Ripples.Count; r++)
            {
                float t = Mathf.Repeat(age * 0.62f + r * 0.3333f, 1f);
                float s = 0.5f + 0.82f * EaseOutCubic(t);
                _p5Ripples[r].rectTransform.localScale = new Vector3(s, s, 1f);
                _p5Ripples[r].color = Alpha(Color.white, (1f - t) * (1f - t) * 0.72f * fadeIn);
            }
            float flareP = 0.5f + 0.5f * Mathf.Sin(age * 1.7f + 0.5f);
            _p5Flare.color = Alpha(Color.Lerp(tint, Color.white, 0.6f), (0.12f + 0.14f * flareP + decay * 0.35f) * fadeIn);
            _p5Flare.rectTransform.localScale = new Vector3(0.92f + 0.16f * flareP + decay * 0.2f, 0.9f + 0.2f * flareP, 1f);
        }

        // v2.8 普通/良好/精良/珍稀/稀有/传说 档三层神光：复用经典 7 / (12+tier) / 5 束光（几何尺寸沿用 250×560 / 88×500 / 38×430）
        private void UpdateTierRays(float age, float fadeIn, float decay, Color tint)
        {
            Color bright = Color.Lerp(tint, Color.white, 0.5f);
            for (int k = 0; k < _raysBack.Count; k++)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(age * 1.2f + _rayBackPhase[k]);
                float len = 0.95f + 0.07f * pulse;
                _raysBack[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / 7f) + 12f + age * 3.4f);
                _raysBack[k].rectTransform.localScale = new Vector3(1f, len, 1f);
                _raysBack[k].color = Alpha(Color.Lerp(tint, Color.white, 0.18f),
                    (0.050f + 0.040f * pulse + decay * 0.06f) * fadeIn);
            }
            int midN = _rays.Count;
            for (int k = 0; k < midN; k++)
            {
                float ph = _rayPhase[k];
                float flick = 0.5f + 0.5f * Mathf.Sin(age * 2.3f + ph);
                float fine = 0.5f + 0.5f * Mathf.Sin(age * 5.1f + ph * 2.3f);
                float len = 0.86f + 0.14f * Mathf.Sin(age * 1.6f + ph * 1.7f);
                float wob = Mathf.Sin(age * 0.9f + ph) * 1.3f;
                _rays[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / midN) + 26f + age * 7.5f + wob);
                _rays[k].rectTransform.localScale = new Vector3(1f, len, 1f);
                _rays[k].color = Alpha(Color.Lerp(tint, Color.white, 0.22f + 0.38f * flick),
                    (0.060f + 0.090f * flick + 0.026f * fine + decay * 0.10f) * fadeIn);
            }
            int frontN = _raysFront.Count;
            for (int k = 0; k < frontN; k++)
            {
                float ph = _rayFrontPhase[k];
                float flick = 0.5f + 0.5f * Mathf.Sin(age * 3.1f + ph);
                float len = 0.78f + 0.22f * Mathf.Sin(age * 2.2f + ph * 1.3f);
                _raysFront[k].rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * (360f / frontN) + 40f + age * 11.5f);
                _raysFront[k].rectTransform.localScale = new Vector3(1f, len, 1f);
                _raysFront[k].color = Alpha(Color.Lerp(bright, Color.white, 0.50f + 0.35f * flick),
                    (0.060f + 0.085f * flick + decay * 0.08f) * fadeIn);
            }
        }

        // v2.8 主题舞台：旋转彩晕 + 光柱 + 徽章轨道环 / 刻度细环 / 主题主环 / 高光扫掠 + 徽章水晶椭圆轨道 + 主题法阵地 / 涟漪 / 镜头光斑
        private void UpdateTierStage(float age, float fadeIn, float decay, Color tint)
        {
            int ti = Mathf.Clamp(_tier, 0, 7);
            Color bright = Color.Lerp(tint, Color.white, 0.5f);
            if (_tierBackdrop != null) _tierBackdrop.Animate(age, fadeIn);

            float auraS = 1f + 0.03f * Mathf.Sin(age * 1.5f) + decay * 0.10f;
            _tkAura.rectTransform.localScale = new Vector3(auraS, auraS, 1f);
            _tkAura.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * TierAuraSpeed[ti]);
            _tkAura.color = Alpha(Color.white, ((ti == 2 ? 0.43f : 0.50f) + 0.06f * Mathf.Sin(age * 1.8f + 0.4f)) * fadeIn);

            _tkPillar.color = Alpha(Color.white, ((ti == 2 ? 0.31f : 0.44f) + 0.08f * Mathf.Sin(age * 2.1f + 0.6f)) * fadeIn);

            float rp = 0.78f + 0.22f * BackOut(Mathf.Clamp01(age / 0.5f));
            float br = 1f + 0.022f * Mathf.Sin(age * 1.9f);
            float sc = rp * br;

            _tkOrbit.rectTransform.localScale = new Vector3(sc, sc, 1f);
            _tkOrbit.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * TierOrbitSpeed[ti]);
            _tkOrbit.color = Alpha(Color.white, (0.72f + 0.09f * Mathf.Sin(age * 2.4f)) * fadeIn);

            _tkFine.rectTransform.localScale = new Vector3(sc, sc, 1f);
            _tkFine.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * TierFineSpeed[ti]);
            _tkFine.color = Alpha(Color.white, (0.85f + 0.10f * Mathf.Sin(age * 1.7f + 0.5f)) * fadeIn);

            _tkMain.rectTransform.localScale = new Vector3(sc, sc, 1f);
            _tkMain.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * TierMainSpeed[ti]);
            _tkMain.color = Alpha(ti == 2 ? (Color)new Color32(183,228,255,255) : Color.white, (0.79f + 0.06f * Mathf.Sin(age * 2.0f)) * fadeIn * (ti == 2 ? 0.86f : 1f));

            _tkSweep.rectTransform.localScale = new Vector3(sc, sc, 1f);
            _tkSweep.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * .43f * TierSweepSpeed[ti] + 30f + _tier * 23f);
            _tkSweep.color = Alpha(Color.white, (0.80f + 0.10f * Mathf.Sin(age * 3.3f)) * fadeIn);

            int gemN = _tkGems.Count;
            for (int k = 0; k < gemN; k++)
            {
                float ang = k * (Mathf.PI * 2f / Mathf.Max(1, gemN)) + age * TierGemOrbit[ti];
                float rad = TierGemRadius[ti] + 10f * Mathf.Sin(age * 1.3f + k * 0.8f);
                float gx = Mathf.Cos(ang) * rad;
                float gy = 4f + Mathf.Sin(ang) * rad * 0.78f + Mathf.Sin(age * 2.1f + k * 1.3f) * 5f;
                float gs = rp * (0.92f + 0.10f * Mathf.Sin(age * 2.6f + k)) * (ti == 2 ? 1.12f : 1f);
                Image gem = _tkGems[k];
                gem.rectTransform.anchoredPosition = new Vector2(gx, gy);
                gem.rectTransform.localScale = new Vector3(gs, gs, 1f);
                gem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -(age * 44f + k * 33f));
                gem.color = Alpha(Color.white, (0.94f + 0.06f * Mathf.Sin(age * 2.2f + k)) * fadeIn);
            }

            float fs = 1f + 0.02f * Mathf.Sin(age * 2.0f);
            _tkFloor.rectTransform.localScale = new Vector3(fs, fs, 1f);
            _tkFloor.color = Alpha(ti == 2 ? (Color)new Color32(174,222,255,255) : Color.white, ((ti == 2 ? 0.63f : 0.78f) + 0.07f * Mathf.Sin(age * 2.1f)) * fadeIn);
            for (int r = 0; r < _tkRipples.Count; r++)
            {
                float t = Mathf.Repeat(age * 0.60f + r * 0.3333f, 1f);
                float s = 0.5f + 0.82f * EaseOutCubic(t);
                _tkRipples[r].rectTransform.localScale = new Vector3(s, s, 1f);
                _tkRipples[r].color = Alpha(Color.white, (1f - t) * (1f - t) * 0.72f * fadeIn);
            }
            float flareP = 0.5f + 0.5f * Mathf.Sin(age * 1.7f + 0.5f);
            _tkFlare.color = Alpha(Color.Lerp(bright, Color.white, 0.55f), (0.16f + 0.16f * flareP + decay * 0.40f) * fadeIn);
            _tkFlare.rectTransform.localScale = new Vector3(0.92f + 0.16f * flareP + decay * 0.2f, 0.9f + 0.2f * flareP, 1f);
        }

        private void BuildRevealBurst()
        {
            int n = 16 + _tier;
            for (int i = 0; i < n; i++)
            {
                bool starTex = _tier == 5 || _tier == 6;
                float bsz = starTex ? 40f : 24f;
                Image sp = CImage(_stage, "Burst " + i, 0f, BurstY, bsz, bsz, new Color(1f, 1f, 1f, 0f));
                sp.sprite = starTex ? ShowcaseSprites.PrismStarTex : ShowcaseSprites.Sparkle;
                _burst.Add(MakeParticle(sp, Frac(i * 0.6180339f + 0.05f)));
            }

            // 放射光尾（彗星），揭示瞬间向四周射出
            int streaks = 10 + _tier;
            for (int i = 0; i < streaks; i++)
            {
                Image st = CImage(_stage, "Burst streak " + i, 0f, BurstY, 108f, 26f, new Color(1f, 1f, 1f, 0f));
                st.sprite = ShowcaseSprites.Comet;
                _burstStreaks.Add(st);
                _burstStreakSeed.Add(Frac(i * 0.6180339f + 0.043f));
            }

            // 菱形碎晶（缓慢外飞 + 轻微下坠 + 自转）
            int confetti = 8 + (_tier / 2);
            for (int i = 0; i < confetti; i++)
            {
                bool gemTex = _tier == 5 || _tier == 6;
                float csz = gemTex ? 24f : 13f;
                Image cf = CImage(_stage, "Burst shard " + i, 0f, BurstY, csz, csz, new Color(1f, 1f, 1f, 0f));
                cf.sprite = gemTex ? ShowcaseSprites.PrismGemTex : ShowcaseSprites.Diamond;
                _burstConfetti.Add(cf);
                _burstConfettiSeed.Add(Frac(i * 0.7548776f + 0.21f));
            }
        }

        private void BuildHeader()
        {
            // 品级缎带：线 ——◆—— 品级 ——◆—— 线
            string grade = Loc.GradeName(_tier);
            // 中文 / 日文 2 字品级名字间加空格（"棱  彩"）；西文名不加，较长时缩小字号避免压到两侧菱形
            string spaced = (Loc.IsChinese || Loc.IsJapanese) && grade.Length == 2 ? grade[0] + "  " + grade[1] : grade;
            int gradeSize = grade.Length <= 6 ? 21 : (grade.Length <= 8 ? 19 : 17);
            _tierText = CText(_panel, "Tier", spaced, 0f, RibbonY, 240f, 34f, gradeSize, _bright, TextAnchor.MiddleCenter);
            _tierText.fontStyle = FontStyle.Bold;
            AddShadow(_tierText, new Color(0f, 0f, 0f, 0.6f), new Vector2(1.5f, -1.5f));

            for (int s = -1; s <= 1; s += 2)
            {
                Image line = CImage(_panel, "Ribbon line", s * 158f, RibbonY, 176f, 6f, Alpha(_tint, 0.85f));
                line.sprite = ShowcaseSprites.LineGlow;

                Image gd = CImage(_panel, "Ribbon gem glow", s * 52f, RibbonY, 36f, 36f, Alpha(_tint, 0.55f));
                gd.sprite = ShowcaseSprites.Glow;

                Image gem = CImage(_panel, "Ribbon gem", s * 52f, RibbonY, 11f, 11f, _bright);
                gem.sprite = ShowcaseSprites.Diamond;
            }

            // 鱼名
            _nameText = CText(_panel, "Name", (Trophy ? Loc.T("gf.trophy")+" · " : "")+Loc.FishName(_fish), 0f, NameY, 880f, 54f, 38,
                Color.Lerp(Color.white, _tint, 0.10f), TextAnchor.MiddleCenter);
            _nameText.fontStyle = FontStyle.Bold;
            Outline ol = _nameText.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(_deep.r * 0.5f, _deep.g * 0.5f, _deep.b * 0.5f, 0.9f);
            ol.effectDistance = new Vector2(1.3f, -1.3f);
            Shadow sh = _nameText.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
            sh.effectDistance = new Vector2(2.2f, -2.6f);

            // 稀有度菱形（档位+1 枚）
            int pips = _tier + 1;
            float step = 23f;
            float startX = -(pips - 1) * step * 0.5f;
            for (int i = 0; i < pips; i++)
            {
                float x = startX + i * step;
                Image glow = CImage(_panel, "Pip glow " + i, x, PipY, 30f, 30f, Alpha(_tint, 0.55f));
                glow.sprite = ShowcaseSprites.Glow;
                _pipGlow.Add(glow);
                Image pip = CImage(_panel, "Pip " + i, x, PipY, 13f, 13f, _bright);
                pip.sprite = ShowcaseSprites.Diamond;
                _pipFill.Add(pip);
            }
        }

        private void BuildBadge()
        {
            _badgeRoot = CNode(_panel, "Discovery badge", -386f, PanelH * 0.5f - 38f - 18f, 132f, 36f);
            _badgeGroup = _badgeRoot.gameObject.AddComponent<CanvasGroup>();
            _badgeGroup.alpha = 0f;

            _badgeGlow = CImage(_badgeRoot, "Badge glow", 0f, -2f, 200f, 66f, Color.clear);
            _badgeGlow.sprite = ShowcaseSprites.Glow;

            Image shadow = CImage(_badgeRoot, "Badge shadow", 2f, -3f, 132f, 36f, new Color(0f, 0f, 0f, 0.55f));
            shadow.sprite = ShowcaseSprites.TagFill; shadow.type = Image.Type.Sliced;

            _badgeFill = CImage(_badgeRoot, "Badge fill", 0f, 0f, 132f, 36f, _tint);
            _badgeFill.sprite = ShowcaseSprites.TagFill; _badgeFill.type = Image.Type.Sliced;

            Image gloss = CImage(_badgeRoot, "Badge gloss", 0f, 8f, 78f, 12f, new Color(1f, 1f, 1f, 0.22f));
            gloss.sprite = ShowcaseSprites.RoundFill; gloss.type = Image.Type.Sliced;

            _badgeSheen = CImage(_badgeRoot, "Badge sheen", -36f, 0f, 28f, 36f, new Color(1f, 1f, 1f, 0f));
            _badgeSheen.sprite = ShowcaseSprites.SheenBand;

            _badgeBorder = CImage(_badgeRoot, "Badge border", 0f, 0f, 132f, 36f, Color.white);
            _badgeBorder.sprite = ShowcaseSprites.TagBorder; _badgeBorder.type = Image.Type.Sliced;

            _badgeIcon = CImage(_badgeRoot, "Badge icon", -41f, 0f, 18f, 18f, Color.white);
            _badgeIcon.sprite = ShowcaseSprites.Sparkle;

            _badgeText = CText(_badgeRoot, "Badge text", Loc.T("showcase.badge.new"), 13f, 0f, 76f, 28f, 17, Color.white, TextAnchor.MiddleCenter);
            _badgeText.fontStyle = FontStyle.Bold;

            if (_isNew)
            {
                _badgeFill.color = Color.Lerp(_tint, Color.white, 0.30f);
                _badgeBorder.color = Color.Lerp(_bright, Color.white, 0.55f);
                _badgeGlow.color = Alpha(_tint, 0.55f);
                _badgeIcon.color = new Color(1f, 1f, 1f, 0.95f);
                _badgeText.color = BtnInk;
            }
            else
            {
                _badgeFill.color = new Color(0.10f, 0.13f, 0.19f, 0.92f);
                _badgeBorder.color = new Color(0.32f, 0.39f, 0.48f, 0.9f);
                _badgeGlow.color = Color.clear;
                _badgeIcon.sprite = ShowcaseSprites.Diamond;
                _badgeIcon.color = new Color(0.45f, 0.53f, 0.62f, 0.9f);
                _badgeText.color = new Color(0.58f, 0.66f, 0.75f, 1f);
                _badgeText.text = Loc.T("showcase.badge.found");
            }
        }

        private void BuildStats()
        {
            _statsRoot = CNode(_panel, "Stats", 0f, 0f, PanelW, PanelH);
            _statsGroup = _statsRoot.gameObject.AddComponent<CanvasGroup>();
            _statsGroup.alpha = 0f;

            bool fishStats = _lengthReadout!=null;
            if(fishStats){
                BuildChip(-369f,ChipY,Loc.T("showcase.length"),_lengthReadout,out _);
                BuildChip(369f,ChipY,Loc.T("showcase.weight"),_weightReadout,out _);
            }
            BuildChip(fishStats?-123f:-138f, ChipY, Loc.T("showcase.price"), _price.ToString("N0"), out _priceValue);
            BuildChip(fishStats?123f:138f, ChipY, Loc.T("showcase.chance"),
                !string.IsNullOrEmpty(_dropOverride) ? _dropOverride : _dropPct.ToString("0.###") + "%", out _probValue);
        }

        private void BuildChip(float cx, float cy, string label, string value, out Text valueText)
        {
            RectTransform chip = CNode(_statsRoot, "Chip " + label, cx, cy, 238f, 46f);

            Image bg = CImage(chip, "Chip bg", 0f, 0f, 238f, 46f, ChipDark);
            bg.sprite = ShowcaseSprites.RoundFill; bg.type = Image.Type.Sliced;

            Image bd = CImage(chip, "Chip border", 0f, 0f, 238f, 46f, Alpha(_tint, 0.42f));
            bd.sprite = ShowcaseSprites.RoundBorder; bd.type = Image.Type.Sliced;

            Image iconGlow = CImage(chip, "Icon glow", -104f, 0f, 36f, 36f, Alpha(_tint, 0.45f));
            iconGlow.sprite = ShowcaseSprites.Glow;

            Image icon = CImage(chip, "Icon", -104f, 0f, 15f, 15f, _bright);
            icon.sprite = ShowcaseSprites.Diamond;

            var caption=CText(chip, "Label", label, -53f, 0f, 78f, 30f, 17, TextMain, TextAnchor.MiddleLeft);
            caption.resizeTextForBestFit=true;caption.resizeTextMinSize=11;caption.resizeTextMaxSize=17;

            valueText = CText(chip, "Value", value, 46f, 0f, 121f, 34f, 23, TextMain, TextAnchor.MiddleRight);
            valueText.resizeTextForBestFit=true;valueText.resizeTextMinSize=13;valueText.resizeTextMaxSize=23;
            valueText.fontStyle = FontStyle.Bold;
            AddShadow(valueText, new Color(0f, 0f, 0f, 0.55f), new Vector2(1.5f, -1.5f));
        }

        private void BuildButton()
        {
            _btnRoot = CNode(_panel, "Confirm", 0f, ButtonY, 260f, 58f);
            _btnGroup = _btnRoot.gameObject.AddComponent<CanvasGroup>();
            _btnGroup.alpha = 0f;

            _btnGlow = CImage(_btnRoot, "Btn glow", 0f, 0f, 380f, 120f, Alpha(_tint, 0.42f));
            _btnGlow.sprite = ShowcaseSprites.Glow;

            _btnShadow = CImage(_btnRoot, "Btn shadow", 0f, -5f, 260f, 58f, new Color(0f, 0f, 0f, 0.55f));
            _btnShadow.sprite = ShowcaseSprites.RoundFill; _btnShadow.type = Image.Type.Sliced;

            _btnBody = CImage(_btnRoot, "Btn body", 0f, 0f, 260f, 58f, _tint);
            _btnBody.sprite = ShowcaseSprites.RoundFill; _btnBody.type = Image.Type.Sliced;

            _btnTop = CImage(_btnRoot, "Btn gloss", 0f, 13f, 232f, 22f, new Color(1f, 1f, 1f, 0.20f));
            _btnTop.sprite = ShowcaseSprites.RoundFill; _btnTop.type = Image.Type.Sliced;

            _btnSheen = CImage(_btnRoot, "Btn sheen", -96f, 0f, 56f, 50f, new Color(1f, 1f, 1f, 0f));
            _btnSheen.sprite = ShowcaseSprites.SheenBand;

            _btnBorder = CImage(_btnRoot, "Btn border", 0f, 0f, 260f, 58f, Color.Lerp(_bright, Color.white, 0.5f));
            _btnBorder.sprite = ShowcaseSprites.RoundBorder; _btnBorder.type = Image.Type.Sliced;

            _btnText = CText(_btnRoot, "Btn text", Loc.T("showcase.confirm"), 0f, 2f, 240f, 46f, 25, BtnInk, TextAnchor.MiddleCenter);
            _btnText.fontStyle = FontStyle.Bold;
            AddShadow(_btnText, new Color(1f, 1f, 1f, 0.25f), new Vector2(0.8f, -1.2f));

            // 悬停时提亮的短下划线点缀
            _btnUnderline = CImage(_btnRoot, "Btn underline", 0f, -15f, 64f, 4f, new Color(BtnInk.r, BtnInk.g, BtnInk.b, 0.26f));
            _btnUnderline.sprite = ShowcaseSprites.LineGlow;
        }

        // 悬停时按钮文字下方的短下划线（gacha 按钮常见点缀）
        private Image _btnUnderline;

        // ---------- 音频 ----------

        private void BuildAudio()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
            _revealClip = ShowcaseSynth.Reveal(_tier);

            try
            {
                EmporiumAudioPlayer player = EmporiumAudioPlayer.Instance;
                if (player != null && player.audioButton3 != null)
                {
                    _source.outputAudioMixerGroup = player.audioButton3.outputAudioMixerGroup;
                    _source.volume = player.audioButton3.volume;
                    _source.mute = player.audioButton3.mute;
                }
            }
            catch { }
        }

        private void PlayReveal()
        {
            try { _source.PlayOneShot(_revealClip, 0.8f); } catch { }
        }

        // ---------- 帧更新 ----------

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_closing)
            {
                _closeT += dt;
                _group.alpha = Mathf.Clamp01(1f - _closeT / 0.18f);
                if (_closeT >= 0.18f) Destroy(gameObject);
                return;
            }

            float raw = Time.unscaledTime - _phaseStart;
            if (!_revealPlayed && raw >= _revealAt)
            {
                _revealPlayed = true;
                PlayReveal();
            }
            bool intro = _tier == 7 && raw < IntroLen;
            _inputLocked = intro;
            if (_tier == 7)
            {
                if (raw < IntroLen) UpdateIntro(raw);
                else if (_introRoot != null && _introRoot.gameObject.activeSelf) _introRoot.gameObject.SetActive(false);
            }
            float age = _tier == 7 ? Mathf.Max(0f, raw - IntroRevealStart) : raw;
            float fade = EaseOutCubic(Mathf.Clamp01(age / 0.30f));
            _group.alpha = fade;

            // 面板入场：轻微回弹 + 高位档揭示震动。
            float inPop = 0.965f + 0.035f * BackOut(Mathf.Clamp01(age / 0.40f));
            _panel.localScale = Vector3.one * inPop;
            float shake = 0f;
            if (_tier >= 5 && age < 0.5f)
            {
                float k = 1f - age / 0.5f;
                shake = Mathf.Sin(age * 74f) * 3.2f * k * k;
            }
            _panel.anchoredPosition = new Vector2(shake, -10f * (1f - fade));

            UpdateBackdrop(age);
            UpdateStage(age);
            UpdateHeader(age);
            UpdateBadge(age);
            UpdateStats(age);
            UpdateButton(age);
            UpdateInput();

            // v2.10.1：不再自动关闭——展示界面一直停留到玩家自己点「确定」（或按 Esc / 回车 / 空格）。
        }

        private void UpdateBackdrop(float age)
        {
            Color tint = TintAt(age);
            float breathe = 0.5f + 0.5f * Mathf.Sin(age * 0.9f);
            _bgGlow.color = Alpha(tint, 0.15f + 0.07f * breathe);

            for (int i = 0; i < _bokeh.Count; i++)
            {
                Dust d = _bokeh[i];
                float y = Mathf.Repeat(d.Y + 500f + age * d.Speed, 1000f) - 500f;
                float x = d.X + Mathf.Sin(age * d.Sway + d.Phase) * 28f;
                d.Rect.anchoredPosition = new Vector2(x, y);
                float a = d.BaseAlpha * (0.7f + 0.3f * Mathf.Sin(age * 0.6f + d.Phase));
                d.Image.color = Alpha(_tier == 5 ? PrismColors[(i < 6 ? i : i - 4) % 6] : d.Tint, a);
            }
            for (int i = 0; i < _dust.Count; i++)
            {
                Dust d = _dust[i];
                float y = Mathf.Repeat(d.Y + 480f + age * d.Speed, 960f) - 480f;
                float x = d.X + Mathf.Sin(age * d.Sway + d.Phase) * 22f;
                d.Rect.anchoredPosition = new Vector2(x, y);
                float tw = Mathf.Sin(age * d.Twinkle + d.Phase);
                float a = d.BaseAlpha * (tw > 0f ? tw : 0f);
                d.Image.color = Alpha(_tier == 5 ? PrismColors[(i + 4) % 6] : d.Tint, a);
            }
            _flash.color = new Color(1f, 1f, 1f, 0.5f * Mathf.Exp(-age * 13f));
        }

        private void UpdateStage(float age)
        {
            float fadeIn = EaseOutCubic(Mathf.Clamp01(age / 0.35f));
            float decay = Mathf.Exp(-age * 4.5f);
            Color tint = TintAt(age);
            bool abyss = _style.Motif == ShowcaseMotif.Tentacle;   // 畸变档：经典环/神光已隐藏，跳过更新

            // 主光晕：多层呼吸
            float auraAlpha = Mathf.Clamp01(0.15f + _style.Pop * 0.2f + decay * 0.35f + Mathf.Sin(age * 2.0f) * 0.04f);
            _aura.color = Alpha(tint, auraAlpha * fadeIn);
            float auraScale = 1f + Mathf.Sin(age * 1.5f) * 0.035f + decay * 0.08f;
            _aura.rectTransform.localScale = new Vector3(auraScale, auraScale, 1f);
            _auraCore.color = Alpha(_bright, (0.095f + 0.05f * Mathf.Sin(age * 2.6f + 1f)) * fadeIn);

            if (!abyss)
            {
            if (_tier == 5)
            {
                // v2.7 棱彩档：PNG 贴图舞台 + 复用的三层彩光射线（经典环系 / 地面光效已隐藏）
                UpdatePrismRays(age, fadeIn, decay);
                UpdatePrismStage(age, fadeIn, decay, tint);
            }
            else
            {
                // v2.8 普通/良好/精良/珍稀/稀有/传说：主题 PNG 贴图舞台 + 复用三层神光
                UpdateTierRays(age, fadeIn, decay, tint);
                UpdateTierStage(age, fadeIn, decay, tint);
            }

            // 主角：揭示弹出（带过冲）→ 呼吸浮动 + 轻摆
            float p = Mathf.Clamp01(age / 0.42f);
            float overshoot = 1f + 2.4f * Mathf.Pow(p - 1f, 3f) + 1.4f * Mathf.Pow(p - 1f, 2f);
            float pop = 1f - _style.Pop + overshoot * _style.Pop;
            float bob = Mathf.Sin(age * 1.6f) * 7f;
            float sway = Mathf.Sin(age * 0.85f) * 2.2f;
            _hero.localScale = Vector3.one * pop;
            _hero.anchoredPosition = new Vector2(0f, HeroY + bob);
            _heroImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sway);

            _heroFlash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Exp(-age * 6.5f) * 0.95f));
            float flashScale = 0.7f + 0.8f * EaseOutCubic(Mathf.Clamp01(age / 0.4f));
            _heroFlash.rectTransform.localScale = new Vector3(flashScale, flashScale, 1f);

            float shockT = Mathf.Clamp01(age / 0.55f);
            float shockScale = 0.55f + 1.25f * EaseOutCubic(shockT);
            _shockRing.rectTransform.localScale = new Vector3(shockScale, shockScale, 1f);
            _shockRing.color = Alpha(Color.Lerp(tint, Color.white, 0.5f), (1f - shockT) * (1f - shockT) * 0.9f);

            // 第二道冲击环（延迟 0.10s，更细更亮）
            float shockT2 = Mathf.Clamp01((age - 0.10f) / 0.62f);
            float shockScale2 = 0.45f + 1.35f * EaseOutCubic(shockT2);
            _shockRing2.rectTransform.localScale = new Vector3(shockScale2, shockScale2, 1f);
            _shockRing2.color = Alpha(Color.Lerp(_bright, Color.white, 0.7f), shockT2 > 0f ? (1f - shockT2) * (1f - shockT2) * 0.55f : 0f);

            // 揭示光柱：自地面向上冲起后迅速消散
            float pillarT = Mathf.Clamp01(age / 0.55f);
            float pillarLen = 0.45f + 0.55f * EaseOutCubic(Mathf.Clamp01(age / 0.22f));
            _pillar.rectTransform.localScale = new Vector3(0.7f + 0.6f * EaseOutCubic(pillarT), pillarLen, 1f);
            _pillar.color = Alpha(Color.Lerp(_bright, Color.white, 0.75f), Mathf.Exp(-age * 5.2f) * 0.75f);

            _groundShadow.color = new Color(0f, 0f, 0f, 0.42f * fadeIn);
            float shScale = 1f - bob * 0.012f;
            _groundShadow.rectTransform.localScale = new Vector3(shScale, 1f, 1f);
            }
            else
            {
                // 畸变档地面影由魔法阵/魔雾替代，只保留主角浮动
                float pA = Mathf.Clamp01(age / 0.42f);
                float overshootA = 1f + 2.4f * Mathf.Pow(pA - 1f, 3f) + 1.4f * Mathf.Pow(pA - 1f, 2f);
                float popA = 1f - _style.Pop + overshootA * _style.Pop;
                float bobA = Mathf.Sin(age * 1.6f) * 7f;
                float swayA = Mathf.Sin(age * 0.85f) * 2.2f;
                _hero.localScale = Vector3.one * popA;
                _hero.anchoredPosition = new Vector2(0f, HeroY + bobA);
                _heroImg.rectTransform.localRotation = Quaternion.Euler(0f, 0f, swayA);

                _heroFlash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Exp(-age * 6.5f) * 0.95f));
                float flashScaleA = 0.7f + 0.8f * EaseOutCubic(Mathf.Clamp01(age / 0.4f));
                _heroFlash.rectTransform.localScale = new Vector3(flashScaleA, flashScaleA, 1f);

                float shockTA = Mathf.Clamp01(age / 0.55f);
                float shockScaleA = 0.55f + 1.25f * EaseOutCubic(shockTA);
                _shockRing.rectTransform.localScale = new Vector3(shockScaleA, shockScaleA, 1f);
                _shockRing.color = Alpha(Color.Lerp(tint, Color.white, 0.5f), (1f - shockTA) * (1f - shockTA) * 0.9f);

                float shockT2A = Mathf.Clamp01((age - 0.10f) / 0.62f);
                float shockScale2A = 0.45f + 1.35f * EaseOutCubic(shockT2A);
                _shockRing2.rectTransform.localScale = new Vector3(shockScale2A, shockScale2A, 1f);
                _shockRing2.color = Alpha(Color.Lerp(_bright, Color.white, 0.7f), shockT2A > 0f ? (1f - shockT2A) * (1f - shockT2A) * 0.55f : 0f);
            }

            // 闪烁星芒
            for (int i = 0; i < _twinkles.Count; i++)
            {
                Particle tw = _twinkles[i];
                float speed = 1.6f + tw.Seed * 1.8f;
                float v = Mathf.Sin(age * speed + tw.Seed * 40f);
                float a = v > 0f ? Mathf.Pow(v, 4f) : 0f;
                float sc = 0.45f + a * 0.95f;
                tw.Rect.localScale = new Vector3(sc, sc, 1f);
                if (_tier == 5 || _tier == 6)
                {
                    // v2.7/2.8 棱彩与传说档：四芒棱镜星（小光点 0.75 透明度 / 星形 0.95），负向旋转
                    tw.Rect.localRotation = Quaternion.Euler(0f, 0f, -(age * 24f + tw.Seed * 180f));
                    Color starBase = _tier == 5 ? PrismColors[i % 6] : new Color(1f, 0.86f, 0.42f);
                    Color starCol = Color.Lerp(starBase, Color.white, 0.30f + 0.35f * Mathf.Sin(age * 1.3f + tw.Seed * 9f));
                    tw.Image.color = Alpha(starCol, a * ((i % 3 == 0) ? 0.75f : 0.95f) * fadeIn);
                    continue;
                }
                tw.Rect.localRotation = Quaternion.Euler(0f, 0f, age * 24f + tw.Seed * 180f);
                Color twCol = _tier == 5
                    ? Color.Lerp(PrismColors[i % 6], Color.white, 0.30f + 0.35f * Mathf.Sin(age * 1.3f + tw.Seed * 9f))
                    : Color.Lerp(_bright, Color.white, 0.5f + 0.5f * Mathf.Sin(age * 1.3f + tw.Seed * 9f));
                tw.Image.color = Alpha(twCol, a * 0.95f * fadeIn);
            }

            UpdateBurst(age);
            UpdateMotif(age, tint, fadeIn, decay);
        }

        private void UpdateBurst(float age)
        {
            for (int i = 0; i < _burst.Count; i++)
            {
                Particle b = _burst[i];
                float delay = b.Seed * 0.12f;
                float t = Mathf.Clamp01((age - 0.06f - delay) / 0.62f);
                if (t >= 1f)
                {
                    // 播完即关掉该 Image，减少后续每帧 Canva 元素（爆散只播一次）
                    if (b.Image.enabled) { b.Image.color = new Color(1f, 1f, 1f, 0f); b.Image.enabled = false; }
                    continue;
                }
                if (t <= 0f) continue;
                float e = EaseOutCubic(t);
                float ang = b.Seed * Mathf.PI * 2f + i * 0.7f;
                float rad = 70f + e * (190f + 70f * b.Seed);
                b.Rect.anchoredPosition = new Vector2(Mathf.Cos(ang) * rad * 1.15f, BurstY + Mathf.Sin(ang) * rad * 0.78f);
                float sc = 1.1f - 0.5f * t;
                b.Rect.localScale = new Vector3(sc, sc, 1f);
                float bRot = ang * Mathf.Rad2Deg + age * 120f;
                b.Rect.localRotation = Quaternion.Euler(0f, 0f, (_tier == 5 || _tier == 6) ? -bRot : bRot);
                b.Image.color = Alpha(BurstColor(i * 2, 0.25f, 0.35f), (1f - t) * (1f - t) * 0.95f);
            }

            // 放射光尾（彗星）
            for (int i = 0; i < _burstStreaks.Count; i++)
            {
                Image im = _burstStreaks[i];
                float seed = _burstStreakSeed[i];
                float t = Mathf.Clamp01((age - 0.03f - seed * 0.10f) / 0.50f);
                if (t >= 1f)
                {
                    if (im.enabled) { im.color = new Color(1f, 1f, 1f, 0f); im.enabled = false; }
                    continue;
                }
                if (t <= 0f) continue;
                float e = EaseOutCubic(t);
                float ang = seed * Mathf.PI * 2f + i * 0.71f;
                float rad = 60f + e * (240f + 80f * seed);
                im.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(ang) * rad * 1.12f, BurstY + Mathf.Sin(ang) * rad * 0.78f);
                float sc = 1.15f - 0.55f * t;
                im.rectTransform.localScale = new Vector3(sc, sc, 1f);
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, ang * Mathf.Rad2Deg);
                im.color = Alpha(BurstColor(i + 1, 0.30f, 0.55f), (1f - t) * (1f - t) * 0.9f);
            }

            // 菱形碎晶（外飞 + 轻微下坠 + 自转）
            for (int i = 0; i < _burstConfetti.Count; i++)
            {
                Image im = _burstConfetti[i];
                float seed = _burstConfettiSeed[i];
                float t = Mathf.Clamp01((age - 0.04f - seed * 0.16f) / 0.80f);
                if (t >= 1f)
                {
                    if (im.enabled) { im.color = new Color(1f, 1f, 1f, 0f); im.enabled = false; }
                    continue;
                }
                if (t <= 0f) continue;
                float e = EaseOutCubic(t);
                float ang = seed * Mathf.PI * 2f * 3f + i * 1.37f;
                float rad = 60f + e * (170f + 90f * seed);
                float drop = t * t * 26f;
                im.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(ang) * rad * 1.15f, BurstY + Mathf.Sin(ang) * rad * 0.75f - drop);
                float sc = (0.9f - 0.45f * t) * (0.7f + 0.6f * seed);
                im.rectTransform.localScale = new Vector3(sc, sc, 1f);
                float cRot = age * 140f * (i % 2 == 0 ? 1f : -1f) + seed * 180f;
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (_tier == 5 || _tier == 6) ? -cRot : cRot);
                im.color = Alpha(BurstColor(i, 0.18f, 0.40f), (1f - t) * (1f - t) * 0.85f);
            }
        }

        // 爆散粒子配色：棱彩档走六色彩虹、传说档走金辉、其余档走档位亮色
        private Color BurstColor(int idx, float prismMix, float otherMix)
        {
            if (_tier == 5) return Color.Lerp(PrismColors[((idx % 6) + 6) % 6], Color.white, prismMix);
            if (_tier == 6) return Color.Lerp(new Color(1f, 0.86f, 0.42f), Color.white, prismMix);
            return Color.Lerp(_bright, Color.white, otherMix);
        }

        private void UpdateMotif(float age, Color tint, float fadeIn, float decay)
        {
            if (_style.Motif == ShowcaseMotif.Tentacle)
            {
                UpdateAbyss(age, fadeIn, decay);
                return;
            }
            if (_style.Motif == ShowcaseMotif.Ribbons)
            {
                // v2.7 棱彩档母题：14 枚彩色棱镜星尘（旧缎带粒子由 PNG 舞台取代）
                UpdatePrismMotif(age, fadeIn);
                return;
            }
            int n = _motif.Count;
            for (int i = 0; i < n; i++)
            {
                Particle pt = _motif[i];
                float ratio = (float)i / Mathf.Max(1, n);
                Vector2 pos = Vector2.zero;
                float alpha = 0.6f, rot = 0f, scale = 1f;
                Color col = pt.Color;

                switch (_style.Motif)
                {
                    case ShowcaseMotif.Halo:
                    {
                        float angle = ratio * Mathf.PI * 2f + age * 0.16f;
                        float radius = 190f + Mathf.Sin(age * 1.1f + i * 0.9f) * 6f;
                        pos = new Vector2(Mathf.Cos(angle) * radius, 14f + Mathf.Sin(angle) * radius * 0.86f);
                        alpha = 0.45f + 0.30f * Mathf.Sin(age * 2.0f + i * 1.3f);
                        scale = 0.8f + 0.25f * Mathf.Sin(age * 1.7f + i);
                        break;
                    }
                    case ShowcaseMotif.Motes:
                    {
                        float lift = Mathf.Repeat(age * 0.30f + pt.Seed, 1f);
                        float x = Mathf.Sin(i * 2.4f + age * 0.5f) * 170f * (0.5f + pt.Seed * 0.5f);
                        pos = new Vector2(x, -150f + lift * 330f);
                        float sw = Mathf.Sin(lift * Mathf.PI);
                        alpha = sw * 0.75f;
                        scale = 0.7f + 0.6f * sw;
                        break;
                    }
                    case ShowcaseMotif.Orbits:
                    {
                        float speed = i % 2 == 0 ? 0.38f : -0.30f;
                        float angle = ratio * Mathf.PI * 2f + age * speed;
                        float radius = i % 2 == 0 ? 190f : 228f;
                        pos = new Vector2(Mathf.Cos(angle) * radius, 14f + Mathf.Sin(angle) * radius * 0.72f);
                        alpha = 0.55f + 0.35f * Mathf.Sin(age * 2.2f + i * 1.1f);
                        scale = 0.85f + 0.30f * Mathf.Sin(age * 1.9f + i);
                        if (i == 0 && _motifExtras.Count >= 2)
                        {
                            float gp = 0.5f + 0.5f * Mathf.Sin(age * 1.4f);
                            for (int g = 0; g < 2; g++)
                            {
                                float gs = 1f + 0.015f * Mathf.Sin(age * 0.9f + g * 1.2f);
                                _motifExtras[g].rectTransform.localScale = new Vector3(gs, gs, 1f);
                                _motifExtras[g].color = Alpha(_bright, ((g == 0 ? 0.10f : 0.07f) + 0.05f * gp) * fadeIn);
                            }
                        }
                        break;
                    }
                    case ShowcaseMotif.Shards:
                    {
                        float angle = ratio * Mathf.PI * 2f + age * 0.10f;
                        float radius = 175f + (i % 3) * 22f + Mathf.Sin(age * 1.4f + i) * 10f + decay * 20f;
                        pos = new Vector2(Mathf.Cos(angle) * radius, 14f + Mathf.Sin(angle) * radius * 0.72f);
                        rot = 45f + Mathf.Sin(age * 0.9f + i) * 22f + age * 8f * (i % 2 == 0 ? 1f : -1f);
                        alpha = 0.70f + 0.30f * Mathf.Sin(age * 2.0f + i * 1.3f);
                        scale = 0.75f + 0.25f * Mathf.Sin(age * 1.6f + i * 0.7f);
                        break;
                    }
                    case ShowcaseMotif.Stars:
                    {
                        float angle = ratio * Mathf.PI * 2f - age * 0.07f;
                        float radius = 170f + (i % 4) * 20f;
                        pos = new Vector2(Mathf.Cos(angle) * radius, 14f + Mathf.Sin(angle) * radius * 0.74f);
                        float shine = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(age * 2.6f + i * 1.9f), 3f);
                        alpha = 0.2f + 0.8f * shine;
                        scale = 0.5f + 0.9f * shine;
                        rot = age * 18f + i * 37f;
                        break;
                    }
                    case ShowcaseMotif.Ribbons:
                    {
                        if (i >= n - 6)
                        {
                            // 每条缎带末端的亮星头（跟随 6 条缎带前端，闪烁旋转）
                            int group = i - (n - 6);
                            float ang = age * 0.55f + group * Mathf.PI * 2f / 6f + 1.30f;
                            float wob = Mathf.Sin(Mathf.PI * 2f + group * 1.3f);
                            float orbit = 200f + wob * 24f;
                            pos = new Vector2(
                                Mathf.Cos(ang) * orbit,
                                14f + Mathf.Sin(ang) * orbit * 0.70f + wob * 14f);
                            float shine = 0.5f + 0.5f * Mathf.Sin(age * 5.0f + group * 1.7f);
                            rot = -(age * 60f + group * 40f);
                            alpha = 0.75f + 0.25f * shine;
                            scale = 0.9f + 0.35f * shine;
                            col = Color.Lerp(PrismColors[group % 6], Color.white, 0.60f);
                            break;
                        }
                        int grp = i / 8;
                        int seg = i % 8;
                        float segT = (seg + 1) / 8f;
                        float ang2 = age * 0.55f + grp * Mathf.PI * 2f / 6f + segT * 1.30f;
                        float wob2 = Mathf.Sin(segT * Mathf.PI * 2f + grp * 1.3f);
                        float orbit2 = 200f + wob2 * 24f;
                        pos = new Vector2(
                            Mathf.Cos(ang2) * orbit2,
                            14f + Mathf.Sin(ang2) * orbit2 * 0.70f + wob2 * 14f);
                        rot = ang2 * Mathf.Rad2Deg + 90f;
                        alpha = (1f - segT * 0.25f) * 0.94f;
                        scale = 1.08f - segT * 0.14f;
                        col = Color.Lerp(PrismColors[grp % 6], Color.white, 0.12f + 0.10f * segT);
                        break;
                    }
                    case ShowcaseMotif.HaloGold:
                    {
                        if (i < 16)
                        {
                            float angle = i * Mathf.PI * 2f / 16f + age * 0.32f;
                            float radius = 186f + Mathf.Sin(age * 1.6f + i) * 5f;
                            pos = new Vector2(Mathf.Cos(angle) * radius, 14f + Mathf.Sin(angle) * radius * 0.86f);
                            float shine = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(age * 3.0f + i * 1.4f), 2f);
                            alpha = 0.55f + 0.45f * shine;
                            scale = 0.9f + 0.5f * shine;
                            rot = age * 30f;
                            col = i % 2 == 0 ? new Color(1f, 0.86f, 0.42f) : new Color(1f, 0.95f, 0.72f);
                        }
                        else
                        {
                            int mote = i - 16;
                            float lift = Mathf.Repeat(age * 0.28f + (float)mote / 16f, 1f);
                            pos = new Vector2(Mathf.Sin(mote * 2.1f + age * 0.4f) * 165f, -150f + lift * 320f);
                            float sw = Mathf.Sin(lift * Mathf.PI);
                            alpha = sw * 0.80f;
                            scale = 0.7f + 0.5f * sw;
                            col = new Color(1f, 0.86f, 0.42f);
                        }
                        break;
                    }
                    default:
                        break;
                }

                pt.Rect.anchoredPosition = pos;
                pt.Rect.localRotation = Quaternion.Euler(0f, 0f, rot);
                pt.Rect.localScale = Vector3.one * scale;
                pt.Image.color = Alpha(col, Mathf.Clamp01(alpha) * fadeIn);
            }
        }

        // v2.7 棱彩档母题：14 枚彩色棱镜星尘自下而上缓缓升腾（与预览脚本 draw_prism_motif 一一对应）
        private void UpdatePrismMotif(float age, float fadeIn)
        {
            for (int i = 0; i < _motif.Count; i++)
            {
                Particle pt = _motif[i];
                float seed = pt.Seed;
                float lift = Mathf.Repeat(age * (0.12f + 0.05f * (i % 3)) + seed, 1f);
                float x = Mathf.Sin(i * 2.1f + age * 0.35f) * (150f + 70f * seed);
                float y = -150f + lift * 350f;
                float sw = Mathf.Sin(lift * Mathf.PI);
                float tw = 0.5f + 0.5f * Mathf.Sin(age * 2.6f + i * 1.7f);
                float a = sw * (0.35f + 0.55f * tw) * fadeIn;
                float sc = (0.7f + 0.5f * sw) * 1.7f;
                pt.Rect.anchoredPosition = new Vector2(x, y);
                pt.Rect.localRotation = Quaternion.Euler(0f, 0f, age * 18f + i * 23f);
                pt.Rect.localScale = new Vector3(sc, sc, 1f);
                pt.Image.color = Alpha(PrismColors[i % 6], a);
            }
        }

        private void UpdateHeader(float age)
        {
            float fade = Mathf.Clamp01((age - 0.05f) / 0.30f);
            float e = EaseOutCubic(fade);

            float wm = 0.045f + 0.012f * Mathf.Sin(age * 0.8f);
            _watermark.color = Alpha(_tint, wm * e);

            _tierText.color = Alpha(_bright, e);
            _tierText.rectTransform.anchoredPosition = new Vector2(0f, RibbonY + (1f - e) * 6f);

            _nameText.color = Alpha(Trophy ? new Color(1f,.81f,.25f) : Color.Lerp(Color.white, _tint, 0.10f), e);
            _nameText.rectTransform.localScale = Vector3.one * (0.94f + 0.06f * BackOut(fade));
            _nameText.rectTransform.anchoredPosition = new Vector2(0f, NameY + (1f - e) * 8f);

            for (int i = 0; i < _pipFill.Count; i++)
            {
                float t = Mathf.Clamp01((age - 0.18f - i * 0.055f) / 0.22f);
                float pop = BackOut(t);
                float wave = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(age * 2.6f - i * 0.55f)), 6f);
                _pipFill[i].rectTransform.localScale = Vector3.one * (pop * (1f + wave * 0.35f));
                _pipFill[i].color = Alpha(_tier == 5
                    ? Color.Lerp(PrismColors[i % 6], Color.white, 0.35f + wave * 0.55f)
                    : Color.Lerp(_bright, Color.white, wave * 0.8f), t);
                _pipGlow[i].rectTransform.localScale = Vector3.one * (pop * (1f + wave * 0.5f));
                _pipGlow[i].color = Alpha(_tier == 5 ? PrismColors[i % 6] : _tint, t * (0.4f + wave * 0.55f));
            }
        }

        private void UpdateBadge(float age)
        {
            // 原版杂物没有图鉴记录：不显示「新发现 / 已发现」徽章。
            if (_vanillaJunk)
            {
                if (_badgeGroup != null) _badgeGroup.alpha = 0f;
                return;
            }

            float fade = Mathf.Clamp01((age - 0.22f) / 0.28f);
            float e = EaseOutCubic(fade);
            _badgeGroup.alpha = e;
            _badgeRoot.localScale = Vector3.one * (0.86f + 0.14f * BackOut(fade));

            if (_isNew)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(age * 2.4f);
                _badgeGlow.color = Alpha(_tint, 0.40f + 0.25f * pulse);
                // 扫光：每 2.4s 一次，从徽章左侧扫到右侧。
                float cyc = Mathf.Repeat(age - 0.6f, 2.4f);
                float t = cyc / 0.85f;
                if (t <= 1f)
                {
                    float x = Mathf.Lerp(-36f, 36f, t);
                    _badgeSheen.rectTransform.anchoredPosition = new Vector2(x, 0f);
                    _badgeSheen.color = new Color(1f, 1f, 1f, Mathf.Sin(t * Mathf.PI) * 0.55f);
                }
                else
                {
                    _badgeSheen.color = new Color(1f, 1f, 1f, 0f);
                }
            }
            else
            {
                _badgeSheen.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        private void UpdateStats(float age)
        {
            float fade = Mathf.Clamp01((age - 0.30f) / 0.32f);
            float e = EaseOutCubic(fade);
            _statsGroup.alpha = e;
            _statsRoot.anchoredPosition = new Vector2(0f, -(1f - e) * 10f);

            float vp = EaseOutCubic(Mathf.Clamp01(age / 0.65f));
            long shown = (long)(_price * Mathf.Max(0f, vp));
            // 每帧只在数值真正变化时才写文本（避免每帧生成字符串 + UGUI 重排）
            if (shown != _shownPrice)
            {
                _shownPrice = shown;
                _priceValue.text = shown.ToString("N0");
            }
            if (_probCached == null)
            {
                _probCached = !string.IsNullOrEmpty(_dropOverride) ? _dropOverride : _dropPct.ToString("0.###") + "%";
                _probValue.text = _probCached;
            }
            float pop = 0.9f + 0.1f * BackOut(fade);
            _probValue.rectTransform.localScale = Vector3.one * pop;
        }

        private void UpdateButton(float age)
        {
            float fade = Mathf.Clamp01((age - 0.36f) / 0.30f);
            float e = EaseOutCubic(fade);
            _btnGroup.alpha = e;

            float hoverK = _confirmHover ? 1f : 0f;
            float pressK = _confirmPress ? 0.96f : 1f;
            float pop = (0.9f + 0.1f * BackOut(fade)) * pressK * (1f + hoverK * 0.035f);
            _btnRoot.localScale = Vector3.one * pop;

            float pulse = 0.5f + 0.5f * Mathf.Sin(age * (2.2f + 1.5f * hoverK));
            _btnBody.color = Color.Lerp(_tint, Color.white, 0.18f + hoverK * 0.18f + pulse * 0.05f);
            _btnTop.color = new Color(1f, 1f, 1f, 0.16f + hoverK * 0.10f);
            _btnGlow.color = Alpha(Color.Lerp(_tint, Color.white, 0.25f), (0.34f + 0.18f * pulse + hoverK * 0.22f) * e);
            _btnGlow.rectTransform.localScale = new Vector3(1f + 0.04f * pulse + hoverK * 0.05f, 1f + 0.05f * pulse, 1f);

            float cyc = Mathf.Repeat(age - 0.9f, 2.6f);
            float st = cyc / 0.9f;
            if (st <= 1f)
            {
                float x = Mathf.Lerp(-96f, 96f, st);
                _btnSheen.rectTransform.anchoredPosition = new Vector2(x, 0f);
                _btnSheen.color = new Color(1f, 1f, 1f, Mathf.Sin(st * Mathf.PI) * (0.30f + hoverK * 0.20f));
            }
            else
            {
                _btnSheen.color = new Color(1f, 1f, 1f, 0f);
            }

            if (_btnUnderline != null) _btnUnderline.color = new Color(BtnInk.r, BtnInk.g, BtnInk.b, hoverK > 0f ? 0.5f : 0.26f);
        }

        private void UpdateInput()
        {
            if (_inputLocked)
            {
                _confirmHover = false;
                _confirmPress = false;
                return;
            }
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                BeginClose();
                return;
            }
            Vector2 mp = Input.mousePosition;
            bool hover = RectTransformUtility.RectangleContainsScreenPoint(_btnRoot, mp);
            if (Input.GetMouseButtonDown(0) && hover)
            {
                BeginClose();
                return;
            }
            bool press = hover && Input.GetMouseButton(0);
            if (hover != _confirmHover || press != _confirmPress)
            {
                _confirmHover = hover;
                _confirmPress = press;
            }
        }

        private void BeginClose()
        {
            if (_closing) return;
            _closing = true;
            _closeT = 0f;
        }

        // ---------- 工具 ----------

        private Color TintAt(float age)
        {
            if (_tier != 5) return _tint;
            float t = age * 1.15f;
            int i0 = ((int)Mathf.Floor(t)) % 6;
            if (i0 < 0) i0 += 6;
            int i1 = (i0 + 1) % 6;
            float f = t - Mathf.Floor(t);
            f = f * f * (3f - 2f * f);
            return Color.Lerp(PrismColors[i0], PrismColors[i1], f);
        }

        private Particle MakeParticle(Image img, float seed)
        {
            return new Particle { Rect = img.rectTransform, Image = img, Color = img.color, Seed = seed };
        }

        private static float Frac(float v)
        {
            return v - Mathf.Floor(v);
        }

        private static float SmoothStep(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float EaseOutCubic(float value)
        {
            return 1f - Mathf.Pow(1f - value, 3f);
        }

        private static float BackOut(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static Color Alpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
        }

        private static void AddShadow(Text t, Color color, Vector2 dist)
        {
            Shadow s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = color;
            s.effectDistance = dist;
        }

        private static RectTransform CNode(Transform parent, string name, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static Image CImage(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            RectTransform rt = CNode(parent, name, x, y, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Image FullImage(string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Text CText(Transform parent, string name, string content, float x, float y, float w, float h,
            int size, Color color, TextAnchor anchor)
        {
            RectTransform rt = CNode(parent, name, x, y, w, h);
            Text t = rt.gameObject.AddComponent<Text>();
            t.text = content;
            t.font = GetFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        private static Font GetFont()
        {
            // v3.5：字体按当前游戏语言由 Loc.UiFont() 统一挑选（中文/日文/西文/俄文各自取游戏内置字体，切换语言自动重选）。
            return Loc.UiFont();
        }

        private static int _activeCount;
        public static int ActiveCount { get { return _activeCount; } }

        private void Awake()
        {
            _activeCount++;
        }

        private void OnDestroy()
        {
            _activeCount = Mathf.Max(0, _activeCount - 1);
            if (_revealClip != null) UnityEngine.Object.Destroy(_revealClip);
        }
    }
    // v3.47.49: six approved rear motifs, one throttled mesh behind the ring and fish.
    public sealed class TierBackdrop : MaskableGraphic
    {
        private int tier=-1;
        private float age,fade,previousAge=-1f;
        private readonly Image[] blossoms=new Image[6];
        private static readonly Color Silver=new Color32(182,216,240,255), Jade=new Color32(98,244,191,255),
            Ice=new Color32(54,154,255,255), IceTip=new Color32(174,231,255,255),
            Lavender=new Color32(219,182,255,255), Pink=new Color32(255,205,228,255),
            Gold=new Color32(244,180,62,255), GoldLight=new Color32(255,233,144,255);
        private static readonly Vector2[] PetalOutline={
            new Vector2(0,-1.06f),new Vector2(-.54f,-.67f),new Vector2(-.91f,-.12f),new Vector2(-1,.47f),
            new Vector2(-.8f,.91f),new Vector2(-.4f,1.17f),new Vector2(-.1f,1.05f),new Vector2(0,.82f),
            new Vector2(.18f,1.05f),new Vector2(.51f,1.13f),new Vector2(.83f,.83f),new Vector2(.96f,.35f),
            new Vector2(.76f,-.18f),new Vector2(.4f,-.76f)
        };
        private static readonly Vector2[] PetalFacet={
            new Vector2(0,-.9f),new Vector2(-.49f,-.38f),new Vector2(-.72f,.45f),new Vector2(-.4f,.93f),new Vector2(-.1f,.88f),new Vector2(0,.52f)
        };
        private const float Tau=6.28318530718f;
        internal static bool Supports(int t)=>(t>=0&&t<=4)||t==6;
        internal void Configure(int value)
        {
            tier=Supports(value)?value:-1;raycastTarget=false;
            if(tier!=4)return;
            Sprite sprite=ShowcaseSprites.TierTex(4,"gem");
            for(int i=0;i<blossoms.Length;i++)
            {
                var go=new GameObject("Falling sakura "+i,typeof(RectTransform));
                go.transform.SetParent(transform,false);
                Image im=go.AddComponent<Image>();im.sprite=sprite;im.preserveAspect=true;im.raycastTarget=false;
                im.color=new Color(1f,1f,1f,0f);
                var rt=im.rectTransform;rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);rt.pivot=new Vector2(.5f,.5f);
                blossoms[i]=im;
            }
        }
        internal void Animate(float time,float opacity)
        {
            if(tier<0)return;
            // Throttle slow particle motion to 30 Hz; avoid per-frame GameObject churn.
            if(previousAge>=0f&&time>=previousAge&&time-previousAge<1f/30f)return;
            previousAge=age=time;fade=Mathf.Clamp01(opacity);
            if(tier==4)
            {
                int index=0;
                for(int side=-1;side<=1;side+=2)for(int k=0;k<13;k+=5)
                {
                    Vector2 pos=SakuraPosition(side,k,out float a,out float angle,out _);
                    Image im=blossoms[index++];if(im==null)continue;
                    var rt=im.rectTransform;rt.anchoredPosition=pos;
                    float sz=30f+8f*Seed(k,.27f);rt.sizeDelta=new Vector2(sz,sz);
                    rt.localRotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg);
                    im.color=new Color(1,1,1,Mathf.Clamp01(a*fade));
                }
            }
            SetVerticesDirty();
        }
        private static float Seed(int i,float offset)=>Mathf.Repeat(i*.61803398875f+offset,1f);
        private static float Pulse(float u,float strength)=>Mathf.Pow(Mathf.Max(0f,Mathf.Sin(Mathf.PI*u)),strength);
        private static Vector2 Unit(float q)=>new Vector2(Mathf.Cos(q),Mathf.Sin(q));
        private static Vector2 Rot(Vector2 p,float q)
        {
            float c=Mathf.Cos(q),s=Mathf.Sin(q);
            return new Vector2(p.x*c-p.y*s,p.x*s+p.y*c);
        }
        private Color A(Color c,float a){c.a=Mathf.Clamp01(a*fade);return c;}
        private static void Quad(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Vector2 d,Color ca,Color cb,Color cc,Color cd)
        {
            int i=v.currentVertCount;v.AddVert(a,ca,Vector2.zero);v.AddVert(b,cb,Vector2.zero);v.AddVert(c,cc,Vector2.zero);v.AddVert(d,cd,Vector2.zero);
            v.AddTriangle(i,i+1,i+2);v.AddTriangle(i,i+2,i+3);
        }
        private void Stroke(VertexHelper v,Vector2 p,Vector2 q,Color c,float a,float w,bool soft=true)
        {
            if(a*fade<=.002f||w<=0f)return;Vector2 delta=q-p;float len=delta.magnitude;if(len<.0001f)return;
            Vector2 normal=new Vector2(-delta.y,delta.x)/len,n=normal*(w*.5f);
            Color solid=A(c,a);Quad(v,p-n,p+n,q+n,q-n,solid,solid,solid,solid);
            if(!soft)return;
            Vector2 g=normal*(w*.5f+2.9f);Color weak=A(c,a*.20f),zero=A(c,0);
            Quad(v,p-g,p-n,q-n,q-g,zero,weak,weak,zero);Quad(v,p+n,p+g,q+g,q+n,weak,zero,zero,weak);
        }
        private void Dot(VertexHelper v,Vector2 pos,float r,Color c,float a)
        {
            if(a*fade<=.002f||r<=0)return;const int n=10;int p=v.currentVertCount;
            Color solid=A(c,a),edge=A(c,a*.7f),zero=A(c,0);
            v.AddVert(pos,solid,Vector2.zero);
            for(int i=0;i<n;i++)v.AddVert(pos+Unit(i*Tau/n)*r,edge,Vector2.zero);
            for(int i=0;i<n;i++)v.AddVert(pos+Unit(i*Tau/n)*(r+2.3f),zero,Vector2.zero);
            for(int i=0;i<n;i++){int j=(i+1)%n;v.AddTriangle(p,p+1+i,p+1+j);v.AddTriangle(p+1+i,p+1+n+i,p+1+n+j);v.AddTriangle(p+1+i,p+1+n+j,p+1+j);}
        }
        private void Star(VertexHelper v,Vector2 pos,float r,Color col,float a,float rotation=0)
        {
            if(a*fade<=.002f)return;Color c=A(col,a);int b=v.currentVertCount;v.AddVert(pos,c,Vector2.zero);
            for(int i=0;i<8;i++)v.AddVert(pos+Unit(rotation+i*Tau/8)*(i%2==0?r:r*.18f),c,Vector2.zero);
            for(int k=0;k<8;k++)v.AddTriangle(b,b+1+k,b+1+(k+1)%8);
        }
        private void Tri(VertexHelper v,Vector2 a,Vector2 b,Vector2 c,Color color,float alpha)
        {
            int i=v.currentVertCount;Color co=A(color,alpha);v.AddVert(a,co,Vector2.zero);v.AddVert(b,co,Vector2.zero);v.AddVert(c,co,Vector2.zero);v.AddTriangle(i,i+1,i+2);
        }
        private void Shape(VertexHelper v,Vector2 pos,Vector2[] pts,Vector2 size,float angle,Color col,float a,bool outline=false)
        {
            if(a*fade<=.002f)return;Color c=A(col,a);int i=v.currentVertCount;v.AddVert(pos,c,Vector2.zero);
            for(int k=0;k<pts.Length;k++)v.AddVert(pos+Rot(new Vector2(pts[k].x*size.x,pts[k].y*size.y),angle),c,Vector2.zero);
            for(int k=0;k<pts.Length;k++)v.AddTriangle(i,i+1+k,i+1+(k+1)%pts.Length);
            if(!outline)return;
            for(int k=0;k<pts.Length;k++){Vector2 p=pts[k],q=pts[(k+1)%pts.Length];Stroke(v,pos+Rot(new Vector2(p.x*size.x,p.y*size.y),angle),pos+Rot(new Vector2(q.x*size.x,q.y*size.y),angle),Pink,a*.55f,.85f,false);}
        }
        private Vector2 Wave(int side,float u,float q)=>new Vector2(side*(200+55*u+(45+145*u)*Mathf.Cos(q)),8+Mathf.Sin(q)*(28+63*u));
        private void SilverTide(VertexHelper v)
        {
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=0;j<3;j++)
                {
                    float u=Mathf.Repeat(age*.34f+j/3f,1f),a=Pulse(u,1.3f)*.5f;Vector2 prev=Wave(side,u,-1.15f);
                    for(int k=1;k<=24;k++){Vector2 next=Wave(side,u,-1.15f+k*2.3f/24);Stroke(v,prev,next,Silver,a,1.7f);prev=next;}
                    Dot(v,Wave(side,u,-.76f),1.6f,Silver,a*.9f);Dot(v,Wave(side,u,.76f),1.6f,Silver,a*.9f);
                }
                for(int k=0;k<8;k++){float u=Mathf.Repeat(Seed(k,.23f)+age*.20f,1);Vector2 p=new Vector2(side*(244+130*Seed(k,.37f)+11*Mathf.Sin(age*1.2f+k)),-116+232*u);Dot(v,p,1+1.5f*Seed(k,.71f),Silver,.28f*Pulse(u,1));}
            }
        }
        private void JadePlankton(VertexHelper v)
        {
            for(int side=-1;side<=1;side+=2)for(int k=0;k<10;k++)
            {
                float u=Mathf.Repeat(Seed(k,.21f+side*.06f)+age*(.11f+.025f*(k%3)),1f);
                Vector2 p=new Vector2(side*(230+153*Seed(k,.36f))+15*Mathf.Sin(age*1.4f+k*1.6f),-155+303*u);
                float a=Pulse(u,.7f)*(.43f+.16f*Mathf.Sin(k+age)),r=5+12*Seed(k,.11f)+3*u;
                Vector2 prev=p+new Vector2(r,0);
                for(int j=1;j<=16;j++){float q=j*Tau/16;Vector2 next=p+new Vector2(r*Mathf.Cos(q),r*.84f*Mathf.Sin(q));Stroke(v,prev,next,Jade,a,1.6f,false);prev=next;}
                Dot(v,p+new Vector2(-r*.23f,r*.30f),Mathf.Max(1.2f,r*.14f),new Color32(202,255,228,255),a*.95f);
                if(k%3==0)Dot(v,p+new Vector2(r*.7f,-r*.1f),r*.16f,Jade,a*.6f);
            }
        }
        private static Vector2 Track(float q,int side)=>Rot(new Vector2(270*Mathf.Cos(q),109*Mathf.Sin(q)),24f*Mathf.Deg2Rad*side)+new Vector2(0,8);
        private void TwinComets(VertexHelper v)
        {
            for(int side=-1;side<=1;side+=2)
            {
                Vector2 prev=Track(0,side);
                for(int k=1;k<=64;k++){Vector2 next=Track(k*Tau/64,side);Stroke(v,prev,next,Ice,.22f,1,false);prev=next;}
                for(int j=0;j<3;j++)
                {
                    float head=side*(age*.66f+j*Tau/3)+.9f*(side+1);
                    for(int k=0;k<24;k++){float u=k/24f,g=u*u;Stroke(v,Track(head-side*1.08f*(1-u),side),Track(head-side*1.08f*(1-(k+1)/24f),side),Color.Lerp(Ice,IceTip,g),.14f+.81f*g,1+5*g);}
                    Vector2 p=Track(head,side);Dot(v,p,4.8f,IceTip,.96f);Dot(v,p,2.1f,Color.white,1);
                    if(Mathf.Sin(age*2.2f+j*1.7f+side)>.45f)Star(v,p,8,IceTip,.91f);
                }
            }
        }
        private void PurpleShards(VertexHelper v)
        {
            for(int side=-1;side<=1;side+=2)for(int k=0;k<5;k++)
            {
                Vector2 p=new Vector2(side*(255+45*(k%3)+18*Mathf.Sin(age*.9f+k*2.1f)),-112+k*53+12*Mathf.Sin(age*1.1f+k*1.2f));
                float a=.52f+.28f*Mathf.Sin(age*1.9f+k*1.5f),r=13+9*Seed(k,.17f),h=r*(1.5f+.6f*Seed(k,.81f)),q=side*(.36f+.16f*Mathf.Sin(age*1.15f+k));
                Vector2 p0=p+Rot(new Vector2(0,h),q),p1=p+Rot(new Vector2(r,h*.15f),q),p2=p+Rot(new Vector2(r*.55f,-h*.51f),q),p3=p+Rot(new Vector2(0,-h),q),p4=p+Rot(new Vector2(-r*.61f,-h*.23f),q),p5=p+Rot(new Vector2(-r,h*.27f),q);
                Color high=new Color32(174,116,255,255),low=new Color32(108,76,202,255);
                Tri(v,p,p0,p1,high,a*.87f);Tri(v,p,p1,p2,high,a*.87f);Tri(v,p,p2,p3,new Color32(85,36,153,255),a*.9f);
                Tri(v,p,p3,p4,low,a*.93f);Tri(v,p,p4,p5,low,a*.93f);Tri(v,p,p5,p0,low,a*.93f);
                Stroke(v,p0,p1,Lavender,a*.91f,1.5f);Stroke(v,p1,p2,Lavender,a*.91f,1.5f);Stroke(v,p2,p3,Lavender,a*.91f,1.5f);
                Stroke(v,p3,p4,Lavender,a*.91f,1.5f);Stroke(v,p4,p5,Lavender,a*.91f,1.5f);Stroke(v,p5,p0,Lavender,a*.91f,1.5f);
                Stroke(v,p0,p3,Lavender,a*.72f,.95f,false);if(Mathf.Sin(age*2+k*1.7f+side)>.7f)Star(v,p0,7,Lavender,a);
            }
        }
        private Vector2 SakuraPosition(int side,int k,out float a,out float angle,out float size)
        {
            float u=Mathf.Repeat(Seed(k,.12f+(side>0?.29f:0))+age*(.095f+.032f*(k%4)),1f);
            float x=side*(190+188*Seed(k,.32f+side*.04f))+30*Mathf.Sin(u*Tau+k*.91f)+10*Mathf.Sin(age*.8f+k);
            a=Pulse(u,.62f)*(.69f+.19f*Mathf.Sin(age*1.3f+k*1.5f));
            angle=side*(age*.54f+k*1.37f)+.35f*Mathf.Sin(age*1.4f+k);size=8+8*Seed(k,.66f);
            return new Vector2(x,172-352*u);
        }
        private void FallingSakura(VertexHelper v)
        {
            for(int side=-1;side<=1;side+=2)for(int k=0;k<13;k++)
            {
                if(k%5==0)continue;
                Vector2 p=SakuraPosition(side,k,out float a,out float q,out float r),sz=new Vector2(r*.72f,r);
                Color c=new Color32(250,(byte)(126+Mathf.RoundToInt(44*Seed(k,.3f))),(byte)(181+Mathf.RoundToInt(33*Seed(k,.4f))),255);
                Shape(v,p,PetalOutline,sz,q,c,a,true);Shape(v,p,PetalFacet,sz,q,Pink,a*.73f);
                Stroke(v,p+Rot(new Vector2(0,-.79f*r),q),p+Rot(new Vector2(-.09f*sz.x,.48f*r),q),new Color32(190,65,121,255),a*.53f,1,false);
                if(k%6==0&&Mathf.Sin(age*1.4f+k)>.3f)Star(v,p+new Vector2(side*12,-9),5,Pink,a*.72f);
            }
        }
        private void GoldenCorona(VertexHelper v)
        {
            for(int side=-1;side<=1;side+=2)
            {
                for(int k=0;k<7;k++)
                {
                    float q=-.86f+k*.285f+.025f*Mathf.Sin(age*1.15f+k),pulse=.65f+.35f*Mathf.Sin(age*2.15f+k*.85f),ext=(76+23*Mathf.Sin(k*1.9f))*(.85f+.15f*pulse);
                    Vector2 p=new Vector2(side*254*Mathf.Cos(q),254*Mathf.Sin(q)*.64f+9),tip=new Vector2(side*(254+ext)*Mathf.Cos(q),(254+ext)*Mathf.Sin(q)*.64f+9);
                    Vector2 d=tip-p,n=new Vector2(-d.y,d.x).normalized*7,m=p+d*.31f;
                    Tri(v,p,m+n,tip,Gold,.38f+.39f*pulse);Tri(v,p,tip,m-n,Gold,.38f+.39f*pulse);
                    Stroke(v,p,tip,GoldLight,.7f*pulse,1.5f);if(k%2==0)Star(v,tip,7+3*pulse,GoldLight,.69f*pulse);
                }
                for(int j=0;j<6;j++){float u=Mathf.Repeat(Seed(j,.21f)+age*.15f,1);Star(v,new Vector2(side*(259+130*Seed(j,.63f)),-136+264*u),2+4*Seed(j,.1f),GoldLight,.43f*Pulse(u,1));}
            }
        }
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();if(fade<.002f)return;
            switch(tier){case 0:SilverTide(v);break;case 1:JadePlankton(v);break;case 2:TwinComets(v);break;case 3:PurpleShards(v);break;case 4:FallingSakura(v);break;case 6:GoldenCorona(v);break;}
        }
    }

    public sealed class PrismStreamers : MaskableGraphic
    {
        private float time, opacity;
        internal void Animate(float age, float fade)
        {
            time=age;
            opacity=fade;
            SetVerticesDirty();
        }

        // Four vertices across each section give a shaded underside and a bright silk edge.
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            const int steps=108;
            for(int j=0;j<3;j++)
            {
                int start=vh.currentVertCount;
                for(int i=0;i<=steps;i++)
                {
                    float u=i/(float)steps, x=(u-.5f)*908f;
                    float phase=8.8f*u+2.1f*j-time*(j==1 ? -1.45f : 1.68f);
                    float y=(j==0 ? 64f : j==1 ? -47f : -90f)
                        + (j==2 ? 57f : 82f)*Mathf.Sin(phase)+19f*Mathf.Sin(phase*1.73f+j);
                    float twist=Mathf.Cos(phase*1.31f+.52f*time);
                    float width=(j==2 ? 14f : 21f)*(.11f+.89f*Mathf.Abs(twist));
                    float edge=Mathf.SmoothStep(0f,1f,Mathf.Min(u,1f-u)*12f);
                    float side=Mathf.SmoothStep(0f,1f,Mathf.Abs(x)/250f);
                    Color dye=Color.HSVToRGB(Mathf.Repeat(.58f+1.58f*u+j*.32f-time*.084f,1f),.73f,1f);
                    float a=opacity*edge*(.28f+.64f*side)*(j==2 ? .77f : 1f);
                    for(int k=0;k<4;k++)
                    {
                        float v=k==0 ? -1f : k==1 ? -.66f : k==2 ? .8f : 1f;
                        Color c=Color.Lerp(dye,Color.white,k==3 ? .82f : k==2 ? .33f : .04f);
                        c*= (twist<0f ? .76f : 1f)*(k==0 ? .60f : 1f);
                        c.a=a;
                        vh.AddVert(new Vector3(x,y+width*v,0f),c,Vector2.zero);
                        if(i==0 || k==0) continue;
                        int q=start+i*4+k;
                        vh.AddTriangle(q-5,q-4,q);
                        vh.AddTriangle(q-5,q,q-1);
                    }
                }
            }
        }
    }

}