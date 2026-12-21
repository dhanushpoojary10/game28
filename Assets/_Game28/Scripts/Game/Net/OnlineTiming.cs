namespace Game28.Game.Net
{
    /// <summary>
    /// Every timing the online play uses, in one place (see Docs/firebase/Bid_Royale_28_Optimized_Architecture.docx, section 3). The fields are
    /// plain statics so tests and a debug setting can change them; the defaults are reasoned starting points, not measured values.
    /// </summary>
    public static class OnlineTiming
    {
        /// <summary>Pause between mailbox checks while a match is being played (milliseconds). The lobby, the result screen and a silent host use <see cref="SlowPollMs"/>.</summary>
        public static int PollMs = 500;
        /// <summary>Pause between mailbox checks when nothing needs a quick answer: waiting in the lobby, the result screen, waiting for a host who is away.</summary>
        public static int SlowPollMs = 1500;
        /// <summary>A phone with nothing to say still sends a short "still here" this often.</summary>
        public static int HeartbeatMs = 10000;
        /// <summary>No message from the other side for this long counts as gone.</summary>
        public static int TimeoutMs = 30000;
        /// <summary>How often the host renews the table's lease (live/CODE).</summary>
        public static int LeaseMs = 60000;
        /// <summary>A guest waits this long for a silent host to come back before the match is over for it.</summary>
        public static int HostAwayMs = 180000;
        /// <summary>How many stale tables a phone removes each time it opens a table.</summary>
        public static int SweepCount = 5;
        /// <summary>
        /// A table whose "last seen" is older than this may be taken over by another phone. Must match the rules in Docs/firebase-rules.json
        /// (600000) and stay well above the time a host may be away.
        /// </summary>
        public static int StaleMs = 600000;
        /// <summary>A host's saved table can be opened again for this long after it was last saved (the same window guests wait for).</summary>
        public static int ResumeWindowMs = 180000;
        /// <summary>After a round, the table waits this long for every person to be ready, then goes on (0 = wait for ever).</summary>
        public static float ReadySeconds = 45f;
        /// <summary>How often the usage counters are written to the log.</summary>
        public static int UsageLogMs = 60000;
    }
}
