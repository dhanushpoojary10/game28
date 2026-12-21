using System;

namespace Game28.Game.Money
{
    /// <summary>
    /// The hold before each new game at a hosted online table (Technical Plan 5.2): asks for the next entry, waits for the answer, and says
    /// go, wait or close to <see cref="TableSession.NextGameGate"/>. A free game or 20 coins is used; with neither the host gets the limit
    /// dialog; with no internet it tries again every few seconds; a host who let the Ready time run out is not charged for a game and the table closes.
    /// </summary>
    public sealed class NextGameEntry
    {
        readonly string room;
        readonly Func<float> clock;
        /// <summary>Shows the limit dialog: (what to do after coins were earned, what to do if the host gives up).</summary>
        readonly Action<Action, Action> showLimit;
        /// <summary>Closes the table with this reason shown to everyone.</summary>
        readonly Action<string> closeTable;
        int asked;
        EntryResult result;
        bool limitShown;
        float retryAt;

        public NextGameEntry(string room, Func<float> clock, Action<Action, Action> showLimit, Action<string> closeTable)
        {
            this.room = room;
            this.clock = clock;
            this.showLimit = showLimit;
            this.closeTable = closeTable;
        }

        public TableSession.Gate Poll(int matchNo, bool hostLetReadyRunOut)
        {
            if (hostLetReadyRunOut)
            {
                closeTable("The host was away, so the table closed after the last game.");
                return TableSession.Gate.Close;
            }
            if (asked != matchNo) { asked = matchNo; Ask(matchNo); }
            if (result == null) return TableSession.Gate.Wait;
            switch (result.outcome)
            {
                case EntryOutcome.Started:
                    asked = 0; result = null; limitShown = false;
                    return TableSession.Gate.Go;
                case EntryOutcome.Limit:
                    if (!limitShown)
                    {
                        limitShown = true;
                        showLimit(() => { asked = 0; result = null; limitShown = false; },
                                  () => closeTable("You have no free games or coins left for another game, so the table closed."));
                    }
                    return TableSession.Gate.Wait;
                default:
                    // no internet right now: the table waits and asks again every few seconds
                    if (clock() >= retryAt) { retryAt = clock() + 5f; result = null; Ask(matchNo); }
                    return TableSession.Gate.Wait;
            }
        }

        void Ask(int matchNo) => Economy.StartEntry(room, matchNo, r => { if (asked == matchNo) result = r; });
    }
}
