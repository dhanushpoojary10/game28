using Game28.Game;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>The Home button on the result sheet: not between the rounds of a match (it would end the match unasked).</summary>
    public class ResultSheetTests
    {
        [Test] public void BetweenRoundsOfAMatchThereIsNoHome() => Assert.IsFalse(ResultSheet.ShowsHome(single: false, matchOver: false));
        [Test] public void AFinishedMatchKeepsHome() => Assert.IsTrue(ResultSheet.ShowsHome(single: false, matchOver: true));
        [Test] public void ASingleRoundKeepsHome() => Assert.IsTrue(ResultSheet.ShowsHome(single: true, matchOver: false));
        [Test] public void ASingleRoundThatEndsTheGameKeepsHome() => Assert.IsTrue(ResultSheet.ShowsHome(single: true, matchOver: true));
    }
}
