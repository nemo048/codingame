using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

public static class Player
{
    public static void Main()
    {
        Play(Console.In, Console.Out, 24);
    }

    public static void Play(TextReader input, TextWriter output, int limit)
    {
        var distances = ReadMap(input);
        var strategy = new Campaign();

        while (int.TryParse(input.ReadLine(), out var count))
        {
            var board = Board.Read(distances, input, count);
            output.WriteLine(strategy.Plan(board, limit));
        }
    }

    internal static string ReadLine(TextReader input)
    {
        return input.ReadLine() ?? throw new EndOfStreamException();
    }

    private static int[,] ReadMap(TextReader input)
    {
        var size = int.Parse(ReadLine(input));
        var links = int.Parse(ReadLine(input));
        var distances = new int[size, size];

        for (var i = 0; i < links; i++)
        {
            var link = ReadLine(input).Split(' ').Select(int.Parse).ToArray();
            distances[link[0], link[1]] = link[2];
            distances[link[1], link[0]] = link[2];
        }

        return distances;
    }
}

public readonly record struct Garrison(int Owner, int Units)
{
    public Garrison AfterExplosion()
    {
        var damage = Math.Max(10, Units / 2);

        return this with { Units = Math.Max(0, Units - damage) };
    }

    public Garrison Advance(int production, int arrivals)
    {
        var defenders = Units + Math.Abs(Owner) * production;
        var attackers = Math.Sign(arrivals);
        var amount = Math.Abs(arrivals);

        if (Owner == attackers)
        {
            return new Garrison(Owner, defenders + amount);
        }

        if (amount > defenders)
        {
            return new Garrison(attackers, amount - defenders);
        }

        return new Garrison(Owner, defenders - amount);
    }
}

public sealed class Factory
{
    public int Id { get; }
    public Garrison Current { get; set; }
    public int Production { get; set; }
    public int Disabled { get; set; }
    public int Blast { get; set; }
    public int EnemyDistance { get; set; } = 21;
    public bool IsMine => Current.Owner == 1;
    public int[] Arrivals { get; } = new int[22];

    public Factory(int id)
    {
        Id = id;
    }

    public int OutputAt(int turn)
    {
        var recovering = Blast > 0 && turn > Blast && turn <= Blast + 5;

        if (turn <= Disabled || recovering)
        {
            return 0;
        }

        return Production;
    }

    public Garrison Step(Garrison state, int turn)
    {
        var next = state.Advance(OutputAt(turn), Arrivals[turn]);

        if (turn == Blast)
        {
            return next.AfterExplosion();
        }

        return next;
    }

    public Garrison Forecast(int turns)
    {
        var state = Current;

        for (var turn = 1; turn <= turns; turn++)
        {
            state = Step(state, turn);
        }

        return state;
    }

    public int RequiredAt(int arrival)
    {
        var before = Forecast(arrival - 1);
        var allies = Arrivals[arrival];

        if (before.Owner == 1)
        {
            return Math.Max(0, -allies - before.Units - OutputAt(arrival));
        }

        var defenders = before.Units + Math.Abs(before.Owner) * OutputAt(arrival);

        return Math.Max(0, defenders + 1 - allies);
    }

    public int Available()
    {
        var balance = Current.Units;
        var spare = balance;

        for (var turn = 1; turn < Arrivals.Length; turn++)
        {
            balance += OutputAt(turn) + Arrivals[turn];
            spare = Math.Min(spare, balance);
        }

        return Math.Max(0, spare);
    }
}

public sealed record Route(Factory Source, Factory Target, int Distance)
{
    public int Arrival => Distance + 1;
}

public sealed record Move(Route Path, int Units, double Priority)
{
    public string Commit()
    {
        var source = Path.Source;
        source.Current = source.Current with { Units = source.Current.Units - Units };
        Path.Target.Arrivals[Path.Arrival] += Units;

        return $"MOVE {source.Id} {Path.Target.Id} {Units}";
    }
}

public sealed class Board
{
    public int[,] Distances { get; }
    public Factory[] Factories { get; }
    public List<Bomb> Bombs { get; } = new List<Bomb>();
    public IEnumerable<Factory> Allies => Factories.Where(factory => factory.IsMine);
    public IEnumerable<Factory> Enemies => Factories.Where(factory => factory.Current.Owner == -1);

    private Board(int[,] distances, Factory[] factories)
    {
        Distances = distances;
        Factories = factories;
    }

    public static Board Read(int[,] distances, TextReader input, int count)
    {
        var factories = Enumerable.Range(0, distances.GetLength(0)).Select(id => new Factory(id)).ToArray();
        var board = new Board(distances, factories);

        for (var i = 0; i < count; i++)
        {
            var parts = Player.ReadLine(input).Split(' ');
            var args = parts.Skip(2).Select(int.Parse).ToArray();
            board.ReadEntity(parts, args);
        }

        return board;
    }

    private void ReadEntity(string[] parts, int[] args)
    {
        if (parts[1] == "TROOP")
        {
            Factories[args[2]].Arrivals[args[4]] += args[0] * args[3];

            return;
        }

        if (parts[1] == "BOMB")
        {
            Bombs.Add(new Bomb(args[1], args[2], args[3]));

            return;
        }

        if (parts[1] != "FACTORY")
        {
            return;
        }

        var factory = Factories[int.Parse(parts[0])];
        factory.Current = new Garrison(args[0], args[1]);
        factory.Production = args[2];
        factory.Disabled = args[3];
    }

    public string ChooseOrders(int limit)
    {
        var commands = new List<string>();
        AddOrders(commands, limit);

        return Format(commands);
    }

    public void AddOrders(List<string> commands, int limit, double minimum = 0)
    {
        while (commands.Count < limit && BestMove() is Move move && move.Priority >= minimum)
        {
            commands.Add(move.Commit());
        }
    }

    public static string Format(List<string> commands)
    {

        if (commands.Count == 0)
        {
            return "WAIT";
        }

        return string.Join(";", commands);
    }

    [return: MaybeNull]
    private Move BestMove()
    {
        var orders = new List<Move>();

        foreach (var source in Allies)
        {
            AddMoves(orders, source);
        }

        return orders.OrderByDescending(order => order.Priority).FirstOrDefault();
    }

    private void AddMoves(List<Move> orders, Factory source)
    {
        var spare = source.Available();

        if (spare == 0)
        {
            return;
        }

        foreach (var target in Factories.Where(factory => factory != source))
        {
            var route = new Route(source, target, Distances[source.Id, target.Id]);
            Consider(orders, route, spare);
        }
    }

    private void Consider(List<Move> orders, Route route, int spare)
    {
        var target = route.Target;
        if (target.Blast >= route.Arrival)
        {
            return;
        }

        var future = target.Forecast(route.Arrival);

        if (future.Owner == 1)
        {
            Reinforce(orders, route, spare);

            return;
        }

        if (future.Owner == 0 && target.Production == 0)
        {
            return;
        }

        var needed = target.RequiredAt(route.Arrival);

        if (needed > spare)
        {
            AddPartialAttack(orders, route, spare);

            return;
        }

        var priority = CapturePriority(route, future, needed);
        var amount = Math.Min(spare, needed + Math.Max(0, -future.Owner) * target.Production);

        orders.Add(new Move(route, amount, priority));
    }

    private static double CapturePriority(Route route, Garrison future, int needed)
    {
        var target = route.Target;
        var value = 1 + target.Production * 4.0;
        var cost = needed + route.Distance * 2.1;
        var priority = value / cost;

        if (target.Current.Owner == 1)
        {
            return priority + 2;
        }

        if (future.Owner == -1)
        {
            return priority * 1.85;
        }

        if (route.Distance > target.EnemyDistance + 1)
        {
            return priority * .25;
        }

        return priority;
    }

    private static void Reinforce(List<Move> orders, Route route, int spare)
    {
        var target = route.Target;
        var state = target.Forecast(route.Arrival);

        for (var turn = route.Arrival + 1; turn < target.Arrivals.Length && state.Owner == 1; turn++)
        {
            state = target.Step(state, turn);
        }

        if (state.Owner < 0 && state.Units <= spare)
        {
            orders.Add(new Move(route, state.Units, 3.0 - route.Distance * .05));
        }
    }

    private static void AddPartialAttack(List<Move> orders, Route route, int spare)
    {
        var target = route.Target;

        if (target.Current.Owner == 0 && route.Distance > target.EnemyDistance + 1)
        {
            return;
        }

        if (route.Source.Production < 3 && route.Source.EnemyDistance >= 4 && route.Source.Disabled == 0)
        {
            return;
        }

        var priority = .02 * (1 + target.Production) / (route.Distance + 1);
        orders.Add(new Move(route, spare, priority));
    }
}

public sealed record Bomb(int Source, int Target, int Remaining);

public sealed class Campaign
{
    private int Turn { get; set; }
    private int BombsLeft { get; set; } = 2;
    private int Home { get; set; }
    private int ThreatTurn { get; set; }

    public string Plan(Board board, int limit)
    {
        Turn++;
        var commands = new List<string>();
        Prepare(board);
        var target = BombTarget(board);

        if (target != null && limit > 1)
        {
            commands.Add(Launch(board, target));
        }

        board.AddOrders(commands, limit, .39);
        Upgrade(board, commands, limit);
        board.AddOrders(commands, limit);

        return Board.Format(commands);
    }

    private void Prepare(Board board)
    {
        if (Turn == 1 && board.Allies.Any())
        {
            Home = board.Allies.First().Id;
        }

        foreach (var factory in board.Factories)
        {
            factory.EnemyDistance = board.Enemies.Select(e => board.Distances[e.Id, factory.Id]).DefaultIfEmpty(21).Min();
        }

        foreach (var bomb in board.Bombs)
        {
            Track(board, bomb);
        }

        if (ThreatTurn >= Turn)
        {
            board.Factories[Home].Blast = ThreatTurn - Turn + 1;
        }
    }

    private void Track(Board board, Bomb bomb)
    {
        if (bomb.Target >= 0)
        {
            board.Factories[bomb.Target].Blast = bomb.Remaining;

            return;
        }

        if (Turn == 2)
        {
            ThreatTurn = Turn + board.Distances[bomb.Source, Home] - 1;
        }
    }

    [return: MaybeNull]
    private Factory BombTarget(Board board)
    {
        if (BombsLeft == 0 || !board.Allies.Any() || Turn > 192)
        {
            return null;
        }

        return board.Enemies
            .Where(factory => factory.Blast == 0 && factory.Disabled == 0)
            .Where(factory => WorthBombing(factory, board))
            .OrderByDescending(factory => factory.Production * 10 + factory.Current.Units - Distance(board, factory))
            .FirstOrDefault();
    }

    private bool WorthBombing(Factory target, Board board)
    {
        var distance = Distance(board, target);

        if (Turn == 1)
        {
            return target.Production > 0;
        }

        if (target.Forecast(distance + 1).Owner != -1 || distance > 8)
        {
            return false;
        }

        var important = target.Production == 3 || target.Current.Units >= 18;

        return important || Turn > 12 && target.Production >= 2;
    }

    private static int Distance(Board board, Factory target)
    {
        return board.Allies.Min(ally => board.Distances[ally.Id, target.Id]);
    }

    private string Launch(Board board, Factory target)
    {
        var source = board.Allies.OrderBy(ally => board.Distances[ally.Id, target.Id]).First();
        target.Blast = board.Distances[source.Id, target.Id] + 1;
        BombsLeft--;

        return $"BOMB {source.Id} {target.Id}";
    }

    private void Upgrade(Board board, List<string> commands, int limit)
    {
        if (Turn > 188)
        {
            return;
        }

        foreach (var factory in board.Allies.Where(CanUpgrade).Take(limit - commands.Count))
        {
            factory.Current = factory.Current with { Units = factory.Current.Units - 10 };
            factory.Production++;
            commands.Add($"INC {factory.Id}");
        }
    }

    private static bool CanUpgrade(Factory factory)
    {
        if (factory.Production == 3 || factory.Disabled > 0 || factory.Blast == 1)
        {
            return false;
        }

        var buffer = Math.Max(0, 4 - factory.EnemyDistance) * 2;

        return factory.Available() >= 10 + buffer;
    }
}
