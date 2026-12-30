using System;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;

[TestFixture]
public class SolutionTests
{
    [TestCase(0, 500, 282)]
    [TestCase(500, 0, 217)]
    [TestCase(1, 1, 1)]
    public void RoundsFinalCoordinatesDown(int start, int end, int expected)
    {
        var result = new Point(start, start).Towards(new Point(end, end), 400);

        Assert.That(result, Is.EqualTo(new Point(expected, expected)));
    }

    [Test]
    public void StopsExactlyAtTheDestination()
    {
        var target = new Point(0, 100);

        Assert.That(new Point(400, 100).Towards(target, 400), Is.EqualTo(target));
    }

    [Test]
    public void ClampsBothMapEdges()
    {
        Assert.That(new Point(120, 10).Offset(-200, -20), Is.EqualTo(new Point(0, 0)));
        Assert.That(new Point(15000, 8999).Offset(1500, 10), Is.EqualTo(new Point(15999, 8999)));
    }

    [Test]
    public void ReadsPredictedCoordinatesAndIgnoresEntityIds()
    {
        var input = new StringReader("1\n41 3000 0\n1\n78 3400 0 3000 0\n");
        var turn = Turn.Read("0 0", input);

        Assert.That(turn.Humans[0], Is.EqualTo(new Point(3000, 0)));
        Assert.That(turn.Incoming[0], Is.EqualTo(new Point(3000, 0)));
    }

    [Test]
    public void ShootsAtTheEdgeOfRangeBeforeTheZombieCanEat()
    {
        var target = new Point(3000, 0);
        var state = new Simulation();
        state.Reset(new Turn(new Point(0, 0), [target], [target]));

        state.Play(target);

        Assert.That(state.Ash, Is.EqualTo(new Point(1000, 0)));
        Assert.That(state.Alive, Is.EqualTo(1));
        Assert.That(state.Remaining, Is.Zero);
        Assert.That(state.Score, Is.EqualTo(10));
    }

    [Test]
    public void LosingTheLastHumanCancelsPoints()
    {
        var human = new Point(3001, 0);
        var state = new Simulation();
        state.Reset(new Turn(new Point(0, 0), [human], [human, new Point(5, 0)]));

        state.Play(human);

        Assert.That(state.Alive, Is.Zero);
        Assert.That(state.Score, Is.Zero);
        Assert.That(state.Finished, Is.True);
    }

    [TestCase(1, 40)]
    [TestCase(2, 120)]
    [TestCase(3, 240)]
    [TestCase(4, 440)]
    [TestCase(5, 760)]
    public void ScoresOverlappingZombiesWithFibonacciBonuses(int count, int expected)
    {
        var state = new Simulation();
        state.Reset(new Turn(new Point(0, 0), [new Point(0, 1), new Point(0, 2)], new Point[count]));

        state.Play(state.Ash);

        Assert.That(state.Score, Is.EqualTo(expected));
        Assert.That(state.Maximum, Is.EqualTo(expected));
        Assert.That(state.Remaining, Is.Zero);
    }

    [Test]
    public void ScoresBeforeCasualtiesAndResetsTheCombo()
    {
        var origin = new Point(0, 0);
        var victim = new Point(3200, 0);
        var state = new Simulation();
        state.Reset(new Turn(origin, [origin, victim], [origin, victim]));

        state.Play(origin);
        Assert.That(state.Score, Is.EqualTo(40));
        Assert.That(state.Alive, Is.EqualTo(1));
        Assert.That(state.NearestZombie(), Is.EqualTo(new Point(2800, 0)));

        state.Play(victim);
        Assert.That(state.Score, Is.EqualTo(50));
    }

    [Test]
    public void ZombiesCanSwitchToAsh()
    {
        var state = new Simulation();
        state.Reset(new Turn(new Point(0, 0), [new Point(9000, 0)], [new Point(3500, 0)]));

        state.Play(new Point(1000, 0));

        Assert.That(state.NearestZombie(), Is.EqualTo(new Point(3100, 0)));
    }

    [Test]
    public void HandlesMaximumCountsWithoutIntegerOverflow()
    {
        var state = new Simulation();
        state.Reset(new Turn(new Point(0, 0), new Point[99], new Point[99]));
        var maximum = state.Maximum;

        state.Play(state.Ash);

        Assert.That(double.IsFinite(maximum), Is.True);
        Assert.That(maximum, Is.GreaterThan(long.MaxValue));
        Assert.That(state.Score, Is.EqualTo(maximum));
    }

    [Test]
    public void RestoresAnIndependentSnapshotBeforeTheFinalRescue()
    {
        var world = new Simulation();
        var ash = new Point(0, 0);
        var human = new Point(3000, 0);
        world.Reset(new Turn(ash, [human], [ash, new Point(3400, 0)]));
        world.Play(ash);
        var saved = new Simulation();
        saved.Restore(world);

        world.Play(ash);
        Assert.That(world.Score, Is.Zero);

        world.Restore(saved);
        world.Play(human);
        Assert.That(world.Alive, Is.EqualTo(1));
        Assert.That(world.Score, Is.EqualTo(20));
        Assert.That(saved.Score, Is.EqualTo(10));
        Assert.That(saved.Alive, Is.EqualTo(1));
    }

    [Test]
    public void ContinuesFromAnUnchangedPrefix()
    {
        var source = new Route();
        var child = new Route { Prefix = 4 };
        var world = new Simulation();
        var human = new Point(14000, 0);
        world.Reset(new Turn(new Point(0, 0), [human], [new Point(12000, 0)]));

        for (var i = 0; i <= 4; i++)
        {
            source.Record(world, i);
            world.Play(human);
        }

        child.Resume(world, source);

        Assert.That(world.Ash, Is.EqualTo(new Point(4000, 0)));
        Assert.That(world.NearestZombie(), Is.EqualTo(new Point(13600, 0)));
        Assert.That(child.Positions[3], Is.EqualTo(new Point(3000, 0)));
    }

    [Test]
    public void NearMissGuidesSearchWithoutAddingPoints()
    {
        var ash = new Point(0, 0);
        var world = new Simulation();
        world.Reset(new Turn(ash, [ash], [ash, ash, ash, new Point(2001, 0)]));

        world.Play(ash);

        Assert.That(world.Remaining, Is.EqualTo(1));
        Assert.That(world.Score, Is.EqualTo(60));
        Assert.That(world.Potential, Is.GreaterThan(world.Score));
        world.Reset(new Turn(ash, [ash], [ash]));
        Assert.That(world.Potential, Is.Zero);
    }

    [Test]
    public void PrefersMoreSurvivorsThenShorterPathsForEqualScores()
    {
        var best = new Route { Score = 50, Saved = 2, Length = 6 };
        var other = new Route { Score = 50, Saved = 1, Length = 5 };

        Assert.That(best.BetterThan(other), Is.True);
        other.Saved++;
        Assert.That(other.BetterThan(best), Is.True);
        best.Score++;
        Assert.That(best.BetterThan(other), Is.True);
    }

    [Test]
    public void CanWaitForAWholeWaveToEnterRange()
    {
        var ash = new Point(8000, 4500);
        var left = new Point(5500, 4500);
        var right = new Point(10500, 4500);
        var turn = new Turn(ash, [ash], [left, left, left, left, right, right, right, right]);
        var formation = new Formation();

        formation.Search(turn, new Stopwatch());
        var world = Replay(turn, formation.Best);

        Assert.That(world.Remaining, Is.Zero);
        Assert.That(world.Alive, Is.EqualTo(1));
        Assert.That(world.Score, Is.EqualTo(870));
        Assert.That(world.Score, Is.EqualTo(formation.Best.Merit));
    }

    private static Simulation Replay(Turn turn, BranchPlan path)
    {
        var world = new Simulation();
        world.Reset(turn);

        for (var i = 0; i < path.Length; i++)
        {
            world.Play(path.Targets[i]);
        }

        return world;
    }

    [Test]
    public void DiscardsThePreviousPathWhenThereIsNoRescue()
    {
        var ash = new Point(0, 0);
        var victim = new Point(4000, 0);
        var formation = new Formation();
        var timer = new Stopwatch();
        formation.Search(new Turn(ash, [ash], [ash]), timer);
        Assert.That(formation.Best.Length, Is.EqualTo(1));

        formation.Search(new Turn(ash, [victim], [victim]), timer);

        Assert.That(formation.Best.Length, Is.Zero);
        Assert.That(formation.Best.Merit, Is.Zero);
    }

    [Test]
    public void PrefersADenserGroupWhenSurvivorCountsMatch()
    {
        var world = new Simulation();
        var ash = new Point(0, 0);
        world.Reset(new Turn(ash, [ash], [new Point(9000, 0)]));
        var distant = world.FormationValue();

        world.Reset(new Turn(ash, [ash], [new Point(3000, 0)]));

        Assert.That(world.FormationValue(), Is.GreaterThan(distant));
    }

    [Test]
    public void PrefersACompactWaveAtTheSameDistance()
    {
        var world = new Simulation();
        var ash = new Point(5000, 4000);
        var left = new Point(2000, 4000);
        var right = new Point(8000, 4000);
        world.Reset(new Turn(ash, [ash], [left, right]));
        var separated = world.FormationValue();

        world.Reset(new Turn(ash, [ash], [left, left]));

        Assert.That(world.FormationValue(), Is.GreaterThan(separated));
    }

    [Test]
    public void SplitTurnMatchesNormalSimulationAfterAHumanDies()
    {
        var origin = new Point(100, 50);
        var victim = new Point(3300, 50);
        var other = new Point(5000, 50);
        var turn = new Turn(origin, [origin, victim], [origin, victim, other]);
        var full = new Simulation();
        var split = new Simulation();
        full.Reset(turn);
        split.Reset(turn);

        full.Play(origin);
        split.Resolve(origin);
        Assert.That(split.NearestZombie(), Is.EqualTo(victim));
        split.MoveZombies();

        Assert.That(split.NearestZombie(), Is.EqualTo(full.NearestZombie()));
        Assert.That(split.Alive, Is.EqualTo(full.Alive));
        Assert.That(split.Score, Is.EqualTo(full.Score));
    }

    [Test]
    public void AimingCountsTheBoundaryWithoutMovingOrScoring()
    {
        var world = new Simulation();
        var ash = new Point(0, 0);
        var target = new Point(1000, 0);
        world.Reset(new Turn(ash, [ash], [new Point(3000, 0), new Point(3001, 0)]));

        Assert.That(world.Volley(target, 2000), Is.EqualTo(10));
        Assert.That(world.Volley(ash, 3002), Is.EqualTo(30));
        Assert.That(world.Score, Is.Zero);
        Assert.That(world.Remaining, Is.EqualTo(2));
        Assert.That(world.Ash, Is.EqualTo(ash));
    }

    [Test]
    public void ReturnsNoStaleTargetWhenTheSearchBudgetExpires()
    {
        var ash = new Point(8000, 4500);
        var turn = new Turn(ash, [ash], [ash]);
        var formation = new Formation();
        var timer = new Stopwatch();
        formation.Search(turn, timer);

        formation.Search(turn, timer, 0);

        Assert.That(formation.Best.Length, Is.Zero);
        Assert.That(formation.Best.Merit, Is.Zero);
    }

    [Test]
    public void RecomputesBestVolleyWhenReplacingTheEndOfAPath()
    {
        var world = new Simulation();
        var source = new Route();
        var child = new Route { Prefix = 4 };
        source.Record(world, 4);
        source.RecordReward(0, 10);
        source.RecordReward(2, 80);
        source.RecordReward(4, 200);

        child.Resume(world, source);
        child.RecordReward(4, 30);

        Assert.That(source.Peak, Is.EqualTo(4));
        Assert.That(child.Peak, Is.EqualTo(2));
        child.RecordReward(0, 10);
        Assert.That(child.Peak, Is.Zero);
    }

    [Test]
    public void RefinesFromTheReachablePositionInsteadOfTheDistantTarget()
    {
        var route = new Route();
        route.Start(new Point(12000, 0), 2);
        route.Positions[1] = new Point(1000, 0);

        Assert.That(route.Destination(1), Is.EqualTo(new Point(2000, 0)));
    }

    [Test]
    public void ReadsUntilEndOfInputAndOutputsOneTargetPerTurn()
    {
        var data = "0 0\n1\n8 3000 0\n1\n4 3400 0 3000 0\n";
        var output = new StringWriter();

        Player.Play(new StringReader(data + data), output);

        Assert.That(output.ToString().ReplaceLineEndings("\n"), Is.EqualTo("3000 0\n3000 0\n"));
    }
}
