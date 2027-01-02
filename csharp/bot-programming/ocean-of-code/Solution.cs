using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

public readonly record struct Step(char Direction, int Cell);

public sealed class Ocean
{
    public const int Width = 15;
    public const int Size = Width * Width;
    public int[] Water { get; }
    public Step[][] Exits { get; } = new Step[Size][];
    public int[][] Distance { get; } = new int[Size][];
    public int[][] Targets { get; } = new int[Size][];
    public BigInteger[] Bits { get; } = new BigInteger[Size];

    public Ocean(string map)
    {
        Water = Enumerable.Range(0, Size).Where(i => map[i] == '.').ToArray();

        foreach (var cell in Water)
        {
            Bits[cell] = BigInteger.One << cell;
            Exits[cell] = Neighbors(cell).Where(step => map[step.Cell] == '.').ToArray();
        }

        foreach (var cell in Water)
        {
            Distance[cell] = Search(cell, 0).Distances;
            Targets[cell] = Water.Where(target => Distance[cell][target] <= 4).ToArray();
        }
    }

    private static IEnumerable<Step> Neighbors(int cell)
    {
        if (cell >= Width) yield return new Step('N', cell - Width);
        if (cell % Width < Width - 1) yield return new Step('E', cell + 1);
        if (cell < Size - Width) yield return new Step('S', cell + Width);
        if (cell % Width > 0) yield return new Step('W', cell - 1);
    }

    public (int[] Distances, int Count) Search(int start, BigInteger blocked)
    {
        var distances = new int[Size];
        Array.Fill(distances, Size);
        var queue = new Queue<int>();
        distances[start] = 0;
        queue.Enqueue(start);
        var count = 0;

        while (queue.TryDequeue(out var cell))
        {
            count++;
            Visit(cell, blocked, (queue, distances));
        }

        return (distances, count);
    }

    private void Visit(int cell, BigInteger blocked, (Queue<int> Queue, int[] Distances) search)
    {
        foreach (var step in Exits[cell])
        {
            var next = step.Cell;
            if (search.Distances[next] != Size || (blocked & Bits[next]) != 0) continue;
            search.Distances[next] = search.Distances[cell] + 1;
            search.Queue.Enqueue(next);
        }
    }

    public static int Sector(int cell)
    {
        return cell / 75 * 3 + cell % Width / 5 + 1;
    }

    public static string Coordinates(int cell)
    {
        return $"{cell % Width} {cell / Width}";
    }

    public static int Damage(int cell, int center)
    {
        if (center < 0 || Math.Abs(cell / Width - center / Width) > 1 || Math.Abs(cell % Width - center % Width) > 1)
        {
            return 0;
        }

        if (cell == center)
        {
            return 2;
        }

        return 1;
    }
}

public readonly record struct Track(int Cell, BigInteger Trail, int Loss = 0);

public sealed class Radar
{
    private Ocean Map { get; }
    public List<Track> Tracks { get; private set; }

    public Radar(Ocean map)
    {
        Map = map;
        Tracks = map.Water.Select(cell => new Track(cell, map.Bits[cell])).ToList();
    }

    public void Observe(string orders, int loss, int shot)
    {
        Tracks = Tracks.Select(t => t with { Loss = Ocean.Damage(t.Cell, shot) }).ToList();

        foreach (var action in orders.Split('|'))
        {
            Apply(action.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        var matching = Tracks.Where(t => t.Loss == loss).ToList();

        if (matching.Count > 0)
        {
            Tracks = matching;
        }

        if (Tracks.Count == 0)
        {
            Tracks = Map.Water.Select(cell => new Track(cell, Map.Bits[cell])).ToList();
        }
    }

    private void Apply(string[] order)
    {
        switch (order[0])
        {
            case "MOVE":
                var moved = new List<Track>();

                foreach (var track in Tracks)
                {
                    Move(track, order[1][0], moved);
                }
                Tracks = moved;
                break;
            case "SURFACE":
                var sector = int.Parse(order[1]);
                Tracks = Tracks.Where(t => Ocean.Sector(t.Cell) == sector)
                    .Select(t => new Track(t.Cell, Map.Bits[t.Cell], t.Loss + 1)).ToList();
                break;
            case "TORPEDO":
                var target = int.Parse(order[1]) + Ocean.Width * int.Parse(order[2]);
                Tracks = Tracks.Where(t => Map.Distance[t.Cell][target] <= 4)
                    .Select(t => t with { Loss = t.Loss + Ocean.Damage(t.Cell, target) }).ToList();
                break;
        }
    }

    private void Move(Track track, char direction, List<Track> moved)
    {
        foreach (var step in Map.Exits[track.Cell])
        {
            if (step.Direction != direction || (track.Trail & Map.Bits[step.Cell]) != 0) continue;
            moved.Add(new Track(step.Cell, track.Trail | Map.Bits[step.Cell], track.Loss));
        }
    }
}

public readonly record struct Shot(int Target, double Value);
public readonly record struct Plan(Step Step, Shot Shot, bool First);

public sealed class Captain
{
    private Ocean Map { get; }
    private Radar Enemy { get; }
    private BigInteger Trail { get; set; }
    private int EnemyLife { get; set; } = 6;
    private int LastShot { get; set; } = -1;
    private int[] Positions { get; set; } = Array.Empty<int>();

    public Captain(Ocean map)
    {
        Map = map;
        Enemy = new Radar(map);
    }

    public int Start()
    {
        return Map.Water.OrderBy(cell => Map.Distance[cell].Sum())
            .ThenByDescending(cell => Map.Exits[cell].Length).First();
    }

    public string Turn(int[] state, string sonar, string orders)
    {
        var here = state[0] + Ocean.Width * state[1];
        Trail |= Map.Bits[here];
        Enemy.Observe(orders, EnemyLife - state[3], LastShot);
        EnemyLife = state[3];
        Positions = Enemy.Tracks.Select(t => t.Cell).Distinct().ToArray();
        LastShot = -1;
        var options = Map.Exits[here].Where(step => (Trail & Map.Bits[step.Cell]) == 0).ToArray();

        if (options.Length == 0)
        {
            Trail = Map.Bits[here];

            return "SURFACE";
        }

        var before = Aim(here, state[4]);
        var plan = options.Select(step => ChooseShot(step, before, state[4]))
            .OrderByDescending(Score).First();

        return Commands(plan);
    }

    private Plan ChooseShot(Step step, Shot before, int cooldown)
    {
        var after = Aim(step.Cell, cooldown - 1);

        if (before.Target >= 0 && before.Value >= after.Value * 0.85)
        {
            return new Plan(step, before, true);
        }

        return new Plan(step, after, false);
    }

    private Shot Aim(int source, int cooldown)
    {
        var best = new Shot(-1, 0);

        if (cooldown > 0)
        {
            return best;
        }

        foreach (var target in Map.Targets[source])
        {
            var value = ExpectedDamage(source, target);

            if (value > best.Value)
            {
                best = new Shot(target, value);
            }
        }

        return best;
    }

    private double ExpectedDamage(int source, int target)
    {
        if (Ocean.Damage(source, target) > 0)
        {
            return 0;
        }

        var damage = 0;

        foreach (var cell in Positions)
        {
            damage += Math.Min(EnemyLife, Ocean.Damage(cell, target));
        }

        return (double)damage / Positions.Length;
    }

    private double Score(Plan plan)
    {
        var cell = plan.Step.Cell;
        var space = Map.Search(cell, Trail).Count;
        var exits = Map.Exits[cell].Count(step => (Trail & Map.Bits[step.Cell]) == 0);
        var pursuit = Positions.Average(other => Math.Abs(Map.Distance[cell][other] - 3));
        var safety = Math.Min(18, space) * 0.38 + Math.Log(space) * 0.5 + exits * 0.22;
        var value = plan.Shot.Value * 34;

        if (plan.First)
        {
            value *= 1.15;
        }

        return safety - pursuit + value;
    }

    private string Commands(Plan plan)
    {
        var move = $"MOVE {plan.Step.Direction} TORPEDO";
        LastShot = plan.Shot.Target;

        if (LastShot < 0)
        {
            return move;
        }

        var fire = "TORPEDO " + Ocean.Coordinates(LastShot);

        if (plan.First)
        {
            return fire + "|" + move;
        }

        return move + "|" + fire;
    }
}

public static class Player
{
    public static void Main()
    {
        var header = Console.ReadLine()!.Split();
        var rows = Enumerable.Range(0, int.Parse(header[1])).Select(_ => Console.ReadLine());
        var captain = new Captain(new Ocean(string.Concat(rows)));
        Console.WriteLine(Ocean.Coordinates(captain.Start()));

        while (Console.ReadLine() is { } line)
        {
            var state = Array.ConvertAll(line.Split(), int.Parse);
            var sonar = Console.ReadLine()!;
            var orders = Console.ReadLine()!;
            Console.WriteLine(captain.Turn(state, sonar, orders));
        }
    }
}
