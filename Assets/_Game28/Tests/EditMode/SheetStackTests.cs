using Game28.Game;
using NUnit.Framework;

namespace Game28.Tests
{
    /// <summary>One dialog at a time: what may open over what.</summary>
    public class SheetStackTests
    {
        [Test] public void ATableDialogClosesTheMenuThePlayerOpened() => Assert.IsTrue(Sheet.MustClose(Sheet.RankPlayer, Sheet.RankTable));
        [Test] public void TheTableGoneDialogClosesEverythingBelowIt()
        {
            Assert.IsTrue(Sheet.MustClose(Sheet.RankPlayer, Sheet.RankTableGone));
            Assert.IsTrue(Sheet.MustClose(Sheet.RankTable, Sheet.RankTableGone));
        }
        [Test] public void DialogsOfTheSameRankAreLeftAlone()
        {
            Assert.IsFalse(Sheet.MustClose(Sheet.RankPlayer, Sheet.RankPlayer));   // a lobby step opens house rules over itself on purpose
            Assert.IsFalse(Sheet.MustClose(Sheet.RankTable, Sheet.RankTable));
        }
        [Test] public void APlayerDialogNeverClosesATableDialog() => Assert.IsFalse(Sheet.MustClose(Sheet.RankTable, Sheet.RankPlayer));
        [Test] public void NothingAtTheTableOpensOverTheTableGoneDialog()
        {
            Assert.IsFalse(Sheet.MayOpen(Sheet.RankTable, new[] { Sheet.RankTableGone }));
            Assert.IsTrue(Sheet.MayOpen(Sheet.RankTable, new[] { Sheet.RankPlayer }));
            Assert.IsTrue(Sheet.MayOpen(Sheet.RankTable, new int[0]));
        }
        [Test] public void ThePlayersOwnDialogsAreNotHeldBackHere() => Assert.IsTrue(Sheet.MayOpen(Sheet.RankPlayer, new[] { Sheet.RankTable, Sheet.RankTableGone }));
    }
}
