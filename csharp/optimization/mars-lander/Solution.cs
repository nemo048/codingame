using System;
using System.IO;
using System.Linq;

public static class Player
{
    public static void Main()
    {
        Play(Console.In, Console.Out);
    }

    public static void Play(TextReader input, TextWriter output)
    {
        var terrain = Terrain.Read(input);
        var pilot = new Pilot(terrain);

        while (input.ReadLine() is string line)
        {
            var command = pilot.Act(Ship.Read(line));
            output.WriteLine($"{command.Angle} {command.Power}");
        }
    }
}

public readonly record struct Point(double X, double Y);

public readonly record struct Command(int Angle, int Power)
{
    public Command Adjust(int desiredAngle, int desiredPower, int fuel)
    {
        var angle = Math.Clamp(desiredAngle, Math.Max(-90, Angle - 15), Math.Min(90, Angle + 15));
        var power = Math.Clamp(desiredPower, Math.Max(0, Power - 1), Math.Min(4, Power + 1));

        return new Command(angle, Math.Min(power, fuel));
    }
}

public readonly record struct Ship(Point Position, Point Speed, Command Engine)
{
    public int Fuel { get; init; }

    public static Ship Read(string line)
    {
        var numbers = line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
        var position = new Point(numbers[0], numbers[1]);
        var speed = new Point(numbers[2], numbers[3]);
        var command = new Command(numbers[5], numbers[6]);

        return new Ship(position, speed, command) { Fuel = numbers[4] };
    }

    public Ship Fly(Command command)
    {
        var direction = Directions[command.Angle + 90];
        var ax = direction.X * command.Power;
        var ay = direction.Y * command.Power - 3.711;
        var position = new Point(Position.X + Speed.X + ax / 2, Position.Y + Speed.Y + ay / 2);
        var speed = new Point(Speed.X + ax, Speed.Y + ay);

        return new Ship(position, speed, command) { Fuel = Fuel - command.Power };
    }

    private static Point[] Directions { get; } = Enumerable.Range(-90, 181)
        .Select(angle => new Point(-Math.Sin(angle * Math.PI / 180), Math.Cos(angle * Math.PI / 180)))
        .ToArray();

    public bool Matches(Ship reading)
    {
        return Engine == reading.Engine && Fuel == reading.Fuel &&
            Close(Position, reading.Position) && Close(Speed, reading.Speed);
    }

    private static bool Close(Point predicted, Point actual)
    {
        return Math.Abs(predicted.X - actual.X) <= .501 && Math.Abs(predicted.Y - actual.Y) <= .501;
    }
}

public sealed class Terrain
{
    public int Left { get; private set; }
    public int Right { get; private set; }
    public int Height { get; private set; }
    public double[] Ground { get; } = new double[7000];
    private int[] NextVertex { get; } = new int[7000];

    public static Terrain Read(TextReader input)
    {
        var count = int.Parse(input.ReadLine() ?? throw new EndOfStreamException());
        var terrain = new Terrain();
        var previous = ReadPoint(input);

        for (var index = 1; index < count; index++)
        {
            var next = ReadPoint(input);
            terrain.AddSegment(previous, next);
            previous = next;
        }

        return terrain;
    }

    private static Point ReadPoint(TextReader input)
    {
        var line = input.ReadLine() ?? throw new EndOfStreamException();
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return new Point(int.Parse(parts[0]), int.Parse(parts[1]));
    }

    private void AddSegment(Point start, Point end)
    {
        if (start.Y == end.Y)
        {
            Left = (int)start.X;
            Right = (int)end.X;
            Height = (int)start.Y;
        }

        var slope = (end.Y - start.Y) / (end.X - start.X);

        for (var x = (int)start.X; x <= end.X; x++)
        {
            Ground[x] = start.Y + slope * (x - start.X);
            NextVertex[x] = (int)end.X;
        }
    }

    public double Obstacle(Point start, Point end)
    {
        var left = Math.Min(start.X, end.X);
        var right = Math.Max(start.X, end.X);

        if (left < 0 || right > 6999)
        {
            return 10 + Math.Max(-left, right - 6999);
        }

        var risk = end.Y - 2998;

        if (end.X < Left || end.X > Right)
        {
            risk = Math.Max(risk, Ground[(int)Math.Round(end.X)] + 25 - end.Y);
        }

        for (var x = NextVertex[(int)left]; x < right; x = NextVertex[x])
        {
            var altitude = start.Y + (end.Y - start.Y) * (x - start.X) / (end.X - start.X);
            risk = Math.Max(risk, Ground[x] + 10 - altitude);
        }

        return risk;
    }
}

public sealed class Plan
{
    public int[] Angles { get; } = new int[200];
    public int Ignition { get; set; }
    public int Length { get; set; } = 100;
    public double Cost { get; set; } = double.PositiveInfinity;

    public void Copy(Plan source)
    {
        source.Angles.CopyTo(Angles, 0);
        Ignition = source.Ignition;
        Length = source.Length;
        Cost = source.Cost;
    }

    public void Mutate(Random random, int turn)
    {
        var size = random.Next(1, 5);

        if (random.Next(5) == 0)
        {
            Ignition = Math.Clamp(Ignition + random.Next(-size, size + 1), 0, 25);

            return;
        }

        var start = random.Next(turn, Math.Max(turn + 1, Length));
        var end = Math.Min(Angles.Length, start + random.Next(1, 8 * size + 1));
        var change = random.Next(-size * 4, size * 4 + 1);

        for (var index = start; index < end; index++)
        {
            Angles[index] = Math.Clamp(Angles[index] + change, -75, 75);
        }
    }

    public Command Control(Ship ship, int turn, int height)
    {
        var angle = Angles[turn];
        var remaining = ship.Position.Y - height;
        var levelingTime = 2 + Math.Abs(ship.Engine.Angle) / 15;

        if (remaining <= levelingTime * Math.Max(5, -ship.Speed.Y + 3))
        {
            angle = 0;
        }

        return ship.Engine.Adjust(angle, 4 + turn - Ignition, ship.Fuel);
    }
}

public sealed class Pilot
{
    private Terrain Map { get; }
    private Random Random { get; } = new Random(73);
    private Ship Expected { get; set; }
    private Plan Best { get; } = new Plan();
    private Plan Trial { get; } = new Plan();
    private int Turn { get; set; }

    public Pilot(Terrain map)
    {
        Map = map;
    }

    public Command Act(Ship reading)
    {
        var ship = Expected;

        if (Turn == 0 || !Expected.Matches(reading))
        {
            ship = reading;
        }

        if (Turn >= Best.Angles.Length)
        {
            return ship.Engine.Adjust(0, 4, ship.Fuel);
        }

        Search(ship);
        var command = Best.Control(ship, Turn, Map.Height);
        Expected = ship.Fly(command);
        Turn++;

        return command;
    }

    private void Search(Ship ship)
    {
        var count = 320;

        if (Turn == 0)
        {
            Seed(ship);
            count = 2000;
        }

        Evaluate(ship, Best);

        for (var iteration = 0; iteration < count; iteration++)
        {
            Improve(ship);
        }
    }

    private void Seed(Ship ship)
    {
        for (var i = 0; i < 600; i++)
        {
            Trial.Ignition = Random.Next(3, 15);
            var split = Random.Next(13, 51);
            Array.Fill(Trial.Angles, Random.Next(-17, 18));
            Array.Fill(Trial.Angles, Random.Next(-42, 43), 0, split);
            Evaluate(ship, Trial);
            KeepBest();
        }
    }

    private void Improve(Ship ship)
    {
        Trial.Copy(Best);
        Trial.Mutate(Random, Turn);
        Evaluate(ship, Trial);
        KeepBest();
    }

    private void KeepBest()
    {
        if (Trial.Cost < Best.Cost)
        {
            Best.Copy(Trial);
        }
    }

    private void Evaluate(Ship ship, Plan plan)
    {
        var danger = 0.0;
        var turn = Turn;
        var last = ship;

        while (turn < plan.Angles.Length && ship.Position.Y > Map.Height)
        {
            last = ship;
            ship = ship.Fly(plan.Control(ship, turn, Map.Height));
            danger = Math.Max(danger, Map.Obstacle(last.Position, ship.Position));
            turn++;
        }

        plan.Length = turn;
        plan.Cost = LandingCost(last, ship, danger);
    }

    private double LandingCost(Ship last, Ship ship, double danger)
    {
        var offset = Math.Max(0, ship.Position.Y - Map.Height);
        var fraction = Math.Clamp((last.Position.Y - Map.Height) / Math.Max(.01, last.Position.Y - ship.Position.Y), 0, 1);
        var x = last.Position.X + fraction * (ship.Position.X - last.Position.X);
        var miss = Math.Abs(x - Math.Clamp(x, Map.Left + 20, Map.Right - 20));
        var horizontal = Math.Max(0, Math.Abs(ship.Speed.X) - 19.8);
        var vertical = Math.Max(0, Math.Max(-last.Speed.Y, -ship.Speed.Y) - 39.9);
        var tilt = Math.Abs(ship.Engine.Angle);
        var error = miss + offset + danger * 2 + horizontal * 20 + vertical * 40 + tilt * 5;

        return error * 10 - ship.Fuel;
    }
}
