using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// 鱼类悬停详情文本工具：石祭坛选鱼列表、潮汐收藏室鱼缸等共用。
    /// 物品走原版 TooltipListener 纯文本；鱼缸里的鱼只有存档快照 TankFishEntry，则按快照 + 图鉴资料拼出同样的详情。
    /// </summary>
    public static class FishHoverInfo
    {
        /// <summary>取原版悬停提示纯文本并剥掉富文本标签 / 首行鱼名；取不到返回 null。</summary>
        public static string FromItemTooltip(GameItem fish, string title)
        {
            string body = null;
            try
            {
                TooltipListener tl = fish as TooltipListener;
                if (tl != null && tl.HasTooltip())
                {
                    RichText rt = tl.GetTooltip();
                    if (rt != null) body = rt.nakedText;
                }
            }
            catch { body = null; }
            body = CleanRichText(body);
            if (string.IsNullOrEmpty(body)) return null;

            // 原版提示第一行是鱼名（标题已经单独显示了鱼名，这里去掉重复的首行）
            title = (title ?? "").Trim();
            int nl = body.IndexOf('\n');
            if (!string.IsNullOrEmpty(title) && nl > 0)
            {
                string first = body.Substring(0, nl).Trim();
                if (first == title || first.StartsWith(title + " (")) body = body.Substring(nl + 1).TrimStart('\n');
            }
            body = body.Trim('\n');
            return string.IsNullOrEmpty(body) ? null : body;
        }

        /// <summary>
        /// 解析品级（0 普通 … 6 传说，7 畸变）：优先用已记录的品级；缺失时（旧存档鱼 / 宝箱开出的鱼）
        /// 畸变变种 → 7，其余按「售价 ÷ 物种基础价」的倍率反推 0..6，最低兜底 0（普通）→ 保证每条鱼都有品质可显示。
        /// </summary>
        public static int ResolveGrade(int grade, FishRecord rec, long value)
        {
            if (grade >= 0 && grade < Loc.GradeCount) return grade;
            if (rec != null && rec.Aberration) return 7;
            long baseV = rec != null ? rec.Value : 0L;
            if (baseV > 0L && value > 0L)
            {
                float ratio = (float)value / (float)baseV;
                if (ratio >= 4.60f) return 6;
                if (ratio >= 3.35f) return 5;
                if (ratio >= 2.55f) return 4;
                if (ratio >= 1.95f) return 3;
                if (ratio >= 1.50f) return 2;
                if (ratio >= 1.15f) return 1;
            }
            return 0;
        }

        public static string CleanRichText(string body)
        {
            body = (body ?? "").Replace("\r", "");
            try { body = Regex.Replace(body, "<[^>]+>", ""); } catch { }
            body = body.Replace("&nbsp;", " ").Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">");
            // 原版 tooltip 的行首是「· 」列表符，保留即可；去掉多余空行
            return body.Trim('\n');
        }

        /// <summary>鱼缸存档快照 → 详情文本（品质 / 体长 / 体重 / 价值 / 活动时段 / 灵光附魔 / 介绍）。</summary>
        public static string FromTankEntry(TankFishEntry e)
        {
            if (e == null) return "";
            FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
            StringBuilder sb = new StringBuilder();

            // v3.11.39：所有鱼都显示品级（不再只有畸变鱼才显示「畸变」；缺品级记录的老鱼按售价倍率反推 / 兜底「普通」）
            int grade = ResolveGrade(e.grade, rec, e.value);
            AppendLine(sb, Loc.T("info.grade") + Loc.GradeName(grade));

            if (e.cm > 0f)
            {
                string cm = e.cm.ToString("0.0", CultureInfo.InvariantCulture);
                if (rec != null && rec.MinSize > 0f && rec.MaxSize > rec.MinSize)
                    AppendLine(sb, Loc.T("room.info.size", cm,
                        rec.MinSize.ToString("0.#", CultureInfo.InvariantCulture),
                        rec.MaxSize.ToString("0.#", CultureInfo.InvariantCulture)));
                else
                    AppendLine(sb, Loc.T("info.size") + cm + " cm");
            }

            if (e.weightG > 0)
                AppendLine(sb, Loc.T("room.info.weight", e.weightG));

            if (e.value > 0L)
                AppendLine(sb, Loc.T("room.info.value", e.value));

            // v3.11.40：鱼缸喂食生态——显示今天已喂食次数（每条鱼每天最多 2 次）
            AppendLine(sb, Loc.T("room.info.feed", TideRoomState.FeedsToday(e), TideRoomState.MaxFeedsPerFishPerDay));

            // v3.11.42：鱼被喂大后显示当前视觉成长（刚入缸的原始体型不显示）
            float grow = TideRoomState.VisualGrow(e);
            if (grow > 1.01f)
            {
                int pct = (int)Math.Round((grow - 1f) * 100f);
                AppendLine(sb, Loc.T("room.info.grow", pct));
            }

            if (rec != null && !string.IsNullOrEmpty(rec.Active))
            {
                string key = "codex.active." + rec.Active;
                string act = Loc.T(key);
                if (!string.IsNullOrEmpty(act) && act != key)
                    AppendLine(sb, Loc.T("info.active") + act);
            }

            if (e.enchant > 0)
            {
                string boost = SpiritFish.BoostName(e.enchant);
                if (!string.IsNullOrEmpty(boost))
                    AppendLine(sb, Loc.T("room.info.enchant", boost));
            }

            if (rec != null)
            {
                string desc = Loc.FishDesc(rec);
                if (!string.IsNullOrEmpty(desc))
                {
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(desc.Trim());
                }
            }
            else if (!string.IsNullOrEmpty(e.name) && e.name != e.id)
            {
                // 无图鉴资料的外来鱼：至少把名称保留在正文里，避免只有一行属性
                sb.Append('\n').Append(e.name);
            }
            return sb.ToString();
        }

        private static void AppendLine(StringBuilder sb, string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            if (sb.Length > 0) sb.Append('\n');
            sb.Append(line);
        }
    }
}