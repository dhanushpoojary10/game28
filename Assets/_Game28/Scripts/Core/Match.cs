using System;

namespace Game28.Core
{
    /// <summary>
    /// Running game-point score across rounds. The team that made its bid, or the opponents of a team that missed,
    /// scores the points for that call. Scores never go down. The first team to reach the target wins.
    /// </summary>
    public sealed class Match
    {
        /// <summary>A team this close to the target (1 or 2 points) is warned.</summary>
        public const int WarnWithin = 2;

        public RuleSet Rules { get; }
        public int[] GamePoints { get; } = new int[2];
        public int RoundsPlayed { get; private set; }
        public bool IsOver => WinnerTeam >= 0;
        public int WinnerTeam { get; private set; } = -1;

        public Match(RuleSet rules)
        {
            Rules = rules.Clone();
        }

        /// <summary>Game points a team still needs to win.</summary>
        public int PointsToWin(int team) => Math.Max(0, Rules.GameTo - GamePoints[team]);

        /// <summary>1 or 2 when the team is that many points from winning (13 and 14 of 15), otherwise 0.</summary>
        public int Warning(int team)
        {
            if (Rules.IsSingle) return 0; // a Single Round has no game points, so nobody is "close to winning"
            int left = PointsToWin(team);
            return !IsOver && left >= 1 && left <= WarnWithin ? left : 0;
        }

        /// <summary>Puts a match back where it was (a table opened again after its host phone stopped).</summary>
        public void Restore(int roundsPlayed, int team0, int team1)
        {
            RoundsPlayed = roundsPlayed;
            GamePoints[0] = team0;
            GamePoints[1] = team1;
        }

        public void Apply(RoundResult result)
        {
            if (IsOver) return;
            if (Rules.IsSingle)
            {
                // one deal decides it: the team that made its call, or the opponents of the team that missed. No game points are kept.
                RoundsPlayed++;
                WinnerTeam = result.ScoringTeam;
                return;
            }
            GamePoints[result.ScoringTeam] += result.GamePointsAwarded;
            RoundsPlayed++;
            for (int team = 0; team < 2; team++)
                if (GamePoints[team] >= Rules.GameTo) WinnerTeam = team;
        }
    }
}
