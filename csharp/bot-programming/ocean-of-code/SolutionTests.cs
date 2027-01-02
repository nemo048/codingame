using System.Collections.Generic;
using System;
using System.Linq;
using NUnit.Framework;

[TestFixture]
public sealed class SolutionTests
{
    private static Ocean Sea(params int[] cells)
    {
        var grid = new string('x', Ocean.Size).ToCharArray();

        foreach (var cell in cells)
        {
            grid[cell] = '.';
        }

        return new Ocean(new string(grid));
    }

    [TestCase(0, 1)]
    [TestCase(4, 1)]
    [TestCase(5, 2)]
    [TestCase(75, 4)]
    [TestCase(112, 5)]
    [TestCase(224, 9)]
    public void IdentifiesSector(int cell, int expected)
    {
        Assert.That(Ocean.Sector(cell), Is.EqualTo(expected));
    }

    [TestCase(16, 16, 2)]
    [TestCase(16, 0, 1)]
    [TestCase(16, 17, 1)]
    [TestCase(15, 14, 0)]
    [TestCase(0, -1, 0)]
    public void ComputesExplosionDamage(int cell, int center, int damage)
    {
        Assert.That(Ocean.Damage(cell, center), Is.EqualTo(damage));
    }

    [Test]
    public void TorpedoCanTurnButCannotCrossLand()
    {
        var sea = Sea(0, 15, 16, 17, 2, 3, 14);

        Assert.That(sea.Distance[0][2], Is.EqualTo(4));
        Assert.That(sea.Targets[0], Does.Contain(2));
        Assert.That(sea.Targets[0], Does.Not.Contain(3));
        Assert.That(sea.Distance[14][15], Is.EqualTo(Ocean.Size));
    }

    [Test]
    public void EliminatesRoutesBlockedByIslands()
    {
        var radar = new Radar(Sea(0, 1, 2, 3, 16, 18));
        radar.Observe("MOVE E", 0, -1);
        radar.Observe("MOVE S", 0, -1);

        Assert.That(radar.Tracks.Select(t => t.Cell), Is.EquivalentTo(new[] { 16, 18 }));
    }

    [Test]
    public void ComparesDamageBeforeEnemyMoves()
    {
        var radar = new Radar(Sea(0, 1, 2, 3));
        radar.Observe("MOVE E", 2, 1);

        Assert.That(radar.Tracks.Single().Cell, Is.EqualTo(2));
    }

    [Test]
    public void CombinesOwnShotWithEnemySplash()
    {
        var radar = new Radar(Sea(0, 1, 2, 3));
        radar.Observe("MOVE E | TORPEDO 3 0", 3, 1);

        Assert.That(radar.Tracks.Select(t => t.Cell), Is.EquivalentTo(new[] { 2, 3 }));
    }

    [Test]
    public void SurfaceRevealsSectorAndResetsTrail()
    {
        var radar = new Radar(Sea(3, 4, 5, 6));
        radar.Observe("MOVE E", 0, -1);
        radar.Observe("SURFACE 1", 1, -1);
        radar.Observe("MOVE W", 0, -1);

        Assert.That(radar.Tracks.Single().Cell, Is.EqualTo(3));
    }

    [Test]
    public void StartsOnWaterAndSurfacesWhenTrapped()
    {
        var captain = new Captain(Sea(33));

        Assert.That(captain.Start(), Is.EqualTo(33));
        Assert.That(captain.Turn([3, 2, 6, 6, 3, -1, -1, -1], "NA", "NA"), Is.EqualTo("SURFACE"));
    }

    [Test]
    public void NeverBacktracksBeforeSurface()
    {
        var captain = new Captain(Sea(0, 1, 2));

        Assert.That(captain.Turn([0, 0, 6, 6, 3, -1, -1, -1], "NA", "NA"), Is.EqualTo("MOVE E TORPEDO"));
        Assert.That(captain.Turn([1, 0, 6, 6, 2, -1, -1, -1], "NA", "MOVE W"), Is.EqualTo("MOVE E TORPEDO"));
        Assert.That(captain.Turn([2, 0, 6, 6, 1, -1, -1, -1], "NA", "MOVE W"), Is.EqualTo("SURFACE"));
        Assert.That(captain.Turn([2, 0, 5, 5, 1, -1, -1, -1], "NA", "SURFACE 1"), Does.StartWith("MOVE W"));
    }

    [TestCase(0, "TORPEDO 5 0|MOVE E TORPEDO")]
    [TestCase(1, "MOVE E TORPEDO|TORPEDO 5 0")]
    public void OrdersShotAndMoveByCharge(int cooldown, string expected)
    {
        var captain = new Captain(Sea(1, 2, 3, 4, 5));
        var state = new[] { 1, 0, 6, 5, cooldown, -1, -1, -1 };

        Assert.That(captain.Turn(state, "NA", "SURFACE 2"), Is.EqualTo(expected));
    }

    [Test]
    public void SilenceBranchesWithoutTurningOrCrossingLand()
    {
        var sea = Sea(0, 1, 2, 3, 4, 5, 16, 30);
        var radar = new Radar(sea);
        radar.Observe("NA", 2, 0);
        radar.Observe("SILENCE", 0, -1);

        Assert.That(radar.Tracks.Select(t => t.Cell), Is.EquivalentTo(new[] { 0, 1, 2, 3, 4 }));
    }

    [Test]
    public void SilenceRespectsExistingTrail()
    {
        var radar = new Radar(Sea(0, 1, 2, 3));
        radar.Observe("MOVE E", 2, 0);
        radar.Observe("SILENCE", 0, -1);

        Assert.That(radar.Tracks.Select(t => t.Cell), Is.EquivalentTo(new[] { 1, 2, 3 }));
    }

    [TestCase("Y", 5)]
    [TestCase("N", 6)]
    public void SonarFiltersBeforeOpponentCrossesSectorBoundary(string result, int cell)
    {
        var radar = new Radar(Sea(4, 5, 6));
        radar.Listen(1, result);
        radar.Observe("MOVE E", 0, -1);

        Assert.That(radar.Tracks.Single().Cell, Is.EqualTo(cell));
    }

    [Test]
    public void RepeatedSilenceKeepsAllReachableLocations()
    {
        var sea = new Ocean(new string('.', Ocean.Size));
        var radar = new Radar(sea);
        radar.Observe("SILENCE", 0, -1);
        radar.Observe("SILENCE", 0, -1);

        Assert.That(radar.Tracks.Select(t => t.Cell), Is.EquivalentTo(sea.Water));
    }

    [Test]
    public void UsesChargedDevicesOnlyWhenAvailable()
    {
        var captain = new Captain(new Ocean(new string('.', Ocean.Size)));
        var commands = captain.Turn([7, 7, 6, 6, 3, 0, 0, -1], "NA", "NA");

        Assert.That(commands, Does.Match(@"^MOVE [NESW] TORPEDO\|SILENCE [NESW] [1-4]\|SONAR [1-9]$"));
    }

    [TestCase(0)]
    [TestCase(15)]
    [TestCase(30)]
    public void FollowsValidRoutesAcrossMaps(int islandPercent)
    {
        var random = new Random(7331);
        var map = Enumerable.Range(0, Ocean.Size).Select(_ => Terrain(random, islandPercent));
        var sea = new Ocean(new string(map.ToArray()));
        var captain = new Captain(sea);
        var cell = captain.Start();
        var visited = new HashSet<int> { cell };
        var cooldown = 3;

        for (var turn = 0; turn < 80; turn++)
        {
            var state = new[] { cell % 15, cell / 15, 6, 6, cooldown, -1, -1, -1 };
            var commands = captain.Turn(state, "NA", "NA");
            (cell, cooldown) = Execute(sea, commands, (cell, cooldown, visited));
        }
    }

    private static char Terrain(Random random, int islandPercent)
    {
        if (random.Next(100) < islandPercent)
        {
            return 'x';
        }

        return '.';
    }

    private static (int, int) Execute(Ocean sea, string commands,
        (int Cell, int Cooldown, HashSet<int> Visited) state)
    {
        var (cell, cooldown, visited) = state;

        if (commands == "SURFACE")
        {
            Assert.That(sea.Exits[cell].All(step => visited.Contains(step.Cell)), Is.True);
            visited.Clear();
            visited.Add(cell);

            return (cell, cooldown);
        }

        var actions = commands.Split('|');
        Assert.That(actions.Count(a => a.StartsWith("MOVE")), Is.EqualTo(1));
        Assert.That(actions.Length, Is.LessThanOrEqualTo(2));

        foreach (var action in actions)
        {
            (cell, cooldown) = RunAction(sea, action, (cell, cooldown, visited));
        }

        return (cell, cooldown);
    }

    private static (int, int) RunAction(Ocean sea, string action,
        (int Cell, int Cooldown, HashSet<int> Visited) state)
    {
        var (cell, cooldown, visited) = state;
        var parts = action.Split();

        if (parts[0] == "MOVE")
        {
            Assert.That(parts[2], Is.EqualTo("TORPEDO"));
            var next = sea.Exits[cell].Single(step => step.Direction == parts[1][0]).Cell;
            Assert.That(visited.Add(next), Is.True);

            return (next, Math.Max(0, cooldown - 1));
        }

        Assert.That(parts[0], Is.EqualTo("TORPEDO"));
        Assert.That(cooldown, Is.Zero);
        var target = int.Parse(parts[1]) + int.Parse(parts[2]) * 15;
        Assert.That(sea.Targets[cell], Does.Contain(target));
        Assert.That(Ocean.Damage(cell, target), Is.Zero);

        return (cell, 3);
    }
}
