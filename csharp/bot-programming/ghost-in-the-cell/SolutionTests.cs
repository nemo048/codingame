using System.Collections.Generic;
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

    [TestCase(1, 11)]
    [TestCase(9, 19)]
    [TestCase(10, 20)]
    [TestCase(11, 21)]
    [TestCase(18, 35)]
    public void LeavesTheMinimumGarrisonForAnAttackAfterABlast(int attackers, int reserve)
    {
        var factory = new Factory(0) { Current = new Garrison(1, 40), Blast = 2 };
        factory.Arrivals[3] = -attackers;

        Assert.That(factory.Available(), Is.EqualTo(40 - reserve));

        factory.Current = new Garrison(1, reserve);
        Assert.That(factory.Forecast(3).Owner, Is.EqualTo(1));

        factory.Current = new Garrison(1, reserve - 1);
        Assert.That(factory.Forecast(3).Owner, Is.EqualTo(-1));
    }

    [Test]
    public void UsesFriendlyArrivalsAfterTheExplosionBeforeReservingTroops()
    {
        var factory = new Factory(0) { Current = new Garrison(1, 20), Blast = 1 };
        factory.Arrivals[2] = 4;
        factory.Arrivals[3] = -4;

        Assert.That(factory.Available(), Is.EqualTo(20));
    }

    [Test]
    public void SavesBothBombsWhenTheStartingFactoryIsBelowMaximumProduction()
    {
        var strategy = new Campaign();
        var distances = new[,] { { 0, 3 }, { 3, 0 } };
        var first = BombingBoard(distances);
        first.Factories[1].Production = 2;

        Assert.That(strategy.Plan(first, 24), Does.Not.Contain("BOMB"));
        Assert.That(strategy.Plan(BombingBoard(distances), 24), Does.Contain("BOMB"));
        Assert.That(strategy.Plan(BombingBoard(distances), 24), Does.Contain("BOMB"));
    }

    [TestCase(2, "BOMB 0 1")]
    [TestCase(3, "BOMB 0 1;BOMB 0 2")]
    public void CanBombTwoDistinctTargetsWhileLeavingRoomForMoves(int limit, string expected)
    {
        var input = new StringReader("""
            0 FACTORY 1 0 2 0 0
            1 FACTORY -1 7 3 0 0
            2 FACTORY -1 5 2 0 0
            """);
        var first = BombingBoard(new[,] { { 0, 3 }, { 3, 0 } });
        first.Factories[1].Production = 2;
        var strategy = new Campaign();
        strategy.Plan(first, 24);
        var distances = new[,] { { 0, 4, 3 }, { 4, 0, 2 }, { 3, 2, 0 } };
        var board = Board.Read(distances, input, 3);

        Assert.That(strategy.Plan(board, limit), Is.EqualTo(expected));
    }

    [Test]
    public void TakesProductiveFactoryThenContestsTheCenterBeforeUpgrading()
    {
        var input = new StringReader("""
            0 FACTORY 0 0 0 0 0
            1 FACTORY 1 20 2 0 0
            2 FACTORY -1 20 2 0 0
            3 FACTORY 0 6 2 0 0
            """);
        var distances = new[,] { { 0, 1, 1, 5 }, { 1, 0, 4, 3 }, { 1, 4, 0, 7 }, { 5, 3, 7, 0 } };
        var board = Board.Read(distances, input, 4);

        var actions = new Campaign().Plan(board, 24);

        Assert.That(actions, Is.EqualTo("MOVE 1 3 7;MOVE 1 0 13"));
    }

    [TestCase(6, 6, "MOVE 1 3 1;MOVE 1 0 1;MOVE 1 0 4")]
    [TestCase(6, 7, "MOVE 1 3 7")]
    [TestCase(6, 19, "MOVE 1 3 19")]
    [TestCase(5, 19, "MOVE 1 3 1;MOVE 1 0 1")]
    public void RoutesLargeReservesThroughAnEmptyRelayOnlyWhenFaster(int distance, int units, string expected)
    {
        var input = new StringReader($"""
            0 FACTORY 0 0 0 0 0
            1 FACTORY 1 {units} 0 0 0
            2 FACTORY -1 {units} 0 0 0
            3 FACTORY 0 0 0 0 0
            """);
        var distances = new[,]
        {
            { 0, distance, distance, 1 },
            { distance, 0, 13, 3 },
            { distance, 13, 0, 9 },
            { 1, 3, 9, 0 }
        };
        var board = Board.Read(distances, input, 4);

        Assert.That(new Campaign().Plan(board, 24), Is.EqualTo(expected));
    }

    [Test]
    public void SecuresFreeCentralFactoryAndMovesReservesThroughIt()
    {
        var input = new StringReader("""
            0 FACTORY 1 17 3 0 0
            1 FACTORY 0 0 0 0 0
            2 FACTORY -1 17 3 0 0
            """);
        var distances = new[,] { { 0, 3, 10 }, { 3, 0, 3 }, { 10, 3, 0 } };
        var board = Board.Read(distances, input, 3);

        new Campaign().Plan(board, 24);

        Assert.That(board.Factories[1].Arrivals[4], Is.EqualTo(17));
        Assert.That(board.Factories[0].Current.Units, Is.Zero);
    }

    [Test]
    public void AvoidsRelayingIntoAnImminentExplosion()
    {
        var input = new StringReader("""
            0 FACTORY 1 17 3 0 0
            1 FACTORY 1 0 3 0 0
            2 FACTORY -1 17 3 0 0
            """);
        var distances = new[,] { { 0, 3, 10 }, { 3, 0, 3 }, { 10, 3, 0 } };
        var board = Board.Read(distances, input, 3);
        board.Factories[1].Blast = 4;

        new Campaign().Plan(board, 24);

        Assert.That(board.Factories[1].Arrivals[4], Is.Zero);
    }

    [Test]
    public void KeepsTheOpeningArmyWhenTheOnlyProductiveFactoriesAreTheBases()
    {
        var input = new StringReader("""
            0 FACTORY 1 19 1 0 0
            1 FACTORY -1 19 1 0 0
            """);
        var board = Board.Read(new[,] { { 0, 5 }, { 5, 0 } }, input, 2);

        Assert.That(new Campaign().Plan(board, 24), Does.Not.Contain("INC"));
    }

    [Test]
    public void TargetsAnEnemyCaptureBeforeItsFirstProductionTurn()
    {
        var input = new StringReader("""
            0 FACTORY 1 12 3 0 0
            1 FACTORY 0 4 3 0 0
            2 FACTORY -1 12 0 0 0
            3 TROOP -1 2 1 7 3
            """);
        var distances = new[,] { { 0, 2, 9 }, { 2, 0, 4 }, { 9, 4, 0 } };
        var strategy = new Campaign();
        strategy.Plan(BombingBoard(new[,] { { 0, 2 }, { 2, 0 } }), 24);
        var board = Board.Read(distances, input, 4);

        Assert.That(strategy.Plan(board, 24), Does.Contain("BOMB 0 1"));
    }

    [Test]
    public void SendsOnlyTheDeficitAfterProductionAndKnownArrivals()
    {
        var board = SupplyBoard();
        var target = board.Factories[1];
        target.Production = 1;
        target.Arrivals[1] = 4;
        var commands = new List<string>();

        board.SupportProduction(commands, 1);

        Assert.That(commands, Is.EqualTo(new[] { "MOVE 0 1 3" }));
        Assert.That(target.Forecast(3).Units, Is.EqualTo(10));
    }

    [TestCase(2, 3)]
    [TestCase(3, 2)]
    public void SplitsFundingAcrossFactoriesWithoutPayingTwice(int first, int second)
    {
        var input = new StringReader("""
            0 FACTORY 1 6 3 0 0
            1 FACTORY 1 0 0 0 0
            2 FACTORY 1 8 3 0 0
            """);
        var distances = new[,] { { 0, first, 4 }, { first, 0, second }, { 4, second, 0 } };
        var board = Board.Read(distances, input, 3);
        var commands = new List<string>();

        board.SupportProduction(commands, 24);

        Assert.That(commands, Is.EqualTo(new[] { "MOVE 0 1 6", "MOVE 2 1 4" }));
        Assert.That(board.Factories[1].Forecast(4).Units, Is.EqualTo(10));
    }

    [Test]
    public void WaitsForCaptureBeforeFundingAProductiveFactory()
    {
        var board = SupplyBoard();
        var target = board.Factories[1];
        target.Current = new Garrison(0, 3);
        target.Production = 1;
        target.Arrivals[2] = 4;
        var commands = new List<string>();

        board.SupportProduction(commands, 24);

        Assert.That(target.Forecast(3), Is.EqualTo(new Garrison(1, 2)));
        Assert.That(commands, Is.Empty);
    }

    [Test]
    public void AvoidsSendingUpgradeFundsIntoABlast()
    {
        var board = SupplyBoard();
        board.Factories[1].Blast = 4;
        var commands = new List<string>();

        board.SupportProduction(commands, 24);

        Assert.That(commands, Is.Empty);
    }

    [Test]
    public void KeepsTheReserveForAnIncomingAttack()
    {
        var board = SupplyBoard();
        board.Factories[0].Arrivals[1] = -21;
        var commands = new List<string>();

        board.SupportProduction(commands, 24);

        Assert.That(commands, Is.EqualTo(new[] { "MOVE 0 1 2" }));
        Assert.That(board.Factories[0].Forecast(1), Is.EqualTo(new Garrison(1, 0)));
    }

    [Test]
    public void AvoidsFundingAFactoryDueToBeLost()
    {
        var board = SupplyBoard();
        board.Factories[1].Arrivals[4] = -20;
        var commands = new List<string>();

        board.SupportProduction(commands, 24);

        Assert.That(commands, Is.Empty);
    }

    [Test]
    public void StopsFundingAndUpgradingAfterTurn188()
    {
        var strategy = new Campaign();

        for (var turn = 1; turn < 188; turn++)
        {
            strategy.Plan(SupplyBoard(), 24);
        }

        var investment = strategy.Plan(SupplyBoard(), 24);
        var endgame = SupplyBoard();
        endgame.Factories[1].Current = new Garrison(1, 10);

        Assert.That(investment, Is.EqualTo("MOVE 0 1 10"));
        Assert.That(strategy.Plan(endgame, 24), Is.EqualTo("WAIT"));
        Assert.That(strategy.Plan(SupplyBoard(), 24), Is.EqualTo("WAIT"));
    }

    [Test]
    public void SavesForAnUpgradeInsteadOfLaunchingALongAttack()
    {
        var input = new StringReader("""
            0 FACTORY 1 9 2 0 0
            1 FACTORY -1 0 1 0 0
            """);
        var board = Board.Read(new[,] { { 0, 3 }, { 3, 0 } }, input, 2);
        board.Factories[0].EnemyDistance = 3;

        Assert.That(board.ChooseOrders(1), Is.EqualTo("WAIT"));
        board.Investing = false;
        Assert.That(board.ChooseOrders(1), Is.EqualTo("MOVE 0 1 9"));
    }

    [TestCase(2, 1, "MOVE 0 1 10")]
    [TestCase(3, 1, "WAIT")]
    [TestCase(3, 3, "MOVE 0 1 11")]
    public void LimitsLongAttacksToTheNearestEnemy(int distance, int nearest, string expected)
    {
        var input = new StringReader("""
            0 FACTORY 1 20 3 0 0
            1 FACTORY -1 0 1 0 0
            """);
        var board = Board.Read(new[,] { { 0, distance }, { distance, 0 } }, input, 2);
        board.Factories[0].EnemyDistance = nearest;

        Assert.That(board.ChooseOrders(1), Is.EqualTo(expected));
    }

    [TestCase(1, "MOVE 0 1 3")]
    [TestCase(2, "WAIT")]
    [TestCase(3, "WAIT")]
    public void LimitsPartialAttacksToNearbyEnemies(int distance, string expected)
    {
        var input = new StringReader("""
            0 FACTORY 1 3 3 0 0
            1 FACTORY -1 30 1 0 0
            """);
        var board = Board.Read(new[,] { { 0, distance }, { distance, 0 } }, input, 2);
        board.Factories[0].EnemyDistance = distance;

        Assert.That(board.ChooseOrders(1), Is.EqualTo(expected));
    }

    [TestCase(1, 14)]
    [TestCase(2, 12)]
    [TestCase(3, 10)]
    public void KeepsExtraDefendersNearEnemies(int distance, int required)
    {
        var factory = new Factory(0) { EnemyDistance = distance };

        Assert.That(factory.UpgradeThreshold(), Is.EqualTo(required));
    }

    [TestCase(2, 0)]
    [TestCase(3, 10)]
    [TestCase(4, 10)]
    public void FundsUpgradesOnlyAtASafeDistance(int distance, int expected)
    {
        var board = SupplyBoard();
        var target = board.Factories[1];
        target.EnemyDistance = distance;

        board.SupportProduction(new List<string>(), 24);

        Assert.That(target.Arrivals[3], Is.EqualTo(expected));
    }

    [Test]
    public void RespectsRemainingOrdersAndInvestmentCutoff()
    {
        var board = SupplyBoard();
        var commands = new List<string>();

        board.SupportProduction(commands, 0);
        board.Investing = false;
        board.SupportProduction(commands, 24);

        Assert.That(commands, Is.Empty);
        Assert.That(board.Factories[0].Current.Units, Is.EqualTo(20));
    }

    private static Board SupplyBoard()
    {
        var input = new StringReader("""
            0 FACTORY 1 20 3 0 0
            1 FACTORY 1 0 0 0 0
            """);

        return Board.Read(new[,] { { 0, 2 }, { 2, 0 } }, input, 2);
    }
}
