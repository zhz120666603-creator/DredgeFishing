using System;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// 石祭坛音效：
    ///  - altar_sacrifice.wav      献祭：深渊闷响渐起 + 气泡下沉（约 3.2 秒）
    ///  - altar_bless_whisper.wav  求得祝福（v3.11.27 起）：用户提供的恶魔低语/邪神低笑素材
    ///                             （phatphrogstudio-oni-demon-voice-demonic-laughter），裁静音 + 淡入淡出 + 软饱和（约 3.1 秒）
    /// 两个 WAV 以 16-bit PCM 单声道内嵌进 DLL（EmbeddedAssets/Audio/*.wav），运行时解码为 AudioClip；
    /// 极端情况下内嵌资源缺失时退回程序化合成，保证永远不会静音。
    /// </summary>
    internal static class AltarAudio
    {
        private const int SampleRate = 44100;
        private static float[] _sacrificeSamples;
        private static float[] _blessSamples;
        private static float[] _tentacleSamples;
        private static float[] _refreshSamples;
        private static bool _sacrificeTried;
        private static bool _blessTried;
        private static bool _tentacleTried;
        private static bool _refreshTried;

        public static AudioClip CreateSacrifice()
        {
            try
            {
                if (!_sacrificeTried)
                {
                    _sacrificeTried = true;
                    _sacrificeSamples = DecodeWav("altar_sacrifice.wav");
                }
                float[] data = (_sacrificeSamples != null && _sacrificeSamples.Length > 0)
                    ? _sacrificeSamples
                    : SynthSacrificeFallback();
                if (data == null || data.Length == 0) return null;
                AudioClip clip = AudioClip.Create("Altar / Sacrifice", data.Length, 1, SampleRate, false);
                clip.SetData(data, 0);
                return clip;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] altar sacrifice clip failed: " + e.Message);
                return null;
            }
        }

        public static AudioClip CreateBlessWhisper()
        {
            try
            {
                if (!_blessTried)
                {
                    _blessTried = true;
                    _blessSamples = DecodeWav("altar_bless_whisper.wav");
                }
                float[] data = (_blessSamples != null && _blessSamples.Length > 0)
                    ? _blessSamples
                    : SynthWhisperFallback();
                if (data == null || data.Length == 0) return null;
                AudioClip clip = AudioClip.Create("Altar / Bless Whisper", data.Length, 1, SampleRate, false);
                clip.SetData(data, 0);
                return clip;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] altar bless clip failed: " + e.Message);
                return null;
            }
        }

        /// <summary>v3.21.0 邪神赐福卡牌弹出音效：黑暗中触须游出（约 1.4 秒，内嵌 altar_tentacle.wav，缺失时合成）。</summary>
        public static AudioClip CreateTentacle()
        {
            try
            {
                if (!_tentacleTried)
                {
                    _tentacleTried = true;
                    _tentacleSamples = DecodeWav("altar_tentacle.wav");
                }
                float[] data = (_tentacleSamples != null && _tentacleSamples.Length > 0)
                    ? _tentacleSamples
                    : SynthTentacleFallback();
                if (data == null || data.Length == 0) return null;
                AudioClip clip = AudioClip.Create("Altar / Tentacle", data.Length, 1, SampleRate, false);
                clip.SetData(data, 0);
                return clip;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] altar tentacle clip failed: " + e.Message);
                return null;
            }
        }

        /// <summary>v3.29.3 邪神赐福卡牌「刷新」按钮音效：石质轻敲 + 上行气旋 + 玻璃感琶音（约 0.62 秒，内嵌 bless_refresh.wav，缺失时合成）。</summary>
        public static AudioClip CreateRefresh()
        {
            try
            {
                if (!_refreshTried)
                {
                    _refreshTried = true;
                    _refreshSamples = DecodeWav("bless_refresh.wav");
                }
                float[] data = (_refreshSamples != null && _refreshSamples.Length > 0)
                    ? _refreshSamples
                    : SynthRefreshFallback();
                if (data == null || data.Length == 0) return null;
                AudioClip clip = AudioClip.Create("Altar / Refresh", data.Length, 1, SampleRate, false);
                clip.SetData(data, 0);
                return clip;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] altar refresh clip failed: " + e.Message);
                return null;
            }
        }

        // ------------------------------------------------------------ wav decode (16-bit PCM)

        internal static float[] DecodeWav(string fileName)
        {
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
                if (frames <= 0) return null;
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
                if (sampleRate != SampleRate)
                    mono = Resample(mono, sampleRate, SampleRate);
                return mono;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] altar wav decode failed (" + fileName + "): " + e.Message);
                return null;
            }
        }

        internal static float[] Resample(float[] src, int from, int to)
        {
            if (from == to || src == null || src.Length == 0) return src;
            int n = Math.Max(1, (int)Math.Round(src.Length * (double)to / from));
            float[] dst = new float[n];
            double step = (double)from / to;
            for (int i = 0; i < n; i++)
            {
                double x = i * step;
                int i0 = (int)x;
                int i1 = Math.Min(src.Length - 1, i0 + 1);
                float f = (float)(x - i0);
                dst[i] = src[Math.Min(i0, src.Length - 1)] * (1f - f) + src[i1] * f;
            }
            return dst;
        }

        // ------------------------------------------------------------ fallbacks (only if embedded wav missing)

        // v3.29.3 兜底：内嵌 bless_refresh.wav 缺失时合成同风格的刷新音（轻敲 + 上行气旋 + 四音琶音）
        private static float[] SynthRefreshFallback()
        {
            int n = (int)(SampleRate * 0.62f);
            float[] d = new float[n];
            uint seed = 0x5E27F2E5u;
            float low = 0f, band = 0f, peak = 0.0001f;
            float[] notes = { 783.99f, 1046.50f, 1174.66f, 1567.98f };
            float[] starts = { 0.085f, 0.150f, 0.215f, 0.285f };
            float[] amps = { 0.30f, 0.25f, 0.23f, 0.28f };
            float[] taus = { 0.15f, 0.13f, 0.12f, 0.17f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) & 0xFFFF) / 32768f - 1f;
                float tap = (0.47f * Mathf.Sin(2f * Mathf.PI * 440f * t) + 0.27f * Mathf.Sin(2f * Mathf.PI * 705f * t)) * Mathf.Exp(-t / 0.014f);
                float fc = Mathf.Min(300f * Mathf.Exp(Mathf.Clamp01(t / 0.36f) * 2.55f), SampleRate * 0.16f);
                float f = 2f * Mathf.Sin(Mathf.PI * fc / SampleRate);
                low += f * band;
                band += f * (noise - low - 1.4f * band);
                float wenv = Mathf.Clamp01((t - 0.015f) / 0.05f) * Mathf.Exp(-Mathf.Max(0f, t - 0.11f) / 0.13f);
                float who = band * 2.2f * wenv;
                float chime = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    if (t < starts[k]) continue;
                    float tt = t - starts[k];
                    float env = Mathf.Clamp01(tt / 0.004f) * Mathf.Exp(-tt / taus[k]);
                    float w = Mathf.Sin(2f * Mathf.PI * notes[k] * tt) + 0.30f * Mathf.Sin(2f * Mathf.PI * 2f * notes[k] * tt) + 0.35f * Mathf.Sin(2f * Mathf.PI * notes[k] * 1.003f * tt);
                    chime += amps[k] * env * w / 1.77f;
                }
                float thump = 0.30f * Mathf.Sin(2f * Mathf.PI * 68f * t) * Mathf.Exp(-t / 0.055f);
                float v = (0.85f * tap + thump + who + 0.95f * chime) * Mathf.Clamp01((0.62f - t) / 0.06f);
                d[i] = v;
                float av = Mathf.Abs(v);
                if (av > peak) peak = av;
            }
            float g = 0.86f / peak;
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i] * g, -0.95f, 0.95f);
            return d;
        }

        private static float[] SynthTentacleFallback()
        {
            int n = (int)(SampleRate * 1.45f);
            float[] d = new float[n];
            uint seed = 0x7E27AC1u;
            float lp = 0f, lp2 = 0f, hp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) & 0xFFFF) / 32768f - 1f;
                lp += (noise - lp) * 0.035f;
                lp2 += (lp - lp2) * 0.012f;
                hp += (noise - hp) * 0.22f;
                float env = Mathf.Clamp01(t / 0.35f) * Mathf.Exp(-Mathf.Max(0f, t - 0.75f) * 5.2f);
                float swell = Mathf.Clamp01((t - 0.05f) / 0.85f) * Mathf.Exp(-Mathf.Max(0f, t - 0.9f) * 4.5f);
                float low = Mathf.Sin(2f * Mathf.PI * (42f + 16f * Mathf.Sin(t * 5.5f)) * t) * 0.42f;
                float wobble = Mathf.Sin(2f * Mathf.PI * (148f + 35f * Mathf.Sin(t * 11f)) * t) * 0.08f;
                float wet = (hp - lp) * 0.9f * (0.45f + 0.55f * Mathf.Abs(Mathf.Sin(t * 17f)));
                d[i] = Mathf.Clamp((low * swell + lp2 * 7f * swell + wobble * env + wet * env * 0.5f) * 0.85f, -0.95f, 0.95f);
            }
            return d;
        }

        private static float[] SynthSacrificeFallback()
        {
            int n = (int)(SampleRate * 3.0f);
            float[] d = new float[n];
            uint seed = 0x5AC21Fu;
            float lp = 0f, lp2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) & 0xFFFF) / 32768f - 1f;
                lp += (noise - lp) * 0.02f;
                lp2 += (lp - lp2) * 0.05f;
                float env = Mathf.Clamp01(t / 0.85f) * (t < 0.9f ? 1f : Mathf.Exp(-(t - 0.9f) * 1.4f));
                float rumble = Mathf.Sin(2f * Mathf.PI * (48f - 14f * Mathf.Clamp01(t / 2.4f)) * t) * 0.55f;
                float bubble = Mathf.Sin(2f * Mathf.PI * (220f + 180f * Mathf.Sin(t * 7.3f)) * t) * 0.08f * Mathf.Clamp01((t - 1.2f) / 0.4f);
                d[i] = Mathf.Clamp((rumble + lp2 * 6f + bubble) * env * 0.8f, -0.95f, 0.95f);
            }
            return d;
        }

        private static float[] SynthWhisperFallback()
        {
            int n = (int)(SampleRate * 4.5f);
            float[] d = new float[n];
            uint seed = 0xB1E55u;
            float b1 = 0f, b2 = 0f, b3 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) & 0xFFFF) / 32768f - 1f;
                // 三层带通“低语”：通过单极点低通串联做近似共振峰
                float c1 = 0.06f + 0.03f * Mathf.Sin(t * 3.1f);
                float c2 = 0.16f + 0.06f * Mathf.Sin(t * 5.7f + 1.3f);
                float c3 = 0.30f + 0.10f * Mathf.Sin(t * 9.2f + 0.7f);
                b1 += (noise - b1) * c1;
                b2 += (noise - b2) * c2;
                b3 += (noise - b3) * c3;
                float whisper = (b3 - b2) * 1.6f + (b2 - b1) * 2.2f;
                float gate = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 2.3f + 0.4f)) * Mathf.Abs(Mathf.Sin(t * 0.9f + 1.1f));
                float drone = (Mathf.Sin(2f * Mathf.PI * 110f * t) + Mathf.Sin(2f * Mathf.PI * 116.5f * t) + Mathf.Sin(2f * Mathf.PI * 164.8f * t)) * 0.12f;
                float bell = Mathf.Sin(2f * Mathf.PI * 660f * t) * Mathf.Exp(-Mathf.Max(0f, t - 2.6f) * 2.4f) * (t > 2.6f ? 0.18f : 0f);
                float env = Mathf.Clamp01(t / 0.9f) * Mathf.Clamp01((4.4f - t) / 1.2f);
                d[i] = Mathf.Clamp((whisper * gate * 1.5f + drone + bell) * env * 0.85f, -0.95f, 0.95f);
            }
            return d;
        }
    }
}