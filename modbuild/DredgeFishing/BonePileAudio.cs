using System;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// 鱼骨音效（v3.11.58 引入；v3.11.59 调整分工）：
    ///  - bone_stack.wav   → 单根鱼骨头移动时拿起 / 放下的音效（两声清脆干燥的「咔哒、咔嗒」，
    ///                        通过原版 AudioDirectory.RegisterModClip 注册为物品拖拽音）
    ///  - bone_upgrade.wav → 鱼骨 / 骨堆堆叠音效（开场一叠 + 连续骨节滚落，叠放成功时播放）
    /// 两个 WAV 以 16-bit PCM 单声道内嵌进 DLL（EmbeddedAssets/Audio/*.wav），运行时解码为 AudioClip；
    /// 堆叠音沿用原版棘轮音源（EmporiumAudioPlayer.ratchet）的混音组与音量设置。
    /// 若内嵌资源缺失，退回程序化骨响，保证不会静音也不会变回原版棘轮声。
    /// </summary>
    internal static class BonePileAudio
    {
        private const int SampleRate = 44100;
        /// <summary>单根鱼骨头拿起 / 放下的拖拽音效 ID（注册进原版 AudioDirectory）。</summary>
        public const string MoveSoundId = "dredge_fish_bone_move";

        private static AudioClip _moveClip;
        private static AudioClip _pileClip;
        private static bool _moveTried;
        private static bool _pileTried;
        private static bool _moveRegistered;
        private static AudioSource _source;

        /// <summary>把前半段骨头声注册给原版音频目录，供单根鱼骨头的 soundDragStart / soundDragEnd 使用。</summary>
        public static bool EnsureMoveClipRegistered()
        {
            try
            {
                if (_moveRegistered) return true;
                AudioClip clip = GetMoveClip();
                if (clip == null) return false;
                AudioDirectory.RegisterModClip(MoveSoundId, clip);
                _moveRegistered = true;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] bone move clip register failed: " + e.Message);
                return false;
            }
        }

        /// <summary>将一根鱼骨叠到鱼骨 / 骨堆上时播放（后半段：开场一叠 + 连续骨节滚落）。</summary>
        public static void PlayStack()
        {
            try
            {
                AudioClip clip = GetPileClip();
                if (clip == null) return;
                AudioSource src = EnsureSource();
                if (src == null) return;
                src.PlayOneShot(clip, 1f);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] bone pile sound failed: " + e.Message);
            }
        }

        private static AudioClip GetMoveClip()
        {
            if (_moveClip != null) return _moveClip;
            if (!_moveTried)
            {
                _moveTried = true;
                _moveClip = LoadClip("bone_stack.wav", "BoneMove / Stack", false);
            }
            return _moveClip;
        }

        private static AudioClip GetPileClip()
        {
            if (_pileClip != null) return _pileClip;
            if (!_pileTried)
            {
                _pileTried = true;
                _pileClip = LoadClip("bone_upgrade.wav", "BonePile / Stack", true);
            }
            return _pileClip;
        }

        private static AudioClip LoadClip(string fileName, string clipName, bool upgrade)
        {
            try
            {
                float[] data = DecodeWav(fileName);
                if (data == null || data.Length == 0) data = SynthFallback(upgrade);
                if (data == null || data.Length == 0) return null;
                AudioClip clip = AudioClip.Create(clipName, data.Length, 1, SampleRate, false);
                clip.SetData(data, 0);
                return clip;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] bone pile clip failed (" + fileName + "): " + e.Message);
                return null;
            }
        }

        private static AudioSource EnsureSource()
        {
            if (_source != null) return _source;

            GameObject go = new GameObject("DredgeFishing_BonePileAudio");
            UnityEngine.Object.DontDestroyOnLoad(go);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0f;
            src.volume = 0.8f;
            src.priority = 128;

            // 沿用被替换掉的原版棘轮音源设置：同一混音组、同一音量基准、同一暂停行为。
            AudioSource reference = null;
            try
            {
                EmporiumAudioPlayer player = EmporiumAudioPlayer.Instance;
                if (player != null) reference = player.ratchet;
            }
            catch { }
            if (reference != null)
            {
                try
                {
                    src.volume = Mathf.Clamp(reference.volume, 0.5f, 1f);
                    src.priority = reference.priority;
                    src.ignoreListenerPause = reference.ignoreListenerPause;
                    src.bypassEffects = reference.bypassEffects;
                    src.bypassListenerEffects = reference.bypassListenerEffects;
                    src.bypassReverbZones = reference.bypassReverbZones;
                    src.outputAudioMixerGroup = reference.outputAudioMixerGroup;
                }
                catch { }
            }

            _source = src;
            return _source;
        }

        // ------------------------------------------------------------ wav decode (16-bit PCM)

        private static float[] DecodeWav(string fileName)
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
                Debug.LogWarning("[DredgeFishing] bone pile wav decode failed (" + fileName + "): " + e.Message);
                return null;
            }
        }

        private static float[] Resample(float[] src, int from, int to)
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

        // ------------------------------------------------------------ fallback (only if embedded wav missing)

        private static float[] SynthFallback(bool upgrade)
        {
            float dur = upgrade ? 0.62f : 0.30f;
            int n = (int)(SampleRate * dur);
            float[] d = new float[n];
            // 多点骨响时间表（秒）与相对力度
            float[] taps = upgrade
                ? new[] { 0.000f, 0.045f, 0.090f, 0.140f, 0.210f, 0.300f, 0.390f, 0.470f }
                : new[] { 0.000f, 0.135f };
            float[] amps = upgrade
                ? new[] { 1.00f, 0.62f, 0.78f, 0.52f, 0.58f, 0.44f, 0.38f, 0.28f }
                : new[] { 1.00f, 0.60f };
            uint seed = upgrade ? 0xB06E2u : 0xB06E1u;
            float prevNoise = 0f;
            float peak = 0.0001f;
            for (int k = 0; k < taps.Length; k++)
            {
                int start = (int)(taps[k] * SampleRate);
                int len = Math.Min(n - start, (int)(0.085f * SampleRate));
                for (int i = 0; i < len; i++)
                {
                    float t = i / (float)SampleRate;
                    seed = seed * 1664525u + 1013904223u;
                    float noise = ((seed >> 8) & 0xFFFF) / 32768f - 1f;
                    float hp = noise - prevNoise;
                    prevNoise = noise;
                    float env = (1f - Mathf.Exp(-t / 0.0007f)) * Mathf.Exp(-t / 0.016f);
                    float s = Mathf.Sin(2f * Mathf.PI * 520f * t) * 0.50f * Mathf.Exp(-t / 0.024f)
                            + Mathf.Sin(2f * Mathf.PI * 930f * t) * 0.42f * Mathf.Exp(-t / 0.016f)
                            + Mathf.Sin(2f * Mathf.PI * 1560f * t) * 0.30f * Mathf.Exp(-t / 0.010f)
                            + Mathf.Sin(2f * Mathf.PI * 235f * t) * 0.36f * Mathf.Exp(-t / 0.028f)
                            + hp * 0.22f * Mathf.Exp(-t / 0.0022f);
                    float v = d[start + i] + s * env * amps[k];
                    d[start + i] = v;
                    float av = Mathf.Abs(v);
                    if (av > peak) peak = av;
                }
            }
            float gain = 0.86f / peak;
            int fade = Math.Min(n, (int)(0.025f * SampleRate));
            for (int i = 0; i < n; i++)
            {
                float v = d[i] * gain;
                if (i >= n - fade) v *= (n - 1 - i) / (float)fade;
                d[i] = Mathf.Clamp(v, -0.95f, 0.95f);
            }
            return d;
        }
    }
}