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
    public static double HorizontalLimit => 20.498;
    public static double VerticalLimit => 40.498;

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

    public Crossing CheckRidge(Point point, Point delta, Crossing current)
    {
        var left = Math.Clamp(Math.Min(point.X, point.X + delta.X), 0, 6999);
        var right = Math.Min(6999, Math.Max(point.X, point.X + delta.X));

        for (var x = NextVertex[(int)left]; x < right; x = NextVertex[x])
        {
            current = CheckVertex(point, delta, (current, x));
        }

        return current;
    }

    private Crossing CheckVertex(Point point, Point delta, (Crossing Current, int X) data)
    {
        var t = (data.X - point.X) / delta.X;
        var error = point.Y + t * delta.Y - Ground[data.X] - 1.3;

        if (error >= data.Current.Error)
        {
            return data.Current;
        }

        return new Crossing(data.Current.Step + t, error, delta.Y / delta.X);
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
            risk = Math.Max(risk, Ground[(int)Math.Round(end.X)] + 1 - end.Y);
        }

        for (var x = NextVertex[(int)left]; x < right; x = NextVertex[x])
        {
            var altitude = start.Y + (end.Y - start.Y) * (x - start.X) / (end.X - start.X);
            risk = Math.Max(risk, Ground[x] + 1 - altitude);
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
    private Command[] Course { get; set; } = Array.Empty<Command>();

    public Pilot(Terrain map)
    {
        Map = map;
    }

    public Command Act(Ship reading)
    {
        var ship = Expected;

        if (Turn == 0)
        {
            ship = reading;
            Course = Guidance.Find(ship, Map);
        }
        else if (!Expected.Matches(reading))
        {
            ship = reading;
            Course = Array.Empty<Command>();
        }

        var command = NextCommand(ship);
        Expected = ship.Fly(command);
        Turn++;

        return command;
    }

    private Command NextCommand(Ship ship)
    {
        if (Turn < Course.Length)
        {
            return Course[Turn];
        }

        if (Turn >= Best.Angles.Length || ship.Position.Y <= Map.Height)
        {
            return ship.Engine.Adjust(0, 4, ship.Fuel);
        }

        Search(ship);

        return Best.Control(ship, Turn, Map.Height);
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

public sealed class Trajectory
{
    private Ship Start { get; }
    private Terrain Map { get; }
    private int Duration { get; }
    private int[] Power { get; }
    private double[] Angles { get; }
    private double Momentum { get; set; }
    private double[] Previous { get; }
    private double[] Horizontal { get; }
    private double[] Vertical { get; }
    public double Loss { get; private set; }

    public Trajectory(Ship ship, Terrain map, int duration)
    {
        Start = ship;
        Map = map;
        Duration = duration;
        Power = new int[duration];
        Angles = new double[duration];
        Previous = new double[duration];
        Horizontal = new double[duration];
        Vertical = new double[duration];
    }

    private void ScheduleBurn(int fuel, int cutoff)
    {
        var delay = 4 * Duration - fuel - cutoff - 6;
        var ramp = delay / 4;
        var extra = delay % 4;

        for (var i = 0; i < Duration; i++)
        {
            var power = i - ramp + 1;
            var hold = Convert.ToInt32(extra > 0 && power > 4 - extra);
            Power[i] = Math.Clamp(power - hold, 0, 4);
        }

        for (var i = Duration - 1; i >= 0 && cutoff > 0; i--)
        {
            var cut = Math.Min(4, (int)((Math.Sqrt(1 + 8 * cutoff) - 1) / 2));
            Power[i] -= cut;
            cutoff -= cut;
        }
    }

    public void Schedule(Flight profile)
    {
        var pulse = profile.PulseDuration;
        var early = Enumerable.Range(0, pulse).Select(i => Math.Min(4, Math.Min(i + 1, pulse - i - 1))).ToArray();
        ScheduleBurn(profile.Fuel - early.Sum(), profile.FinalSavings);

        for (var i = 0; i < pulse; i++)
        {
            Power[1 + i] = Math.Max(Power[1 + i], early[i]);
        }
    }

    public void RoundCommands(Random random, Command[] actions)
    {
        var command = Start.Engine;

        for (var i = 0; i < actions.Length; i++)
        {
            var degree = (int)Math.Floor(Angles[i] * 180 / Math.PI + random.NextDouble());
            command = command.Adjust(degree, Power[i], Start.Fuel);
            actions[i] = command;
        }
    }

    public void Fit(int steps)
    {
        Array.Clear(Angles);
        Array.Clear(Previous);
        var direction = Math.Sign(Start.Speed.X);

        if (direction == 0)
        {
            direction = Math.Sign(Start.Position.X - Map.Left);
        }

        var last = Array.LastIndexOf(Power, 0, Duration / 2);

        for (var i = 0; i <= last; i++)
        {
            var limit = (i + 1) * 15;
            var target = Math.Clamp(direction * 60, Start.Engine.Angle - limit, Start.Engine.Angle + limit);
            Angles[i] = target * Math.PI / 180;
            Previous[i] = Angles[i];
        }

        for (var step = 0; step < steps; step++)
        {
            Iterate(step);
        }
    }

    private void Iterate(int step)
    {
        var x = Start.Position.X;
        var y = Start.Position.Y;
        var vx = Start.Speed.X;
        var vy = Start.Speed.Y;
        var previousY = y;
        var ridge = new Crossing();

        for (var i = 0; i < Duration; i++)
        {
            var (sin, cos) = Math.SinCos(Angles[i]);
            Horizontal[i] = -sin * Power[i];
            Vertical[i] = cos * Power[i];
            var dx = vx + Horizontal[i] / 2;
            var dy = vy + (Vertical[i] - 3.711) / 2;
            previousY = y;
            ridge = Map.CheckRidge(new Point(x, y), new Point(dx, dy), ridge with { Step = i });
            x += dx;
            y += dy;
            vx += Horizontal[i];
            vy += Vertical[i] - 3.711;
        }

        var ex = x - Math.Clamp(x, Map.Left + .6, Map.Right - .6);
        var ey = Math.Max(0, y - Map.Height + .56) + Math.Min(0, previousY - Map.Height - .1);
        var evx = vx - Math.Clamp(vx, -Ship.HorizontalLimit, Ship.HorizontalLimit);
        var evy = Math.Min(0, vy + Ship.VerticalLimit);
        Loss = Math.Sqrt(ex * ex + ey * ey + ridge.Error * ridge.Error + 1000 * (evx * evx + evy * evy));
        var scale = Duration * .55;

        Momentum = step / (step + 3.0);
        Update(new Point(ex / scale, ey / scale), new Point(evx, evy), ridge);
    }

    private void Update(Point distance, Point speed, Crossing ridge)
    {
        var scale = Duration * .55;
        var prev = Start.Engine.Angle * Math.PI / 180;
        var limit = Math.PI / 12;

        for (var i = 0; i < Duration; i++)
        {
            var weight = (Duration - i - .5) / scale;
            var penalty = Math.Max(0, ridge.Time - i - .5) * ridge.Error / (scale * scale);
            var gx = distance.X * weight + speed.X - penalty * ridge.Slope;
            var gy = distance.Y * weight + speed.Y + penalty;
            var gradient = (-gx * Vertical[i] + gy * Horizontal[i]) / (40 * Duration);
            var next = Angles[i] - gradient;
            var range = Math.Min(6, Duration - i - 1) * limit;
            var value = next + Momentum * (next - Previous[i]);
            Previous[i] = next;
            Angles[i] = Math.Clamp(Math.Clamp(value, prev - limit, prev + limit), -range, range);
            prev = Angles[i];
        }
    }
}

public readonly record struct Crossing(double Time, double Error, double Slope)
{
    public int Step { get; init; }
}

public readonly record struct Flight(int Duration, int Fuel)
{
    public int PulseDuration { get; init; }
    public int FinalSavings { get; init; }
}

public static class Guidance
{
    public static Command[] Find(Ship ship, Terrain map)
    {
        var profiles = new[]
        {
            new Flight(63, 207),
            new Flight(67, 228),
            new Flight(66, 233),
            new Flight(72, 252) { PulseDuration = 13 },
            new Flight(73, 271) { FinalSavings = 15 }
        };

        return profiles
            .Where(profile => profile.Fuel <= ship.Fuel)
            .Select(profile => Attempt(ship, map, profile))
            .FirstOrDefault(commands => commands.Length > 0) ?? Array.Empty<Command>();
    }

    private static Command[] Attempt(Ship ship, Terrain map, Flight profile)
    {
        var trajectory = new Trajectory(ship, map, profile.Duration);
        trajectory.Schedule(profile);
        trajectory.Fit(850);

        if (trajectory.Loss > .5)
        {
            return Array.Empty<Command>();
        }

        var random = new Random(19);
        var actions = new Command[profile.Duration];

        for (var i = 0; i < 1600; i++)
        {
            trajectory.RoundCommands(random, actions);

            if (Valid(ship, map, actions))
            {
                return actions;
            }
        }

        return Array.Empty<Command>();
    }

    private static bool Valid(Ship ship, Terrain map, Command[] actions)
    {
        var start = ship;
        var risk = 0.0;

        foreach (var command in actions)
        {
            start = ship;
            ship = ship.Fly(command);
            risk = Math.Max(risk, map.Obstacle(start.Position, ship.Position));
            risk = Math.Max(risk, map.Height - start.Position.Y);
        }

        if (risk > 0 || start.Position.Y <= map.Height || ship.Position.Y >= map.Height - .51)
        {
            return false;
        }

        var fraction = (start.Position.Y - map.Height) / (start.Position.Y - ship.Position.Y);
        var x = start.Position.X + fraction * (ship.Position.X - start.Position.X);
        var speeds = Math.Abs(ship.Speed.X) <= Ship.HorizontalLimit && Math.Abs(ship.Speed.Y) <= Ship.VerticalLimit;
        var landed = x > map.Left && x < map.Right;

        return landed && ship.Engine.Angle == 0 && speeds;
    }
}
