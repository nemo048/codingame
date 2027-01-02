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
            Enqueue(step.Cell, search.Distances[cell] + 1, (blocked, search.Queue, search.Distances));
        }
    }

    private void Enqueue(int next, int distance, (BigInteger Blocked, Queue<int> Queue, int[] Distances) search)
    {
        if (search.Distances[next] != Size || (search.Blocked & Bits[next]) != 0)
        {
            return;
        }

        search.Distances[next] = distance;
        search.Queue.Enqueue(next);
    }

    public IEnumerable<Run> Runs(Track start)
    {
        return Exits[start.Cell].SelectMany(step => Straight(start, step.Direction));
    }

    private IEnumerable<Run> Straight(Track start, char direction)
    {
        var next = Advance(start, direction);
        var distance = 1;

        while (next is { } current && distance <= 4)
        {
            yield return new Run(current, direction, distance);
            distance++;
            next = Advance(current, direction);
        }
    }

    public Track? Advance(Track track, char direction)
    {
        var step = Exits[track.Cell].FirstOrDefault(exit => exit.Direction == direction);

        if (step.Direction != direction || (track.Trail & Bits[step.Cell]) != 0)
        {
            return null;
        }

        return new Track(step.Cell, track.Trail | Bits[step.Cell], track.Loss);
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

public readonly record struct Run(Track End, char Direction, int Length);

public sealed class Radar
{
    private Ocean Map { get; }
    public List<Track> Tracks { get; private set; }

    public Radar(Ocean map)
    {
        Map = map;
        Tracks = map.Water.Select(cell => new Track(cell, map.Bits[cell])).ToList();
    }

    public void Listen(int sector, string result)
    {
        if (sector == 0 || result == "NA")
        {
            return;
        }

        var inside = result == "Y";
        var filtered = Tracks.Where(t => (Ocean.Sector(t.Cell) == sector) == inside).ToList();

        if (filtered.Count != 0)
        {
            Tracks = filtered;
        }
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
                Tracks = Tracks.Select(t => Map.Advance(t, order[1][0]))
                    .Where(next => next.HasValue).Select(next => next.GetValueOrDefault()).ToList();
                break;
            case "SILENCE":
                ExpandSilence();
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

    private void ExpandSilence()
    {
        var expanded = new HashSet<Track>(Tracks);

        foreach (var track in Tracks)
        {
            expanded.UnionWith(Map.Runs(track).Select(run => run.End));
        }

        if (expanded.Count <= 480)
        {
            Tracks = expanded.ToList();

            return;
        }

        Tracks = expanded.GroupBy(track => (track.Cell, track.Loss))
            .Select(group => group.Aggregate((a, b) => a with { Trail = a.Trail & b.Trail }))
            .ToList();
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
    private int LastSector { get; set; }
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
        Enemy.Listen(LastSector, sonar);
        LastSector = 0;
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

        Trail |= Map.Bits[plan.Step.Cell];

        return Commands(plan, state);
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

        return Map.Targets[source].Select(target => new Shot(target, ExpectedDamage(source, target)))
            .Where(shot => shot.Value > 0).DefaultIfEmpty(best).MaxBy(shot => shot.Value);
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
        var value = plan.Shot.Value * 34;

        if (plan.First)
        {
            value *= 1.15;
        }

        return Mobility(plan.Step.Cell, Trail) + value;
    }

    private double Mobility(int cell, BigInteger blocked)
    {
        var space = Map.Search(cell, blocked).Count;
        var exits = Map.Exits[cell].Count(step => (blocked & Map.Bits[step.Cell]) == 0);
        var pursuit = Positions.Average(other => Math.Abs(Map.Distance[cell][other] - 3));
        var safety = Math.Min(18, space) * 0.38 + Math.Log(space) * 0.5 + exits * 0.22;

        return safety - pursuit;
    }

    private static string Charge(Plan plan, int[] state)
    {
        if (plan.First || state[4] > 0)
        {
            return "TORPEDO";
        }

        if (state[6] > 0)
        {
            return "SILENCE";
        }

        if (state[5] > 0)
        {
            return "SONAR";
        }

        return "TORPEDO";
    }

    private string Commands(Plan plan, int[] state)
    {
        var charge = Charge(plan, state);
        var actions = new List<string> { $"MOVE {plan.Step.Direction} {charge}" };
        LastShot = plan.Shot.Target;

        if (LastShot >= 0)
        {
            actions.Insert(Convert.ToInt32(!plan.First), "TORPEDO " + Ocean.Coordinates(LastShot));
        }

        if (state[6] == 0 || state[6] == 1 && charge == "SILENCE")
        {
            Evade(plan.Step.Cell, actions);
        }

        if (state[5] == 0 || state[5] == 1 && charge == "SONAR")
        {
            Scan(actions);
        }

        return string.Join("|", actions);
    }

    private void Evade(int cell, List<string> actions)
    {
        var options = Map.Runs(new Track(cell, Trail)).ToArray();

        if (options.Length == 0)
        {
            return;
        }

        var best = options.MaxBy(run => Mobility(run.End.Cell, run.End.Trail) - 0.15 * run.Length);

        if (Mobility(best.End.Cell, best.End.Trail) < Mobility(cell, Trail) - 1.5)
        {
            return;
        }

        Trail = best.End.Trail;
        actions.Add($"SILENCE {best.Direction} {best.Length}");
    }

    private void Scan(List<string> actions)
    {
        var groups = Positions.GroupBy(Ocean.Sector).ToArray();

        if (groups.Length < 2)
        {
            return;
        }

        LastSector = groups.OrderBy(group => Math.Abs(Positions.Length - 2 * group.Count())).First().Key;
        actions.Add($"SONAR {LastSector}");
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
