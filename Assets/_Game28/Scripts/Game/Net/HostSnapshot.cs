using System;
using UnityEngine;

namespace Game28.Game.Net
{
    /// <summary>
    /// What a host phone keeps about its running online table, so that if the app is closed or killed it can open the same table again
    /// (same code) and the friends can come back. It keeps the score, the dealer and who sat where. It does not keep the cards of the deal in
    /// progress (nothing in the game can save those), so that deal is dealt again by the same dealer. Kept on the host's own phone only.
    /// </summary>
    [Serializable]
    public sealed class HostSnapshot
    {
        public string code;
        public long savedAt;          // UTC milliseconds
        public int dealer, roundsPlayed, hostSeat;
        public int matchNo = 1;       // the number of the game being played at this table (the 1 of "KQPM-1")
        public string entryKey = "";  // the entry the host opened for that game: room code + game number. "" for a table saved before the economy existed
        public string entryKind = ""; // "free" or "coins"
        public bool dealFinished;     // a round of that game has been scored, so the entry is for a game that was played
        public int[] points = new int[2];
        public string[] names = new string[4];
        public int[] faces = { -1, -1, -1, -1 };
        public string[] deviceIds = { "", "", "", "" }; // by seat: the phone that sat there ("" for the host and for computers)

        public static long NowMs => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        /// <summary>Whether the table can still be opened again: young enough, and complete.</summary>
        public bool IsUsable(long nowMs) =>
            !string.IsNullOrEmpty(code) && code.Length == RoomCode.Length && names != null && names.Length == 4 && deviceIds != null && deviceIds.Length == 4
            && points != null && points.Length == 2 && faces != null && faces.Length == 4 && hostSeat >= 0 && hostSeat < 4
            && nowMs - savedAt >= 0 && nowMs - savedAt <= OnlineTiming.ResumeWindowMs;
    }

    /// <summary>Saves the snapshot in the phone's preferences.</summary>
    public static class HostSnapshotStore
    {
        public const string Key = "g28.hostsnap";

        public static void Save(HostSnapshot s)
        {
            if (s == null) return;
            s.savedAt = HostSnapshot.NowMs;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(s));
            PlayerPrefs.Save();
        }

        public static HostSnapshot Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<HostSnapshot>(json); }
            catch (Exception) { return null; }
        }

        /// <summary>The saved table if it can still be opened again, else null.</summary>
        public static HostSnapshot Usable()
        {
            var s = Load();
            return s != null && s.IsUsable(HostSnapshot.NowMs) ? s : null;
        }

        public static void Clear()
        {
            if (!PlayerPrefs.HasKey(Key)) return;
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
