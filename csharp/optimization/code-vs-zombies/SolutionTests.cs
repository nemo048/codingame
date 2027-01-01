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

    [TestCase(250)]
    [TestCase(500)]
    [TestCase(750)]
    public void FindsTheSingleReachableCenterOfTwoTangentDisks(int shift)
    {
        var ash = new Point(8000, 4500);
        var center = ash.Offset(shift, 0);
        var top = center.Offset(0, -2000);
        var bottom = center.Offset(0, 2000);
        var turn = new Turn(ash, [top, bottom], [top, bottom]);
        var state = new Simulation();
        state.Reset(turn);

        Assert.That(new ShotFinder().Find(state), Is.EqualTo(center));
        Assert.That(new Planner().Decide(turn, new Stopwatch()), Is.EqualTo(center));
        Assert.That(state.Score, Is.Zero);
    }

    [Test]
    public void KeepsTheShotOnTheMapAndWithinReach()
    {
        var state = new Simulation();
        var ash = new Point(0, 0);
        var target = new Point(3000, 0);
        state.Reset(new Turn(ash, [ash], [target, target, new Point(3001, 0)]));

        Assert.That(new ShotFinder().Find(state), Is.EqualTo(new Point(1000, 0)));
    }

    [Test]
    public void RescuesBothRowsWithAnExactPartialStep()
    {
        var ash = new Point(8000, 4500);

        for (var shift = 250; shift <= 750; shift += 25)
        {
            var center = ash.Offset(shift, 0);
            Point[] row =
            [
                center.Offset(0, -2000), center.Offset(-10, -1999), center.Offset(10, -1999), center.Offset(20, -1999),
                center.Offset(0, 2000), center.Offset(-10, 1999), center.Offset(10, 1999), center.Offset(20, 1999)
            ];
            var turn = new Turn(ash, row, row);
            var state = new Simulation();
            state.Reset(turn);
            state.Play(new Planner().Decide(turn, new Stopwatch()));

            Assert.That(state.Score, Is.EqualTo(55680));
            Assert.That(state.Alive, Is.EqualTo(8));
        }
    }

    [Test]
    public void LuresZombiesOffAResidentWithoutShootingTooSoon()
    {
        var ash = new Point(1000, 1000);
        var zombie = new Point(3800, 1000);
        var resident = new Point(6000, 1000);
        var world = new Simulation();
        world.Reset(new Turn(ash, [resident], [zombie, zombie]));
        var lure = new Lure();
        lure.Prepare(world);

        Assert.That(lure.Followers(ash), Is.Zero);
        Assert.That(lure.Followers(lure.Target), Is.EqualTo(2));
        Assert.That(lure.Followers(new Point(1800, 1000)), Is.Zero);
        world.Play(lure.Target);

        Assert.That(world.Remaining, Is.EqualTo(2));
        Assert.That(world.NearestZombie(), Is.EqualTo(new Point(3400, 1000)));
    }

    [Test]
    public void ClearsFollowersAndIgnoresUnreachableLures()
    {
        var ash = new Point(1000, 1000);
        var world = new Simulation();
        var lure = new Lure();
        world.Reset(new Turn(ash, [new Point(9000, 1000)], [new Point(4000, 1000)]));
        lure.Prepare(world);
        Assert.That(lure.Followers(ash), Is.EqualTo(1));
        world.Reset(new Turn(ash, [new Point(4500, 1000)], [new Point(4000, 1000)]));
        lure.Prepare(world);
        Assert.That(lure.Followers(ash), Is.Zero);
        Assert.That(lure.Target, Is.EqualTo(ash));
    }

    [Test]
    public void SeparatesNearbyRoutesWithDifferentPursuitOrSurvival()
    {
        var world = new Simulation();
        var ash = new Point(8000, 4000);
        world.Reset(new Turn(ash, [ash, ash], new Point[8]));
        var chase = Behavior.Describe(world, 4);

        Assert.That(Behavior.Describe(world, 5), Is.EqualTo(chase));
        Assert.That(Behavior.Describe(world, 0), Is.Not.EqualTo(chase));
        world.Reset(new Turn(ash.Offset(10, 0), [ash], new Point[8]));
        Assert.That(Behavior.Describe(world, 4), Is.Not.EqualTo(chase));
    }

    [Test]
    public void ReplaysOnlyPendingCommandsWithNoStaleSnapshot()
    {
        var old = new Route();
        var next = new Route { Prefix = 8 };
        old.Start(new Point(2000, 0), 3);
        old.Targets[0] = new Point(1000, 0);
        next.Copy(old, 1);
        old.Targets[1] = default;

        Assert.That(next.Length, Is.EqualTo(2));
        Assert.That(next.Targets[0], Is.EqualTo(new Point(2000, 0)));
        Assert.That(next.Prefix, Is.Zero);
        old.Length = 1;
        next.Copy(old, 1);
        Assert.That(next.Length, Is.Zero);
    }

    [Test]
    public void RechecksTheWholePopulationAfterAnUnexpectedChange()
    {
        var planner = new Planner();
        var ash = new Point(8000, 4500);
        var resident = new Point(1000, 4500);
        var incoming = new Point(3000, 4500);
        planner.Decide(new Turn(ash, [resident], [incoming, incoming, ash]), new Stopwatch());
        var next = new Point(11000, 4500);
        var turn = new Turn(ash, [next], [next]);
        var world = new Simulation();
        world.Reset(turn);
        world.Play(planner.Decide(turn, new Stopwatch()));

        Assert.That(world.Remaining, Is.Zero);
        Assert.That(world.Alive, Is.EqualTo(1));
    }

    [Test]
    public void TriesBothOrdersAndSkipsDuplicateThreats()
    {
        var ash = new Point(8000, 4500);
        var left = ash.Offset(-4000, 0);
        var right = ash.Offset(4000, 0);
        var turn = new Turn(ash, [ash], [left, right, left]);
        var orders = new Interceptions();
        var route = new Route { Prefix = 4 };
        orders.Prepare(turn);
        Assert.That(orders.Count, Is.EqualTo(2));

        orders.Plan(route, ash, 0);
        Assert.That(route.Prefix, Is.Zero);
        Assert.That(route.Targets[0], Is.EqualTo(left.Offset(400, 0)));
        Assert.That(route.Targets[route.Length - 1].X, Is.GreaterThan(ash.X));
        orders.Plan(route, ash, 1);
        Assert.That(route.Targets[0], Is.EqualTo(right.Offset(-400, 0)));
        Assert.That(route.Targets[route.Length - 1].X, Is.LessThan(ash.X));
    }

    [Test]
    public void KeepsTheSixClosestThreatsAndResetsBetweenTurns()
    {
        var ash = new Point(0, 0);
        var near = new Point(100, 0);
        var incoming = new Point[99];

        for (var i = 0; i < incoming.Length; i++)
        {
            incoming[i] = near.Offset(98 - i, 0);
        }

        var orders = new Interceptions();
        var route = new Route();
        orders.Prepare(new Turn(ash, [ash], incoming));
        Assert.That(orders.Count, Is.EqualTo(6));
        orders.Plan(route, ash, 0);
        Assert.That(route.Targets[0], Is.EqualTo(near));
        orders.Prepare(new Turn(ash, [ash], [near]));
        Assert.That(orders.Count, Is.EqualTo(1));
    }

    [Test]
    public void HerdingSearchFindsAnInteriorShotOnTheFirstTurn()
    {
        var ash = new Point(8000, 4000);
        var center = ash.Offset(425, 125);
        var left = center.Offset(-2000, 0);
        var right = center.Offset(2000, 0);
        var turn = new Turn(ash, [left, right], [left, left, left, left, right, right, right, right]);
        var wave = new Formation { Herding = true };

        wave.Search(turn, new Stopwatch());

        Assert.That(wave.Best.Length, Is.EqualTo(1));
        Assert.That(wave.Best.Targets[0], Is.EqualTo(center));
        Assert.That(Replay(turn, wave.Best).Score, Is.EqualTo(3480));
    }

    [Test]
    public void IsolatesRandomChoicesFromThePreviousSearchLength()
    {
        var first = new Planner();
        var second = new Planner();
        var timer = new Stopwatch();
        var ash = new Point(8000, 4500);
        var immediate = new Turn(ash, [ash], [ash]);
        var scattered = new Turn(ash, [new Point(600, 5800), new Point(9400, 1100)],
            [new Point(1550, 1800), new Point(13500, 2600), new Point(7200, 7500)]);

        first.Decide(scattered, timer);
        second.Decide(immediate, timer);
        first.Decide(immediate, timer);
        second.Decide(immediate, timer);

        Assert.That(first.Decide(scattered, timer), Is.EqualTo(second.Decide(scattered, timer)));
    }

    [TestCase(8)]
    [TestCase(23)]
    [TestCase(24)]
    [TestCase(30)]
    public void ReconfiguresTheBeamAfterHerding(int count)
    {
        var ash = new Point(8000, 4500);
        var zombies = new Point[count];

        for (var i = 0; i < count; i++)
        {
            zombies[i] = new Point(2000 + i % 6 * 2100, 1000 + i / 6 * 1500);
        }

        var turn = new Turn(ash, [new Point(500, 3000), new Point(14000, 6500)], zombies);
        var timer = new Stopwatch();
        var fresh = new Formation();
        var reused = new Formation { Herding = true };
        reused.Search(turn, timer);
        reused.Herding = false;
        reused.Search(turn, timer);
        fresh.Search(turn, timer);

        Assert.That(fresh.Best.Merit, Is.Positive);
        Assert.That(reused.Best.Merit, Is.EqualTo(fresh.Best.Merit));
        Assert.That(reused.Best.Length, Is.EqualTo(fresh.Best.Length));
        var length = fresh.Best.Length;
        Assert.That(reused.Best.Targets[..length], Is.EqualTo(fresh.Best.Targets[..length]));
    }
}
