using System.IO;
using NUnit.Framework;

[TestFixture]
public class SolutionTests
{
    private static TestCaseData[] Battles()
    {
        return new[]
        {
            new TestCaseData(0, 5, new Garrison(1, 2)),
            new TestCaseData(0, -3, new Garrison(0, 0)),
            new TestCaseData(1, -5, new Garrison(1, 0)),
            new TestCaseData(-1, 6, new Garrison(1, 1))
        };
    }

    [TestCaseSource(nameof(Battles))]
    public void BattlesRespectProductionAndTies(int owner, int arrivals, Garrison expected)
    {
        var state = new Garrison(owner, 3);

        Assert.That(state.Advance(2, arrivals), Is.EqualTo(expected));
    }

    [Test]
    public void PrefersExpandingOverAnUnwinnableAttack()
    {
        var input = new StringReader("""
            3
            3
            0 1 1
            0 2 6
            1 2 6
            3
            0 FACTORY 1 25 2 0 0
            1 FACTORY -1 25 2 0 0
            2 FACTORY 0 9 2 0 0
            """);
        var output = new StringWriter();

        Player.Play(input, output, 1);

        Assert.That(output.ToString().Trim(), Is.EqualTo("MOVE 0 2 10"));
    }

    [Test]
    public void ReservesEnoughToHoldTheFactory()
    {
        var factory = new Factory(0) { Current = new Garrison(1, 10), Production = 2 };
        factory.Arrivals[2] = -12;

        Assert.That(factory.Available(), Is.EqualTo(2));
    }

    [Test]
    public void CapturesOnceAndSkipsTheTargetWhenReinforcementsAreOnTheWay()
    {
        var input = new StringReader("""
            2
            1
            0 1 4
            2
            0 FACTORY 1 15 2 0 0
            1 FACTORY 0 11 3 0 0
            4
            0 FACTORY 1 5 2 0 0
            1 FACTORY 0 11 3 0 0
            2 TROOP 1 0 1 14 4
            3 TROOP -1 0 1 2 4
            """);
        var output = new StringWriter();

        Player.Play(input, output, 1);

        Assert.That(output.ToString().Trim(), Is.EqualTo("MOVE 0 1 12\nWAIT"));
    }

    [Test]
    public void CountsBothDefendersAndSimultaneousEnemyArrivals()
    {
        var factory = new Factory(0) { Current = new Garrison(0, 6), Production = 3 };
        factory.Arrivals[4] = -9;

        Assert.That(factory.RequiredAt(4), Is.EqualTo(16));
    }

    [Test]
    public void SplitsTroopsWithoutSpendingTwice()
    {
        var input = new StringReader("""
            0 FACTORY 1 11 2 0 0
            1 FACTORY 0 4 3 0 0
            2 FACTORY 0 5 1 0 0
            """);
        var distances = new[,] { { 0, 2, 4 }, { 2, 0, 3 }, { 4, 3, 0 } };
        var board = Board.Read(distances, input, 3);

        Assert.That(board.ChooseOrders(10), Is.EqualTo("MOVE 0 1 5;MOVE 0 2 6"));
    }

    [Test]
    public void WaitsWhenNoProductiveExpansionIsPossible()
    {
        var input = new StringReader("""
            0 FACTORY 1 25 2 0 0
            1 FACTORY -1 25 2 0 0
            2 FACTORY 0 0 0 0 0
            """);
        var distances = new[,] { { 0, 14, 4 }, { 14, 0, 3 }, { 4, 3, 0 } };
        var board = Board.Read(distances, input, 3);

        Assert.That(board.ChooseOrders(1), Is.EqualTo("WAIT"));
    }

    [Test]
    public void ReinforcesBeforeTheEnemyArrives()
    {
        var input = new StringReader("""
            0 FACTORY 1 7 2 0 0
            1 FACTORY 1 2 1 0 0
            2 TROOP -1 2 1 10 5
            """);
        var board = Board.Read(new[,] { { 0, 1 }, { 1, 0 } }, input, 3);

        Assert.That(board.ChooseOrders(1), Is.EqualTo("MOVE 0 1 3"));
    }

    [Test]
    public void HandlesMaximumTravelTime()
    {
        var factory = new Factory(1) { Current = new Garrison(-1, 5), Production = 3 };

        Assert.That(factory.RequiredAt(21), Is.EqualTo(69));
    }

    [Test]
    public void HandlesAllFactoriesAndTheLongestLinks()
    {
        var distances = new int[15, 15];
        var input = new StringWriter();
        input.WriteLine("0 FACTORY 1 50 2 0 0");

        for (var id = 1; id < 15; id++)
        {
            distances[0, id] = 20;
            distances[id, 0] = 20;
            input.WriteLine($"{id} FACTORY 0 1 3 0 0");
        }

        var board = Board.Read(distances, new StringReader(input.ToString()), 15);
        var orders = board.ChooseOrders(20).Split(';');

        Assert.That(orders, Has.Length.EqualTo(14));
        Assert.That(orders, Is.Unique);
    }

    [Test]
    public void RespectsTheOrderLimit()
    {
        var input = new StringReader("""
            0 FACTORY 1 25 2 0 0
            1 FACTORY 0 1 3 0 0
            2 FACTORY 0 1 3 0 0
            """);
        var distances = new[,] { { 0, 3, 5 }, { 3, 0, 2 }, { 5, 2, 0 } };
        var board = Board.Read(distances, input, 3);

        Assert.That(board.ChooseOrders(1), Is.EqualTo("MOVE 0 1 2"));
    }

    [Test]
    public void DoesNotTreatOtherEntitiesAsFactories()
    {
        var input = new StringReader("""
            0 FACTORY 1 11 2 0 0
            1 FACTORY 0 4 3 0 0
            42 BOMB -1 1 -1 -1 0
            """);
        var board = Board.Read(new[,] { { 0, 3 }, { 3, 0 } }, input, 3);

        Assert.That(board.ChooseOrders(24), Is.EqualTo("MOVE 0 1 5"));
    }

    [TestCase(33, 17)]
    [TestCase(13, 3)]
    [TestCase(5, 0)]
    public void ExplosionKeepsTheOwnerAndClampsTheLoss(int units, int survivors)
    {
        var garrison = new Garrison(1, units);

        Assert.That(garrison.AfterExplosion(), Is.EqualTo(new Garrison(1, survivors)));
    }

    [Test]
    public void BlastFollowsBattleAndStopsFiveProductionTurns()
    {
        var factory = new Factory(1) { Current = new Garrison(-1, 3), Production = 2, Blast = 1 };
        factory.Arrivals[1] = 18;

        Assert.That(factory.Forecast(1), Is.EqualTo(new Garrison(1, 3)));
        Assert.That(factory.Forecast(6), Is.EqualTo(new Garrison(1, 3)));
        Assert.That(factory.Forecast(7), Is.EqualTo(new Garrison(1, 5)));
    }

    [Test]
    public void CountsOnlyActiveTurnsForDefence()
    {
        var factory = new Factory(1) { Current = new Garrison(1, 10), Production = 3, Disabled = 3 };
        factory.Arrivals[4] = -12;

        Assert.That(factory.Available(), Is.EqualTo(1));
        Assert.That(factory.Forecast(4).Units, Is.EqualTo(1));
    }

    [Test]
    public void UsesAtMostTwoBombsAcrossTurnsAndNeverAttacksOnLaunchRoute()
    {
        var strategy = new Campaign();
        var distances = new[,] { { 0, 3 }, { 3, 0 } };
        var first = strategy.Plan(BombingBoard(distances), 24);
        var second = strategy.Plan(BombingBoard(distances), 24);
        var third = strategy.Plan(BombingBoard(distances), 24);

        Assert.That(first, Is.EqualTo("BOMB 0 1"));
        Assert.That(second, Is.EqualTo("BOMB 0 1"));
        Assert.That(third, Does.Not.Contain("BOMB"));
    }

    private static Board BombingBoard(int[,] distances)
    {
        var input = new StringReader("""
            0 FACTORY 1 25 3 0 0
            1 FACTORY -1 12 3 0 0
            """);

        return Board.Read(distances, input, 2);
    }

    [Test]
    public void AvoidsSendingABombTwiceToTheSameFactoryInFlight()
    {
        var input = new StringReader("""
            0 FACTORY 1 12 3 0 0
            1 FACTORY -1 30 3 0 0
            2 BOMB 1 0 1 3 0
            """);
        var board = Board.Read(new[,] { { 0, 4 }, { 4, 0 } }, input, 3);

        Assert.That(new Campaign().Plan(board, 24), Does.Not.Contain("BOMB"));
    }

    [TestCase(2, 10, "INC 0")]
    [TestCase(3, 10, "WAIT")]
    [TestCase(1, 9, "WAIT")]
    public void EnforcesProductionCostAndCap(int production, int stock, string expected)
    {
        var input = new StringReader($"0 FACTORY 1 {stock} {production} 0 0");
        var board = Board.Read(new int[1, 1], input, 1);

        Assert.That(new Campaign().Plan(board, 24), Is.EqualTo(expected));
    }
}
