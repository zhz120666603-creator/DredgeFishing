using System;
using System.Collections.Generic;
using Steamworks;
using UnityEngine;

namespace DredgeFishing
{
    public sealed class LeaderboardRow
    {
        public int Rank;
        public string Name;
        public int Score;
        public string Fish;
        public ulong SteamId;
    }

    /// <summary>
    /// 深空暗涌 · 全球排行榜客户端（Steam 排行榜，任何订阅本 mod、在 Steam 上游戏的玩家都会自动上榜）：
    ///   · 七榜共用十五日周期，独立于历史累计成绩。
    ///   · 前100名在本地滚动，另取本人排名，保持原有上传限速。
    ///    · 失败、超时（20s）、Steam 离线都有可读提示，并保留上次成功的数据。
    /// 实现参考 CS 武器拓展（3834110482）的 Steam 排行榜方案，使用游戏自带的 Steamworks.NET。
    /// </summary>
    public static class LeaderboardService
    {
        public const int PageSize = 8;
        public const int Limit = 100;
        public static int First { get; private set; }
        public static int Last => Mathf.Max(0, _rows.Count - PageSize);
        public static void Scroll(int delta)
        {
            if (Loading) return;
            int next = Mathf.Clamp(First + delta, 0, Last);
            if (next == First) return;
            First = next;
            
            LeaderboardWindow.RefreshView();
        }
        public const int BoardCount = 7;

        // 榜单键（ASCII、带版本后缀，避免与其它模组冲突）
        private static readonly string[] BoardKeys =
        {
            "DF_Deepsea_Casts_v1",
            "DF_Deepsea_FishSacrificed_v1",
            "DF_Deepsea_AchPts_v1",
            "DF_Deepsea_Legend_v2",
            "DF_Deepsea_FarmDays_v2",
            "DF_Deepsea_SeaChests_v1", "DF_Deepsea_TrophyCatches_v1"
        };
        public static readonly string[] BoardTitleKeys =
        {
            "lb.board.casts", "lb.board.sacrifice", "lb.board.achpts", "lb.board.sales", "lb.board.bestSale", "lb.board.chests", "lb.board.trophies"
        };

        private static int[] _requestDetails;
        internal static bool HasFish(int tab) => tab == 3 || tab == 4;
        // Versioned payload uses the stable identifier, never a locale-specific name or array position.
        internal static int[] Details(int tab)
        {
            var fish = FishAchievements.SeasonFish(tab);
            if (!HasFish(tab) || string.IsNullOrEmpty(fish.Id) || fish.Id.Length > 60) return EmptyDetails;
            int[] data = new int[4+fish.Id.Length];
            data[0]=fish.IsTrophy?3:2; data[3]=fish.Grams; data[1]=fish.Grade; data[2]=fish.Hundredths;
            for (int i=0;i<fish.Id.Length;i++) data[i+4]=fish.Id[i];
            return data;
        }
        internal static string FishLabel(int[] data, int count)
        {
            if (count < 4 || count > data.Length || (data[0]!=1 && data[0]!=2 && data[0]!=3) || data[1]<0 || data[1]>8 || data[2]<0) return "—";
            int start=data[0]>=2?4:3;
            if (count<=start) return "—";
            string weight=start==4 && data[3]>0 ? "  ·  "+(data[3]>=1000 ? (data[3]/1000f).ToString("0.###")+" kg" : data[3]+" g") : "";
            char[] id = new char[count-start];
            for (int i=0;i<id.Length;i++) {
                int code=data[i+start];
                if (code<32 || code>126) return "—";
                id[i]=(char)code;
            }
            string key = new string(id);
            if (key.StartsWith("@",StringComparison.Ordinal))
            {
                if (FishSpecies.All.TryGetValue(key.Substring(1),out FishSpecies species) && species!=null)
                    return species.GetDisplayName()+"  ·  —  ·  —"+weight;
                return "—";
            }
            if (data[1]>7) return "—";
            var fish=DredgeFishingMod.FindFishRecord(key);
            if (fish==null) return "—";
            return (data[0]==3 ? "["+Loc.T("gf.trophy")+"] " : "")+Loc.FishName(fish)+"  ·  "+Loc.GradeName(data[1])+"  ·  "+
                (data[2]>0 ? FishExtraUi.SizeText(data[2]/100f) : "—")+weight;
        }
        private static readonly int[] EmptyDetails = new int[0];
        private const float TimeoutSeconds = 20f;

        public static int CurrentTab { get; private set; }
        
        public static bool Loading { get; private set; }
        public static bool IsError { get; private set; }
        public static string Message { get; private set; }
        public static int TotalPlayers { get; private set; }
        public static bool HasMyRank { get; private set; }
        public static int MyRank { get; private set; }
        public static string MyFish { get; private set; }
        public static int MyBoardScore { get; private set; }
        public static bool HasLoadedPage { get; private set; }

        private static readonly List<LeaderboardRow> _rows = new List<LeaderboardRow>();
        public static IReadOnlyList<LeaderboardRow> Rows { get { return _rows; } }

        public static event Action OnChanged;

        // 每个榜单本会话最近一次成功提交的分数
        private static readonly Dictionary<string, int> _lastUploaded = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<float> _uploadTimes = new List<float>();
        private static float _lastRequestTime = -99f;

        // 当前请求上下文
        private static int _requestId;
        private static int _requestTab;

        private static int _requestScore;
        private static bool _requestUploadWanted;
        private static float _requestStart;

        private static string _pendingNotice;
        private static bool _pendingNoticeError;
        private static readonly List<IDisposable> _calls = new List<IDisposable>();

        // ------------------------------------------------------------------ 本地分数

        public static int LocalScore(int tab)
        {
            try
            {
                return FishAchievements.SeasonScore(tab);
            }
            catch { }
            return 0;
        }

        public static ulong SelfIdOrZero()
        {
            try { return SteamUser.GetSteamID().m_SteamID; } catch { return 0UL; }
        }

        public static string FormatScore(int tab, int score)
        {
            if (tab == 2) return Loc.T("lb.score.points", FishExtraUi.Num(score));
            if (tab == 3) return Loc.T("lb.score.points",FishExtraUi.Num(score));
            if (tab == 4) return Loc.T("lb.days",FishExtraUi.Num(score));
            return FishExtraUi.Num(score);
        }

        // ------------------------------------------------------------------ 打开 / 切换 / 翻页 / 刷新

        public static void OpenTab(int tab, bool resetPage)
        {
            if (SteamReady(out _)) FishAchievements.SyncClock(SteamUtils.GetServerRealTime());
            tab = Mathf.Clamp(tab, 0, BoardCount - 1);
            if (resetPage || _period!=FishAchievements.CurrentSeason)
            {
                CancelPending();
                _period=FishAchievements.CurrentSeason;
                _lastRequestTime=-99f;
                MyFish=null;
                CurrentTab = tab;
                First = 0;
                HasLoadedPage = false;
                _rows.Clear();
                TotalPlayers = 0; HasMyRank = false; MyRank = 0; MyBoardScore = 0;
                Message = null; IsError = false;
            }
            else CurrentTab = tab;
            BeginRequest(true);
        }

        public static void Refresh()
        {
            if (Loading) return;
            BeginRequest(true);
        }

        public static void CancelPending()
        {
            _requestId++;
            DisposeCalls();
            Loading = false;
        }

        private static void Notify()
        {
            try { OnChanged?.Invoke(); } catch { }
        }

        static int _period;
        static float nextClock;
        public static void Tick()
        {
            if (Time.unscaledTime>=nextClock)
            {
                nextClock=Time.unscaledTime+30f;
                if (SteamReady(out _)) FishAchievements.SyncClock(SteamUtils.GetServerRealTime());
            }
            if (LeaderboardWindow.IsOpen && _period!=FishAchievements.CurrentSeason)
            {
                OpenTab(CurrentTab,true);
                return;
            }
            if (!Loading) return;
            if (Time.unscaledTime - _requestStart > TimeoutSeconds)
            {
                _requestId++;
                DisposeCalls();
                Loading = false;
                IsError = true;
                Message = Loc.T("lb.err.timeout");
                Notify();
            }
        }

        private static void DisposeCalls()
        {
            for (int i = 0; i < _calls.Count; i++)
            {
                try { _calls[i].Dispose(); } catch { }
            }
            _calls.Clear();
        }

        private static bool SteamReady(out string reason)
        {
            reason = Loc.T("lb.err.notReady");
            try
            {
                if (UnityEngine.Object.FindObjectOfType<SteamManager>() == null)
                {
                    return false;
                }
                if (!SteamManager.Initialized)
                {
                    return false;
                }
                if (!SteamUser.BLoggedOn())
                {
                    reason = Loc.T("lb.err.offline");
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                reason = Loc.T("lb.err.unknown") + " " + e.Message;
                return false;
            }
        }

        private static bool CanUploadNow(string boardKey, int score)
        {
            if (score <= 0) return false;
            int last;
            if (_lastUploaded.TryGetValue(boardKey, out last) && score <= last) return false;
            float now = Time.unscaledTime;
            for (int i = _uploadTimes.Count - 1; i >= 0; i--)
            {
                if (now - _uploadTimes[i] > 600f) _uploadTimes.RemoveAt(i);
            }
            return _uploadTimes.Count < 10;
        }

        private static void BeginRequest(bool uploadWanted)
        {
            string reason;
            if (!SteamReady(out reason))
            {
                _requestId++;
                DisposeCalls();
                Loading = false;
                IsError = true;
                Message = reason;
                Notify();
                return;
            }
            if (Loading) return;
            float now = Time.unscaledTime;
            if (now - _lastRequestTime < 0.5f) return;
            _lastRequestTime = now;

            _requestId++;
            int rid = _requestId;
            DisposeCalls();
            Loading = true;
            IsError = false;
            _pendingNotice = null;
            _pendingNoticeError = false;
            Message = Loc.T("lb.loading");
            _requestTab = CurrentTab;

            _requestScore = LocalScore(_requestTab);
            _requestDetails = Details(_requestTab);
            _requestUploadWanted = uploadWanted;
            _requestStart = now;

            Notify();

            string key = BoardKeys[_requestTab]+"_s"+_period.ToString(System.Globalization.CultureInfo.InvariantCulture);
            bool wantUpload = uploadWanted && _requestScore > 0 && CanUploadNow(key, _requestScore);
            if (uploadWanted && _requestScore > 0 && !wantUpload)
            {
                int last;
                if (_lastUploaded.TryGetValue(key, out last) && _requestScore > last)
                {
                    _pendingNotice = Loc.T("lb.notice.rateLimit");
                    _pendingNoticeError = false;
                }
            }
            bool create = wantUpload;
            NativeCall<LeaderboardFindResult_t> call = new NativeCall<LeaderboardFindResult_t>(
                create ? SteamUserStats.FindOrCreateLeaderboard(key, ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric)
                       : SteamUserStats.FindLeaderboard(key),
                (LeaderboardFindResult_t res, bool failed) =>
                {
                    if (rid != _requestId || _period!=FishAchievements.CurrentSeason) return;
                    try
                    {
                        if (failed)
                        {
                            Finish(rid, Loc.T("lb.err.find"), true, false);
                            return;
                        }
                        if (res.m_bLeaderboardFound == 0 || res.m_hSteamLeaderboard.m_SteamLeaderboard == 0L)
                        {
                            if (create)
                            {
                                Finish(rid, Loc.T("lb.err.create"), true, false);
                            }
                            else
                            {
                                _rows.Clear();
                                TotalPlayers = 0; HasMyRank = false; MyRank = 0; MyBoardScore = 0; HasLoadedPage = true;
                                Finish(rid, Loc.T("lb.empty"), false, true);
                            }
                            return;
                        }
                        string foundName = null;
                        try { foundName = SteamUserStats.GetLeaderboardName(res.m_hSteamLeaderboard); } catch { }
                        if (!string.IsNullOrEmpty(foundName) && foundName != key)
                        {
                            Finish(rid, Loc.T("lb.err.mismatch"), true, false);
                            return;
                        }
                        ulong board = res.m_hSteamLeaderboard.m_SteamLeaderboard;
                        if (wantUpload)
                        {
                            UploadThenDownload(rid, board, key);
                        }
                        else
                        {
                            DownloadTop(rid, board);
                        }
                    }
                    catch (Exception e)
                    {
                        Finish(rid, Loc.T("lb.err.unknown") + " " + e.Message, true, false);
                    }
                });
            _calls.Add(call);
        }

        private static void UploadThenDownload(int rid, ulong board, string key)
        {
            int score = _requestScore;
            _uploadTimes.Add(Time.unscaledTime);
            NativeCall<LeaderboardScoreUploaded_t> call = new NativeCall<LeaderboardScoreUploaded_t>(
                SteamUserStats.UploadLeaderboardScore(new SteamLeaderboard_t(board), ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodKeepBest, score, _requestDetails, _requestDetails.Length),
                (LeaderboardScoreUploaded_t res, bool failed) =>
                {
                    if (rid != _requestId || _period!=FishAchievements.CurrentSeason) return;
                    bool ok = !failed && res.m_bSuccess != 0 && res.m_hSteamLeaderboard.m_SteamLeaderboard == board;
                    if (ok)
                    {
                        _lastUploaded[key] = score;
                    }
                    else if (!_pendingNoticeError)
                    {
                        _pendingNotice = Loc.T("lb.notice.uploadFailed");
                        _pendingNoticeError = false;
                    }
                    try
                    {
                        DownloadTop(rid, board);
                    }
                    catch (Exception e)
                    {
                        Finish(rid, Loc.T("lb.err.unknown") + " " + e.Message, true, false);
                    }
                });
            _calls.Add(call);
        }

        private static void DownloadTop(int rid, ulong board)
        {

            int start = 1;
            int end = Limit;
            NativeCall<LeaderboardScoresDownloaded_t> call = new NativeCall<LeaderboardScoresDownloaded_t>(
                SteamUserStats.DownloadLeaderboardEntries(new SteamLeaderboard_t(board), ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, start, end),
                (LeaderboardScoresDownloaded_t res, bool failed) =>
                {
                    if (rid != _requestId || _period!=FishAchievements.CurrentSeason) return;
                    try
                    {
                        if (failed || res.m_hSteamLeaderboard.m_SteamLeaderboard != board)
                        {
                            Finish(rid, Loc.T("lb.err.download"), true, false);
                            return;
                        }
                        int total = 0;
                        try { total = SteamUserStats.GetLeaderboardEntryCount(new SteamLeaderboard_t(board)); } catch { }
                        if (total < 0) total = 0;
                        List<LeaderboardRow> rows = ReadRows(res, failed, Limit);
                        rows.RemoveAll(row => row.Rank < 1 || row.Rank > Limit);
                        TotalPlayers = total;
                        _rows.Clear();
                        _rows.AddRange(rows);
                        First = Mathf.Clamp(First, 0, Last);
                        
            
                        HasLoadedPage = true;
                        if (total > 0)
                        {
                            DownloadSelf(rid, board);
                        }
                        else
                        {
                            HasMyRank = false; MyRank = 0; MyBoardScore = 0;
                            Finish(rid, _pendingNotice ?? Loc.T("lb.empty"), _pendingNoticeError, true);
                        }
                    }
                    catch (Exception e)
                    {
                        Finish(rid, Loc.T("lb.err.unknown") + " " + e.Message, true, false);
                    }
                });
            _calls.Add(call);
        }

        private static void DownloadSelf(int rid, ulong board)
        {
            NativeCall<LeaderboardScoresDownloaded_t> call = new NativeCall<LeaderboardScoresDownloaded_t>(
                SteamUserStats.DownloadLeaderboardEntries(new SteamLeaderboard_t(board), ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobalAroundUser, 0, 0),
                (LeaderboardScoresDownloaded_t res, bool failed) =>
                {
                    if (rid != _requestId || _period!=FishAchievements.CurrentSeason) return;
                    try
                    {
                        List<LeaderboardRow> self = ReadRows(res, failed, 1);
                        if (self.Count > 0)
                        {
                            MyRank = self[0].Rank;
                            MyBoardScore = self[0].Score;
                            MyFish = self[0].Fish;
                            HasMyRank = true;
                        }
                        else
                        {
                            HasMyRank = false; MyRank = 0; MyBoardScore = 0;
                        }
                        Finish(rid, _pendingNotice, _pendingNoticeError, true);
                    }
                    catch (Exception e)
                    {
                        Finish(rid, Loc.T("lb.err.unknown") + " " + e.Message, true, false);
                    }
                });
            _calls.Add(call);
        }

        private static List<LeaderboardRow> ReadRows(LeaderboardScoresDownloaded_t res, bool failed, int max)
        {
            List<LeaderboardRow> list = new List<LeaderboardRow>();
            if (failed || res.m_hSteamLeaderboardEntries.m_SteamLeaderboardEntries == 0L) return list;
            int count = res.m_cEntryCount;
            if (count < 0 || count > max) throw new InvalidOperationException("bad entry count");
            LeaderboardEntry_t entry = default(LeaderboardEntry_t);
            int[] details = new int[64];
            for (int i = 0; i < count; i++)
            {
                if (!SteamUserStats.GetDownloadedLeaderboardEntry(res.m_hSteamLeaderboardEntries, i, out entry, details, details.Length))
                {
                    throw new InvalidOperationException("entry missing");
                }
                string name = null;
                try { name = SteamFriends.GetFriendPersonaName(entry.m_steamIDUser); } catch { }
                if (string.IsNullOrEmpty(name) || name == "[unknown]")
                {
                    try { SteamFriends.RequestUserInformation(entry.m_steamIDUser, true); } catch { }
                    name = "Steam #" + entry.m_steamIDUser.m_SteamID;
                }
                list.Add(new LeaderboardRow
                {
                    Rank = entry.m_nGlobalRank,
                    Name = name,
                    Score = entry.m_nScore,
                    Fish = FishLabel(details,entry.m_cDetails),
                    SteamId = entry.m_steamIDUser.m_SteamID
                });
            }
            return list;
        }

        private static void Finish(int rid, string message, bool isError, bool keepData)
        {
            if (rid != _requestId || _period!=FishAchievements.CurrentSeason) return;
            Loading = false;
            IsError = isError;
            Message = message;
            DisposeCalls();
            Notify();
        }

        // ------------------------------------------------------------------ NativeCall

        private sealed class NativeCall<T> : IDisposable
        {
            private readonly SteamAPICall_t _handle;
            private CallResult<T> _result;
            private Action<T, bool> _callback;
            private bool _complete;
            private bool _disposed;

            internal NativeCall(SteamAPICall_t handle, Action<T, bool> callback)
            {
                _handle = handle;
                _callback = callback;
                if (handle == SteamAPICall_t.Invalid)
                {
                    Run(default(T), true);
                    return;
                }
                _result = CallResult<T>.Create((CallResult<T>.APIDispatchDelegate)Run);
                try
                {
                    _result.Set(handle, (CallResult<T>.APIDispatchDelegate)null);
                }
                catch
                {
                    Dispose();
                    throw;
                }
            }

            private void Run(T data, bool failed)
            {
                if (_disposed) return;
                _complete = true;
                Action<T, bool> cb = _callback;
                _callback = null;
                try { if (cb != null) cb(data, failed); }
                finally { Dispose(); }
            }

            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _callback = null;
                if (_result != null)
                {
                    try { _result.Cancel(); _result.Dispose(); } catch { }
                    _result = null;
                }
            }
        }
    }
}