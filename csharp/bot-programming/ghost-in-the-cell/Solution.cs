using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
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

    public int UpgradeThreshold()
    {
        var buffer = Math.Max(0, 3 - EnemyDistance) * 2;

        return 10 + buffer;
    }

    public int Available()
    {
        var reserve = 0;

        for (var turn = Arrivals.Length - 1; turn >= 1; turn--)
        {
            reserve = BeforeBlast(turn, reserve);
            reserve = Math.Max(0, reserve - OutputAt(turn) - Arrivals[turn]);
        }

        return Math.Max(0, Current.Units - reserve);
    }

    private int BeforeBlast(int turn, int survivors)
    {
        if (turn != Blast || survivors == 0)
        {
            return survivors;
        }

        return Math.Max(survivors + 10, 2 * survivors - 1);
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
    public bool Investing { get; set; } = true;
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

        if (future.Owner == 0 && !WorthCapturing(route))
        {
            return;
        }

        if (future.Owner == -1 && !target.IsMine && AvoidLongAttack(route))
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
        var amount = Math.Min(spare, needed + CaptureSupport(target, future));

        orders.Add(new Move(route, amount, priority));
    }

    private bool AvoidLongAttack(Route route)
    {
        if (route.Distance <= 2)
        {
            return false;
        }

        return route.Distance > route.Source.EnemyDistance || SavesForUpgrade(route.Source);
    }

    private static int CaptureSupport(Factory target, Garrison future)
    {
        if (future.Owner != -1)
        {
            return 0;
        }

        return target.Production * 4 + 2;
    }

    private static bool WorthCapturing(Route route)
    {
        var target = route.Target;

        if (target.Production > 0)
        {
            return route.Distance <= target.EnemyDistance + 1;
        }

        var reachable = route.Distance <= target.EnemyDistance && route.Distance <= 7;
        var closerToFront = target.EnemyDistance < route.Source.EnemyDistance;

        return reachable && closerToFront && target.Current.Units == 0;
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

        if (target.Production == 0)
        {
            return .32 / route.Distance;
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

    private void AddPartialAttack(List<Move> orders, Route route, int spare)
    {
        var target = route.Target;

        var nearbyExpansion = target.Current.Owner == 0 && target.Production >= 2 && route.Distance <= 4;

        if (nearbyExpansion)
        {
            var expansion = .18 * target.Production / (route.Distance + 1);
            orders.Add(new Move(route, spare, expansion));

            return;
        }

        if (target.Current.Owner == 0 || route.Distance > 1 || SavesForUpgrade(route.Source))
        {
            return;
        }

        var priority = .012 * (1 + target.Production) / (route.Distance + 1);
        orders.Add(new Move(route, spare, priority));
    }

    private bool SavesForUpgrade(Factory source)
    {
        var safe = source.EnemyDistance >= 2 && source.Disabled == 0;
        var timeToUpgrade = source.Blast == 0 || source.Blast > 3;

        if (!Investing || !safe || !timeToUpgrade || source.Production >= 3)
        {
            return false;
        }

        if (source.Production > 0)
        {
            return true;
        }

        var future = source.Forecast(5);

        return future.Owner == 1 && future.Units >= source.UpgradeThreshold();
    }

    public void SupportProduction(List<string> commands, int limit)
    {
        if (!Investing)
        {
            return;
        }

        foreach (var source in Allies.OrderByDescending(factory => factory.EnemyDistance))
        {
            SendSupport(source, commands, limit);
        }
    }

    private void SendSupport(Factory source, List<string> commands, int limit)
    {
        if (commands.Count >= limit || SavesForUpgrade(source) || source.EnemyDistance < 3)
        {
            return;
        }

        var spare = source.Available();

        if (spare == 0)
        {
            return;
        }

        var best = Factories
            .Where(target => target != source && CanDevelop(target))
            .Select(target => new Route(source, target, Distances[source.Id, target.Id]))
            .Where(path => path.Distance <= 4)
            .Select(path => PlanSupport(path, spare))
            .OfType<Move>()
            .OrderByDescending(move => move.Priority)
            .FirstOrDefault();

        if (best != null)
        {
            commands.Add(best.Commit());
        }
    }

    private static bool CanDevelop(Factory target)
    {
        if (target.EnemyDistance < 3 || target.Blast > 0 || target.Production >= 3)
        {
            return false;
        }

        return target.IsMine || target.Current.Owner == 0 && target.Production == 0;
    }

    [return: MaybeNull]
    private static Move PlanSupport(Route path, int spare)
    {
        var target = path.Target;
        var future = target.Forecast(path.Arrival);

        if (future.Owner != 1 || target.Disabled > path.Arrival)
        {
            return null;
        }

        var projected = target.Forecast(5);
        var stock = Math.Max(future.Units, projected.Units - (5 - path.Arrival) * target.Production);
        var missing = target.UpgradeThreshold() - stock;
        var atRisk = projected.Owner != 1 || target.Forecast(6).Owner != 1;

        if (missing <= 0 || atRisk)
        {
            return null;
        }

        if (target.Production > 0 && missing > spare + target.Production * 2)
        {
            return null;
        }

        var priority = (1.0 + target.EnemyDistance) / (path.Distance + missing * .25);

        return new Move(path, Math.Min(spare, missing), priority);
    }

    public void ClaimCenter(List<string> commands, int limit)
    {
        if (commands.Count >= limit || !Enemies.Any() || Allies.Count() != 1)
        {
            return;
        }

        var source = Allies.Single();
        var spare = source.Available();

        if (spare < 7)
        {
            return;
        }

        var center = Factories
            .Where(factory => factory.Current.Owner == 0 && factory.Current.Units == 0)
            .Where(factory => Distances[source.Id, factory.Id] == factory.EnemyDistance)
            .OrderBy(factory => factory.EnemyDistance)
            .FirstOrDefault();

        if (center == null)
        {
            return;
        }

        var route = Approach(source, center);

        if (route.Distance <= 3)
        {
            commands.Add(new Move(route, spare, 0).Commit());
        }
    }

    private Route Approach(Factory source, Factory center)
    {
        var direct = new Route(source, center, Distances[source.Id, center.Id]);

        return Factories
            .Where(target => target != source && target != center && target.Current.Owner == 0)
            .Select(target => new Route(source, target, Distances[source.Id, target.Id]))
            .Where(path => path.Distance < path.Target.EnemyDistance)
            .Where(path => path.Target.Current.Units == 0 || path.Target.Forecast(path.Arrival).Owner == 1)
            .Where(path => path.Arrival + Distances[path.Target.Id, center.Id] < direct.Distance)
            .OrderBy(path => path.Arrival + Distances[path.Target.Id, center.Id])
            .ThenBy(path => Distances[path.Target.Id, center.Id])
            .FirstOrDefault() ?? direct;
    }

    public void ReinforceFront(List<string> commands, int limit)
    {
        foreach (var source in Allies.OrderByDescending(factory => factory.EnemyDistance))
        {
            SendReserve(source, commands, limit);
        }
    }

    private void SendReserve(Factory source, List<string> commands, int limit)
    {
        if (commands.Count >= limit || SavesForUpgrade(source))
        {
            return;
        }

        var units = source.Available();

        if (units == 0 || source.EnemyDistance <= 1)
        {
            return;
        }

        var relay = Factories
            .Where(target => target.EnemyDistance < source.EnemyDistance)
            .Select(target => new Route(source, target, Distances[source.Id, target.Id]))
            .Where(CanRelay)
            .OrderBy(route => route.Arrival + route.Target.EnemyDistance)
            .ThenBy(route => route.Target.EnemyDistance)
            .FirstOrDefault();

        if (relay != null)
        {
            commands.Add(new Move(relay, units, 0).Commit());
        }
    }

    private static bool CanRelay(Route path)
    {
        var target = path.Target;
        var travel = path.Arrival + target.EnemyDistance;
        var detour = travel > path.Source.EnemyDistance + 2;

        if (detour || target.Blast >= path.Arrival || target.EnemyDistance == 0)
        {
            return false;
        }

        return target.Forecast(path.Arrival).Owner == 1;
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
        while (commands.Count + 1 < limit && BombTarget(board) is Factory target)
        {
            commands.Add(Launch(board, target));
        }

        board.Investing = Turn <= 188;
        board.AddOrders(commands, limit, .39);

        if (Turn == 1)
        {
            board.AddOrders(commands, limit, .33);
            board.ClaimCenter(commands, limit);
        }

        Upgrade(board, commands, limit);
        board.SupportProduction(commands, limit);
        board.AddOrders(commands, limit, .025);
        board.ReinforceFront(commands, limit);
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

        return board.Factories
            .Where(factory => !factory.IsMine && factory.Blast == 0 && factory.Disabled == 0)
            .Where(factory => WorthBombing(factory, board))
            .OrderByDescending(factory => factory.Production * 10 + factory.Current.Units - Distance(board, factory))
            .FirstOrDefault();
    }

    private bool WorthBombing(Factory target, Board board)
    {
        var distance = Distance(board, target);

        if (Turn == 1)
        {
            return target.Current.Owner == -1 && target.Production == 3;
        }

        if (target.Forecast(distance + 1).Owner != -1 || distance > 11)
        {
            return false;
        }

        return target.Production >= 2 || target.Current.Units >= 18;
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
        var canExpand = board.Factories.Any(factory => factory.Current.Owner == 0 && factory.Production > 0);
        var openingDuel = Turn <= 2 && !canExpand && board.Enemies.Any();

        if (!board.Investing || openingDuel)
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

        return factory.Available() >= factory.UpgradeThreshold();
    }
}
