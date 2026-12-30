using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;

public readonly record struct Point(int X, int Y)
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int DistanceSquared(Point other)
    {
        var dx = X - other.X;
        var dy = Y - other.Y;

        return dx * dx + dy * dy;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Point Towards(Point target, int speed)
    {
        var squared = DistanceSquared(target);

        if (squared <= speed * speed)
        {
            return target;
        }

        var scale = speed / Math.Sqrt(squared);
        var x = X + (target.X - X) * scale;
        var y = Y + (target.Y - Y) * scale;

        return new Point((int)x, (int)y);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Consider(Point candidate, ref Point closest, ref int best)
    {
        var distance = DistanceSquared(candidate);

        if (distance < best)
        {
            best = distance;
            closest = candidate;
        }
    }

    public Point Offset(int dx, int dy)
    {
        return new Point(Math.Clamp(X + dx, 0, 15999), Math.Clamp(Y + dy, 0, 8999));
    }
}

public sealed record Turn(Point Ash, Point[] Humans, Point[] Incoming)
{
    public static Turn Read(string line, TextReader input)
    {
        var ash = Parse(line, 0);
        var humans = ReadPoints(input, 1);
        var zombies = ReadPoints(input, 3);

        return new Turn(ash, humans, zombies);
    }

    private static Point[] ReadPoints(TextReader input, int offset)
    {
        var count = int.Parse(input.ReadLine() ?? throw new EndOfStreamException());
        var points = new Point[count];

        for (var i = 0; i < count; i++)
        {
            points[i] = Parse(input.ReadLine() ?? throw new EndOfStreamException(), offset);
        }

        return points;
    }

    private static Point Parse(string line, int index)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return new Point(int.Parse(parts[index]), int.Parse(parts[index + 1]));
    }
}

public sealed class Simulation
{
    private Point[] Humans { get; } = new Point[100];
    private Point[] Zombies { get; } = new Point[100];
    private double[] Bonuses { get; } = BuildBonuses();
    private bool CheckVictims { get; set; }
    public Point Ash { get; private set; }
    public int Alive { get; private set; }
    public int Remaining { get; private set; }
    public double Score { get; private set; }
    public double Potential { get; private set; }
    public double Maximum => Score + Bonuses[Remaining] * Alive * Alive;
    public bool Finished => Alive == 0 || Remaining == 0;

    private static double[] BuildBonuses()
    {
        var values = new double[101];
        var previous = 10.0;
        var current = 10.0;

        for (var i = 1; i < values.Length; i++)
        {
            values[i] = values[i - 1] + current;
            (previous, current) = (current, previous + current);
        }

        return values;
    }

    public void Restore(Simulation source)
    {
        Ash = source.Ash;
        Alive = source.Alive;
        Remaining = source.Remaining;
        Score = source.Score;
        Potential = source.Potential;
        CheckVictims = source.CheckVictims;
        Array.Copy(source.Humans, Humans, Alive);
        Array.Copy(source.Zombies, Zombies, Remaining);
    }

    public void Reset(Turn turn)
    {
        Ash = turn.Ash;
        Alive = turn.Humans.Length;
        Remaining = turn.Incoming.Length;
        Score = 0;
        Potential = 0;
        CheckVictims = true;
        turn.Humans.CopyTo(Humans, 0);
        turn.Incoming.CopyTo(Zombies, 0);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Play(Point target)
    {
        Ash = Ash.Towards(target, 1000);
        var kills = Shoot();
        Score += Bonuses[kills] * Alive * Alive;

        if (kills >= 3)
        {
            Potential = Math.Max(Potential, NearMisses(kills));
        }

        if (CheckVictims)
        {
            RemoveVictims();
        }

        if (Alive == 0)
        {
            Score = 0;

            return;
        }

        CheckVictims = false;

        for (var i = 0; i < Remaining; i++)
        {
            var zombie = Zombies[i];
            Zombies[i] = zombie.Towards(NearestHuman(zombie), 400);
        }
    }

    private double NearMisses(int kills)
    {
        var extra = 0.0;

        for (var i = 0; i < Remaining; i++)
        {
            var gap = Ash.DistanceSquared(Zombies[i]) - 4000000;
            extra += Math.Max(0, 1 - gap / 4800000.0);
        }

        return Bonuses[kills] * Alive * Alive * (1 + extra * .65);
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int Shoot()
    {
        var kept = 0;

        for (var i = 0; i < Remaining; i++)
        {
            KeepOutsideRange(Zombies[i], ref kept);
        }

        var kills = Remaining - kept;
        Remaining = kept;

        return kills;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void KeepOutsideRange(Point zombie, ref int kept)
    {
        if (Ash.DistanceSquared(zombie) > 4000000)
        {
            Zombies[kept++] = zombie;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void KeepSurvivor(Point human, ref int kept)
    {
        if (Array.IndexOf(Zombies, human, 0, Remaining) < 0)
        {
            Humans[kept++] = human;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void RemoveVictims()
    {
        var kept = 0;

        for (var i = 0; i < Alive; i++)
        {
            KeepSurvivor(Humans[i], ref kept);
        }

        Alive = kept;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private Point NearestHuman(Point zombie)
    {
        var closest = Ash;
        var best = zombie.DistanceSquared(Ash);

        for (var i = 0; i < Alive; i++)
        {
            zombie.Consider(Humans[i], ref closest, ref best);
        }

        CheckVictims |= best <= 402 * 402;

        return closest;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public Point NearestZombie()
    {
        var closest = Zombies[0];
        var best = Ash.DistanceSquared(closest);

        for (var i = 1; i < Remaining; i++)
        {
            Ash.Consider(Zombies[i], ref closest, ref best);
        }

        return closest;
    }
}

public sealed class Route
{
    private Simulation[] Snapshots { get; } = new Simulation[20];
    public int Prefix { get; set; }
    public Point[] Positions { get; } = new Point[80];
    public Point[] Targets { get; } = new Point[80];
    public int Length { get; set; }
    public double Score { get; set; }
    public double Potential { get; set; }
    public int Saved { get; set; }

    public Route()
    {
        for (var i = 0; i < Snapshots.Length; i++)
        {
            Snapshots[i] = new Simulation();
        }
    }

    public void Record(Simulation world, int step)
    {
        Positions[step] = world.Ash;

        if (step % 4 == 0 && step != 0)
        {
            Snapshots[step / 4].Restore(world);
        }
    }

    public void Resume(Simulation world, Route parent)
    {
        for (var i = 1; i <= Prefix / 4; i++)
        {
            Snapshots[i].Restore(parent.Snapshots[i]);
        }

        Array.Copy(parent.Positions, Positions, Prefix);
        world.Restore(parent.Snapshots[Prefix / 4]);
    }

    public void Start(Point target, int turns)
    {
        Prefix = 0;
        Array.Fill(Targets, target, 0, turns);
        Length = turns;
    }

    public void Copy(Route source, int skip)
    {
        Prefix = 0;
        Length = Math.Max(0, source.Length - skip);
        Array.Copy(source.Targets, skip, Targets, 0, Length);
    }

    public bool BetterThan(Route other)
    {
        if (Score != other.Score)
        {
            return Score > other.Score;
        }

        if (Saved != other.Saved)
        {
            return Saved > other.Saved;
        }

        return Length < other.Length;
    }
}

public sealed class Planner
{
    private Random Random { get; } = new Random(157);
    private Simulation World { get; } = new Simulation();
    private Route[] Leaders { get; } = new Route[7];
    private Route Candidate { get; set; } = new Route();
    private int Count { get; set; }
    private int Parent { get; set; }
    private double Bound { get; set; }

    public Planner()
    {
        for (var i = 0; i < Leaders.Length; i++)
        {
            Leaders[i] = new Route();
        }
    }

    public Point Decide(Turn turn, Stopwatch timer)
    {
        World.Reset(turn);
        Bound = World.Maximum;
        Candidate.Copy(Leaders[0], 1);
        Count = 0;
        Parent = 0;
        Evaluate(turn);

        for (var i = 0; i < turn.Humans.Length && Searching(timer); i++)
        {
            Candidate.Start(turn.Humans[i], 20);
            Evaluate(turn);
        }

        for (var i = 0; i < turn.Incoming.Length && Searching(timer); i++)
        {
            Candidate.Start(turn.Incoming[i], 6);
            Evaluate(turn);
        }

        for (var i = 0; i < 28000 && Searching(timer); i++)
        {
            Propose(turn);
            Evaluate(turn);
        }

        return Leaders[0].Targets[0];
    }

    private bool Searching(Stopwatch timer)
    {
        return Leaders[0].Score < Bound && timer.ElapsedMilliseconds < 64;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Evaluate(Turn turn)
    {
        var step = Candidate.Prefix;

        if (step == 0)
        {
            World.Reset(turn);
        }
        else
        {
            Candidate.Resume(World, Leaders[Parent]);
        }

        while (!World.Finished && step < Candidate.Targets.Length)
        {
            Advance(step);
            step++;
        }

        Candidate.Length = step;
        Candidate.Score = World.Score;
        Candidate.Potential = World.Potential;
        Candidate.Saved = World.Alive;

        if (!World.Finished)
        {
            Candidate.Score = 0;
            Candidate.Saved = 0;
        }

        Rank();
    }

    private void Advance(int step)
    {
        if (step >= Candidate.Length)
        {
            Candidate.Targets[step] = World.NearestZombie();
        }

        Candidate.Record(World, step);
        World.Play(Candidate.Targets[step]);
    }

    private void Rank()
    {
        if (Count == 0 || Candidate.BetterThan(Leaders[0]))
        {
            (Candidate, Leaders[0]) = (Leaders[0], Candidate);
            Count = Math.Max(1, Count);

            return;
        }

        if (Count < Leaders.Length)
        {
            (Candidate, Leaders[Count]) = (Leaders[Count], Candidate);
            Count++;

            return;
        }

        if (Parent == 0)
        {
            Parent = Random.Next(1, Count);
        }

        if (Merit(Candidate) >= Merit(Leaders[Parent]) || Random.Next(280) == 0)
        {
            (Candidate, Leaders[Parent]) = (Leaders[Parent], Candidate);
        }
    }

    private double Merit(Route route)
    {
        if (route.Score == 0 || Parent <= 3)
        {
            return route.Score;
        }

        return route.Score + route.Potential;
    }

    private void Propose(Turn turn)
    {
        Parent = 0;
        var choice = Random.Next(10);

        if (choice < 2)
        {
            RandomRoute(turn);

            return;
        }

        Parent = Random.Next(Count);

        if (choice == 2 || choice == 3)
        {
            Parent = 0;
        }

        Candidate.Copy(Leaders[Parent], 0);
        var start = Random.Next(Candidate.Length);
        Candidate.Prefix = start / 4 * 4;
        var length = Math.Min(Candidate.Length - start, Random.Next(1, 8));

        if (choice == 2)
        {
            Array.Copy(Candidate.Targets, start + length, Candidate.Targets, start, Candidate.Length - start - length);
            Candidate.Length -= length;

            return;
        }

        ChangeSegment(turn, start, length);
    }

    private void ChangeSegment(Turn turn, int start, int length)
    {
        var target = RandomTarget(turn);
        var mode = Random.Next(7);

        if (mode == 0)
        {
            var radius = Random.Next(30, 1800);
            target = Candidate.Targets[start].Offset(Random.Next(-radius, radius), Random.Next(-radius, radius));
        }

        if (mode == 2)
        {
            var origin = Leaders[Parent].Positions[start];
            target = origin.Offset(Random.Next(-1200, 1201), Random.Next(-1200, 1201));
        }

        if (mode == 6)
        {
            var human = turn.Humans[Random.Next(turn.Humans.Length)];
            target = human.Offset(Random.Next(-2400, 2401), Random.Next(-2400, 2401));
        }

        if (mode == 3)
        {
            target = Leaders[Parent].Positions[start];
        }

        if (mode == 1 && Candidate.Length + length <= Candidate.Targets.Length)
        {
            Array.Copy(Candidate.Targets, start, Candidate.Targets, start + length, Candidate.Length - start);
            Candidate.Length += length;
        }

        Array.Fill(Candidate.Targets, target, start, length);

        if (mode == 5)
        {
            Candidate.Length = start + length;
        }
    }

    private void RandomRoute(Turn turn)
    {
        var end = Random.Next(1, 28);
        Candidate.Length = 0;
        Candidate.Prefix = 0;

        while (Candidate.Length < end)
        {
            var length = Random.Next(1, 9);
            Array.Fill(Candidate.Targets, RandomTarget(turn), Candidate.Length, length);
            Candidate.Length += length;
        }
    }

    private Point RandomTarget(Turn turn)
    {
        return Random.Next(6) switch
        {
            0 => turn.Ash,
            1 => turn.Humans[Random.Next(turn.Humans.Length)],
            2 => turn.Incoming[Random.Next(turn.Incoming.Length)],
            _ => new Point(Random.Next(16000), Random.Next(9000))
        };
    }
}

public static class Player
{
    public static void Main()
    {
        Play(Console.In, Console.Out);
    }

    public static void Play(TextReader input, TextWriter output)
    {
        var planner = new Planner();

        while (input.ReadLine() is string line)
        {
            var timer = Stopwatch.StartNew();
            var turn = Turn.Read(line, input);
            var target = planner.Decide(turn, timer);
            output.WriteLine($"{target.X} {target.Y}");
        }
    }
}
