using System;
using System.IO;
using NUnit.Framework;

public class SolutionTests
{
    [Test]
    public void FollowsTheFirstTurnOfTheStatement()
    {
        var ship = Ship.Read("5000 2500 -50 0 1000 90 0");
        var command = ship.Engine.Adjust(-45, 4, ship.Fuel);
        var next = Telemetry(ship.Fly(command));

        Assert.That(next, Is.EqualTo(Ship.Read("4950 2498 -51 -3 999 75 1")));
    }

    [Test]
    public void CutsThrustWhenFuelRunsOut()
    {
        var command = new Command(-90, 4).Adjust(-110, 4, 0);

        Assert.That(command, Is.EqualTo(new Command(-90, 0)));
    }

    [Test]
    public void DetectsTheRidgeEvenWhenBothEndpointsClearTheGround()
    {
        var terrain = ReadTerrain(4);
        var start = new Point(3460, 1955);
        var end = new Point(3524, 1933);

        Assert.That(start.Y, Is.GreaterThan(terrain.Ground[3460]));
        Assert.That(end.Y, Is.GreaterThan(terrain.Ground[3524]));
        Assert.That(terrain.Obstacle(start, end), Is.Positive);
        Assert.That(terrain.Obstacle(end, start), Is.Positive);
    }

    [Test]
    public void ReadsTerrainAndEmitsOneCommandPerReading()
    {
        var input = new StringReader("2\n0 0\n6999 0\n3500 26 0 -15 5 0 4\n3500 11 0 -15 1 0 4\n");
        var output = new StringWriter();

        Player.Play(input, output);

        Assert.That(output.ToString().Trim().Split(Environment.NewLine), Has.Length.EqualTo(2));
        Assert.That(output.ToString().Trim(), Does.Match(@"^0 [34]\r?\n0 1$"));
    }

    [Test]
    public void ReplansWhenTelemetryNoLongerMatchesTheCourse()
    {
        var pilot = new Pilot(ReadTerrain(1));
        var first = pilot.Act(Ship.Read("2500 2700 0 0 550 0 0"));
        var corrected = pilot.Act(Ship.Read("4500 165 0 -25 50 0 4"));

        Assert.That(first, Is.EqualTo(new Command(-15, 0)));
        Assert.That(corrected.Angle, Is.Zero);
        Assert.That(corrected.Power, Is.InRange(3, 4));
    }

    [Test]
    public void RejectsProfilesThatExceedTheFuelBudget()
    {
        var ship = Ship.Read("2500 2700 0 0 206 0 0");

        Assert.That(Guidance.Find(ship, ReadTerrain(1)), Is.Empty);
    }

    public static TestCaseData[] Flights => new[]
    {
        new TestCaseData("2500 2700 0 0 550 0 0", 1, 343),
        new TestCaseData("6500 2800 -100 0 600 90 0", 2, 372),
        new TestCaseData("6500 2800 -90 0 750 90 0", 1, 517),
        new TestCaseData("500 2700 100 0 800 -90 0", 4, 548),
        new TestCaseData("6500 2700 -50 0 1000 90 0", 5, 729),
    };

    [TestCaseSource(nameof(Flights))]
    public void LandsOnFlatGround(string initial, int map, int reserve)
    {
        var terrain = ReadTerrain(map);
        var pilot = new Pilot(terrain);
        var ship = Ship.Read(initial);
        var turns = 0;

        while (ship.Position.Y > terrain.Height && turns < 200)
        {
            var command = pilot.Act(Telemetry(ship));
            Assert.That(Math.Abs(ship.Engine.Angle - command.Angle), Is.LessThanOrEqualTo(15));
            Assert.That(Math.Abs(ship.Engine.Power - command.Power), Is.LessThanOrEqualTo(1));
            var start = ship.Position;
            ship = ship.Fly(command);
            Assert.That(terrain.Obstacle(start, ship.Position), Is.LessThanOrEqualTo(0));
            CheckRoute(terrain, ship);
            turns++;
        }

        Assert.That(ship.Fuel, Is.GreaterThanOrEqualTo(reserve));
        Assert.That(ship.Position.Y, Is.LessThanOrEqualTo(terrain.Height));
        Assert.That(ship.Position.X, Is.InRange((double)terrain.Left, terrain.Right));
        Assert.That(Math.Round(Math.Abs(ship.Speed.X)), Is.LessThanOrEqualTo(20));
        Assert.That(Math.Round(Math.Abs(ship.Speed.Y)), Is.LessThanOrEqualTo(40));
        Assert.That(ship.Engine.Angle, Is.Zero);
    }

    private static Ship Telemetry(Ship ship)
    {
        var position = new Point(Math.Round(ship.Position.X), Math.Round(ship.Position.Y));
        var speed = new Point(Math.Round(ship.Speed.X), Math.Round(ship.Speed.Y));

        return ship with { Position = position, Speed = speed };
    }

    private static void CheckRoute(Terrain terrain, Ship ship)
    {
        var x = (int)Math.Round(ship.Position.X);
        Assert.That(x, Is.InRange(0, 6999));
        Assert.That(ship.Position.Y, Is.LessThan(3000));

        if (x < terrain.Left || x > terrain.Right)
        {
            Assert.That(ship.Position.Y, Is.GreaterThan(terrain.Ground[x]), ship.ToString());
        }
    }

    internal static Terrain ReadTerrain(int map)
    {
        var data = map switch
        {
            1 => "7;0 100;1000 500;1500 1500;3000 1000;4000 150;5500 150;6999 800",
            2 => "10;0 100;1000 500;1500 100;3000 100;3500 500;3700 200;5000 1500;5800 300;6000 1000;6999 2000",
            4 => "20;0 1000;300 1500;350 1400;500 2000;800 1800;1000 2500;1200 2100;1500 2400;2000 1000;2200 500;2500 100;2900 800;3000 500;3200 1000;3500 2000;3800 800;4000 200;5000 200;5500 1500;6999 2800",
            5 => "20;0 1000;300 1500;350 1400;500 2100;1500 2100;2000 200;2500 500;2900 300;3000 200;3200 1000;3500 500;3800 800;4000 200;4200 800;4800 600;5000 1200;5500 900;6000 500;6500 300;6999 500",
            _ => throw new ArgumentOutOfRangeException(nameof(map))
        };

        return Terrain.Read(new StringReader(data.Replace(';', '\n')));
    }
}
