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
    public ReadOnlySpan<Point> Incoming => Zombies.AsSpan(0, Remaining);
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

    public void Play(Point target)
    {
        Resolve(target);
        MoveZombies();
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void Resolve(Point target)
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
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public void MoveZombies()
    {
        if (Finished)
        {
            return;
        }

        CheckVictims = false;

        for (var i = 0; i < Remaining; i++)
        {
            var zombie = Zombies[i];
            Zombies[i] = zombie.Towards(NearestHuman(zombie), 400);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public double Volley(Point position, int radius)
    {
        var count = 0;
        var squared = radius * radius;

        for (var i = 0; i < Remaining; i++)
        {
            count += Convert.ToInt32(position.DistanceSquared(Zombies[i]) <= squared);
        }

        return Score + Bonuses[count] * Alive * Alive;
    }

    public int ResidentDistanceSquared(Point zombie)
    {
        var minimum = int.MaxValue;

        for (var i = 0; i < Alive; i++)
        {
            minimum = Math.Min(minimum, zombie.DistanceSquared(Humans[i]));
        }

        return minimum;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public double FormationValue()
    {
        if (Finished)
        {
            return 0;
        }

        var proximity = 0.0;
        var dx = 0.0;
        var dy = 0.0;
        var squared = 0.0;

        for (var i = 0; i < Remaining; i++)
        {
            var zombie = Zombies[i];
            var distance = Ash.DistanceSquared(zombie);
            dx += zombie.X - Ash.X;
            dy += zombie.Y - Ash.Y;
            squared += distance;
            proximity += 1.0 / (1.0 + distance / 12000000.0);
        }

        var centerSquared = (dx * dx + dy * dy) / (Remaining * Remaining);
        var spread = Math.Sqrt(Math.Max(0, squared / Remaining - centerSquared));

        return Remaining + Math.Log(Alive) * 13 + proximity * 2.4 - spread * .005;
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

public sealed class ShotFinder
{
    private Simulation World { get; } = new Simulation();
    private Point Best { get; set; }
    private double Score { get; set; }
    private double Limit { get; set; }

    public Point Find(Simulation state)
    {
        World.Restore(state);
        Best = World.Ash;
        Score = World.Volley(Best, 2000);
        Limit = World.Volley(Best, 3002);

        for (var i = 0; i < World.Remaining && Score < Limit; i++)
        {
            Explore(i);
        }

        return Best;
    }

    private void Explore(int index)
    {
        var zombie = World.Incoming[index];
        var distance = World.Ash.DistanceSquared(zombie);

        if (distance < 1000 * 1000 || distance > 3000 * 3000)
        {
            return;
        }

        Check(World.Ash.Towards(zombie, 1000));
        Intersect(zombie, World.Ash, 1000);

        for (var i = 0; i < index && Score < Limit; i++)
        {
            Intersect(zombie, World.Incoming[i], 2000);
        }
    }

    private void Intersect(Point first, Point second, int radius)
    {
        var squared = first.DistanceSquared(second);
        var sum = 2000 + radius;

        if (squared == 0 || squared > sum * sum)
        {
            return;
        }

        var dx = second.X - first.X;
        var dy = second.Y - first.Y;
        var ratio = (squared + 4000000 - radius * radius) / (2.0 * squared);
        var height = Math.Sqrt(Math.Max(0, 4000000.0 / squared - ratio * ratio));
        var x = first.X + dx * ratio;
        var y = first.Y + dy * ratio;
        Round(x - dy * height, y + dx * height);
        Round(x + dy * height, y - dx * height);
    }

    private void Round(double x, double y)
    {
        var point = new Point((int)Math.Floor(x), (int)Math.Floor(y));

        if (point.DistanceSquared(World.Ash) > 1002 * 1002)
        {
            return;
        }

        Check(point.Offset(0, 0));
        Check(point.Offset(1, 0));
        Check(point.Offset(0, 1));
        Check(point.Offset(1, 1));
    }

    private void Check(Point position)
    {
        if (Score >= Limit || World.Ash.DistanceSquared(position) > 1000 * 1000)
        {
            return;
        }

        var score = World.Volley(position, 2000);

        if (score > Score)
        {
            Score = score;
            Best = position;
        }
    }
}

public readonly record struct Threat(Point Zombie, Point Target, int Distance)
{
    public static Threat Predict(Point zombie, Turn turn)
    {
        var target = turn.Ash;
        var distance = zombie.DistanceSquared(target);

        foreach (var resident in turn.Humans)
        {
            zombie.Consider(resident, ref target, ref distance);
        }

        return new Threat(zombie, target, distance);
    }

    public Point Intercept(Point ash, Route route)
    {
        var projected = Zombie.Towards(Target, route.Length * 400);

        var steps = 1;

        while (ash.DistanceSquared(projected) > ReachSquared(steps))
        {
            projected = projected.Towards(Target, 400);
            steps++;
        }

        for (var i = 0; i < steps; i++)
        {
            route.Targets[route.Length++] = projected;
            ash = ash.Towards(projected, 1000);
        }

        return ash;
    }

    private static int ReachSquared(int steps)
    {
        var reach = 2000 + steps * 1000;

        return reach * reach;
    }
}

public sealed class Interceptions
{
    private Threat[] Urgent { get; } = new Threat[6];
    public int Count { get; private set; }

    public void Prepare(Turn turn)
    {
        Count = 0;

        foreach (var zombie in turn.Incoming)
        {
            Insert(Threat.Predict(zombie, turn));
        }
    }

    private void Insert(Threat threat)
    {
        var index = 0;

        while (index < Count && Urgent[index].Distance <= threat.Distance)
        {
            index++;
        }

        if (index == Urgent.Length || Array.IndexOf(Urgent, threat, 0, index) >= 0)
        {
            return;
        }

        Count = Math.Min(Count + 1, Urgent.Length);
        Array.Copy(Urgent, index, Urgent, index + 1, Count - index - 1);
        Urgent[index] = threat;
    }

    public void Plan(Route route, Point ash, int order)
    {
        var first = order / (Count - 1);
        var second = order % (Count - 1);

        if (second >= first)
        {
            second++;
        }

        route.Prefix = 0;
        route.Length = 0;
        var position = Urgent[first].Intercept(ash, route);
        Urgent[second].Intercept(position, route);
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
    public int Peak { get; private set; }
    private double[] Points { get; } = new double[80];

    public void RecordReward(int step, double reward)
    {
        Points[step] = reward;

        if (step == 0 || reward > Points[Peak])
        {
            Peak = step;
        }
    }

    public Point Destination(int step)
    {
        return Positions[step].Towards(Targets[step], 1000);
    }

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

        for (var step = 0; step < Prefix; step++)
        {
            RecordReward(step, parent.Points[step]);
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

        if (Length == other.Length)
        {
            return Potential > other.Potential;
        }

        return Length < other.Length;
    }
}

public sealed class BranchPlan
{
    public Point[] Targets { get; } = new Point[80];
    public int Length { get; set; }
    public Simulation State { get; } = new Simulation();
    public double Merit { get; set; }

    public void Extend(BranchPlan parent, Point target)
    {
        Array.Copy(parent.Targets, Targets, parent.Length);
        Targets[parent.Length] = target;
        Length = parent.Length + 1;
    }
}

public sealed class Lure
{
    private Point[] Zombies { get; } = new Point[100];
    private int[] Ranges { get; } = new int[100];
    private int Count { get; set; }
    public Point Target { get; private set; }

    public void Prepare(Simulation state)
    {
        Count = 0;
        Target = state.Ash;
        var closest = 3050 * 3050;

        foreach (var zombie in state.Incoming)
        {
            closest = Track(state, zombie, closest);
        }
    }

    private int Track(Simulation state, Point zombie, int closest)
    {
        var distance = state.Ash.DistanceSquared(zombie);

        if (distance > 6000 * 6000)
        {
            return closest;
        }

        var range = state.ResidentDistanceSquared(zombie);
        if (range > 2000 * 2000)
        {
            Zombies[Count] = zombie;
            Ranges[Count] = range;
            Count++;
        }

        if (range <= 2050 * 2050 || distance <= range || distance >= closest)
        {
            return closest;
        }

        Target = zombie.Towards(state.Ash, 2040);

        return distance;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    public int Followers(Point ash)
    {
        var count = 0;

        for (var i = 0; i < Count; i++)
        {
            var distance = ash.DistanceSquared(Zombies[i]);
            count += Convert.ToInt32(distance > 4000000 && distance < Ranges[i]);
        }

        return count;
    }
}

public readonly record struct Behavior(int Sector, int Survivors, int Pursuit, int Remaining)
{
    public static Behavior Describe(Simulation state, int followers)
    {
        var sector = state.Ash.X / 1500 + state.Ash.Y / 1500 * 11;

        return new Behavior(sector, state.Alive, followers / 2, state.Remaining / 3);
    }
}

public sealed class Formation
{
    private static int Width => 28;
    private static int CompactWidth => 12;
    private int Capacity { get; set; }
    private int Spacing { get; set; }
    public bool Herding { get; set; }
    private ShotFinder Precision { get; } = new ShotFinder();
    private Lure Crowd { get; } = new Lure();
    private Behavior[] Cells { get; } = new Behavior[Width];
    private Point[] Endpoints { get; } = new Point[Width];
    private BranchPlan[] Current { get; set; } = CreateBeam();
    private BranchPlan[] Next { get; set; } = CreateBeam();
    private BranchPlan Trial { get; set; } = new BranchPlan();
    private int Count { get; set; }
    private Point[] WideDirections { get; } = CreateDirections(12, 1000);
    private Point[] FineDirections { get; } = CreateDirections(16, 1000);
    private Point[] Directions { get; set; } = Array.Empty<Point>();
    private Point[] Shots { get; } = CreateDirections(48, 999);
    public BranchPlan Best { get; } = new BranchPlan();

    private static BranchPlan[] CreateBeam()
    {
        var beam = new BranchPlan[Width];

        for (var i = 0; i < beam.Length; i++)
        {
            beam[i] = new BranchPlan();
        }

        return beam;
    }

    private static Point[] CreateDirections(int count, int radius)
    {
        var directions = new Point[count + 1];

        for (var i = 0; i < directions.Length - 1; i++)
        {
            var angle = i * Math.PI * 2 / count;
            directions[i] = new Point((int)(radius * Math.Cos(angle)), (int)(radius * Math.Sin(angle)));
        }

        return directions;
    }

    public void Search(Turn turn, Stopwatch timer, int deadline = 50)
    {
        Configure(turn.Incoming.Length);
        Current[0].State.Reset(turn);
        Current[0].Length = 0;
        Best.Length = 0;
        Best.Merit = 0;
        var size = 1;

        for (var depth = 0; depth < 42 && size > 0 && timer.ElapsedMilliseconds < deadline; depth++)
        {
            size = Expand(size);
        }
    }

    private void Configure(int zombies)
    {
        Capacity = CompactWidth;
        Spacing = 750;
        Directions = FineDirections;

        if (!Herding && zombies >= 2 * CompactWidth)
        {
            Capacity = Width;
            Spacing = 900;
            Directions = WideDirections;
        }
    }

    private int Expand(int size)
    {
        Count = 0;

        for (var i = 0; i < size; i++)
        {
            Branch(Current[i]);
        }

        (Current, Next) = (Next, Current);

        for (var i = 0; i < Count; i++)
        {
            Current[i].State.MoveZombies();
        }

        return Count;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Branch(BranchPlan path)
    {
        var ash = path.State.Ash;

        if (Herding)
        {
            Crowd.Prepare(path.State);
        }

        if (Herding && Crowd.Target != ash)
        {
            Consider(path, Crowd.Target);
        }

        foreach (var direction in Directions)
        {
            var target = ash.Offset(direction.X, direction.Y);
            Consider(path, target);
        }

        if (path.State.Volley(ash, 3002) > Best.Merit)
        {
            Aim(path);
        }
    }

    private void Aim(BranchPlan path)
    {
        var ash = path.State.Ash;

        if (Herding && path.State.Remaining <= 32)
        {
            TryShot(path, Precision.Find(path.State));

            return;
        }

        foreach (var direction in Shots)
        {
            var target = ash.Offset(direction.X, direction.Y);
            TryShot(path, target);
        }
    }

    private void TryShot(BranchPlan path, Point target)
    {
        if (path.State.Volley(target, 2000) <= Best.Merit)
        {
            return;
        }

        Trial.State.Restore(path.State);
        Trial.State.Resolve(target);
        Remember(path, target);
    }

    private void Remember(BranchPlan parent, Point target)
    {
        if (Trial.State.Score > Best.Merit)
        {
            Best.Merit = Trial.State.Score;
            Best.Extend(parent, target);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Consider(BranchPlan parent, Point target)
    {
        var world = Trial.State;
        world.Restore(parent.State);
        world.Resolve(target);

        Remember(parent, target);

        if (world.Finished || world.Remaining < 4 || world.Maximum <= Best.Merit)
        {
            return;
        }

        Trial.Merit = world.FormationValue();

        var behavior = default(Behavior);

        if (Herding)
        {
            var followers = Crowd.Followers(world.Ash);
            Trial.Merit += followers * 0.25;
            behavior = Behavior.Describe(world, followers);
        }

        var index = Slot(world.Ash, behavior);

        if (index >= 0)
        {
            Endpoints[index] = world.Ash;
            Cells[index] = behavior;
            Trial.Extend(parent, target);
            (Trial, Next[index]) = (Next[index], Trial);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int Slot(Point ash, Behavior behavior)
    {
        var neighbor = FindNeighbor(ash, behavior);

        if (neighbor >= 0 && neighbor < Count)
        {
            return Prefer(neighbor);
        }

        if (Count < Capacity)
        {
            return Count++;
        }

        var worst = 0;

        for (var i = 1; i < Count; i++)
        {
            worst = WeakerIndex(worst, i);
        }

        return Prefer(worst);
    }

    private int WeakerIndex(int first, int second)
    {
        if (Next[first].Merit <= Next[second].Merit)
        {
            return first;
        }

        return second;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private int FindNeighbor(Point ash, Behavior behavior)
    {
        if (Herding)
        {
            return Array.IndexOf(Cells, behavior, 0, Count);
        }

        var index = 0;

        while (index < Count && Endpoints[index].DistanceSquared(ash) >= Spacing * Spacing)
        {
            index++;
        }

        return index;
    }

    private int Prefer(int index)
    {
        if (Next[index].Merit < Trial.Merit)
        {
            return index;
        }

        return -1;
    }
}

public sealed class Planner
{
    private static int BeamDeadline => 52;
    private Interceptions Orders { get; } = new Interceptions();
    private ShotFinder Aim { get; } = new ShotFinder();
    private Formation Wave { get; } = new Formation();
    private Random Seeds { get; } = new Random(157);
    private Random Random { get; set; } = Random.Shared;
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
        Random = new Random(Seeds.Next());
        ContinueRoutes(turn, timer);
        SeedRoutes(turn, timer);

        if (turn.Incoming.Length >= 8 && Searching(timer))
        {
            TryFormation(turn, timer, false);
        }

        if (turn.Incoming.Length >= 2 && Searching(timer))
        {
            ImproveShot(turn, 0);
            TryOrders(turn, timer);
        }

        if (Leaders[0].Peak > 0 && Searching(timer))
        {
            ImproveShot(turn, Leaders[0].Peak);
        }

        Refine(turn, timer);

        if (turn.Incoming.Length >= 8)
        {
            TryFormation(turn, timer, true);
        }

        return Leaders[0].Targets[0];
    }

    private void Refine(Turn turn, Stopwatch timer)
    {
        var attempts = 192;

        if (turn.Incoming.Length < 8)
        {
            var pairs = turn.Incoming.Length * turn.Humans.Length;
            attempts = Math.Min(4096, 65536 / pairs);
        }

        for (var i = 0; i < attempts && Searching(timer); i++)
        {
            Propose(turn);
            Evaluate(turn);
        }
    }

    private void ContinueRoutes(Turn turn, Stopwatch timer)
    {
        var previous = Math.Max(1, Count);
        Count = 0;
        Parent = 0;

        Candidate.Copy(Leaders[0], 1);
        Evaluate(turn);

        for (var i = 1; i < previous && Searching(timer); i++)
        {
            Candidate.Copy(Leaders[i], 1);
            Evaluate(turn);
        }
    }

    private void SeedRoutes(Turn turn, Stopwatch timer)
    {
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
    }

    private void TryOrders(Turn turn, Stopwatch timer)
    {
        Orders.Prepare(turn);
        var pairs = Orders.Count * (Orders.Count - 1);

        for (var i = 0; i < pairs && Searching(timer); i++)
        {
            Orders.Plan(Candidate, turn.Ash, i);
            Evaluate(turn, true);
        }
    }

    private void ImproveShot(Turn turn, int step)
    {
        var source = Leaders[0];
        World.Reset(turn);

        for (var i = 0; i < step; i++)
        {
            World.Play(source.Targets[i]);
        }

        if (World.Volley(World.Ash, 3002) <= source.Score)
        {
            return;
        }

        var target = Aim.Find(World);

        if (World.Volley(target, 2000) <= source.Score)
        {
            return;
        }

        Candidate.Copy(source, 0);
        Candidate.Targets[step] = target;
        Candidate.Length = step + 1;
        Evaluate(turn);
    }

    private void TryFormation(Turn turn, Stopwatch timer, bool herding)
    {
        var deadline = BeamDeadline;

        if (herding)
        {
            deadline = 68;
        }

        if (timer.ElapsedMilliseconds >= deadline || !Searching(timer))
        {
            return;
        }

        Wave.Herding = herding;
        Wave.Search(turn, timer, deadline);

        if (Wave.Best.Length == 0 || (herding && Wave.Best.Merit <= Leaders[0].Score))
        {
            return;
        }

        Candidate.Prefix = 0;
        Candidate.Length = Wave.Best.Length;
        Array.Copy(Wave.Best.Targets, Candidate.Targets, Candidate.Length);
        Evaluate(turn);
    }

    private bool Searching(Stopwatch timer)
    {
        return Leaders[0].Score < Bound && timer.ElapsedMilliseconds < 72;
    }

    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private void Evaluate(Turn turn, bool challengeOnly = false)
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

        if (!challengeOnly || Candidate.BetterThan(Leaders[0]))
        {
            Rank();
        }
    }

    private void Advance(int step)
    {
        if (step >= Candidate.Length)
        {
            Candidate.Targets[step] = World.NearestZombie();
        }

        Candidate.Record(World, step);
        var previous = World.Score;
        World.Play(Candidate.Targets[step]);
        Candidate.RecordReward(step, World.Score - previous);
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

        if (turn.Incoming.Length >= 8 && Leaders[0].Potential > 0 && Random.Next(3) == 0)
        {
            RefineVolley();

            return;
        }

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

    private void RefineVolley()
    {
        var source = Leaders[0];
        Candidate.Copy(source, 0);
        var start = Random.Next(source.Peak + 1);

        if (Random.Next(2) == 0)
        {
            start = Math.Max(0, source.Peak - Random.Next(4));
        }

        var radius = Random.Next(50, 1200);
        var dx = Random.Next(-radius, radius + 1);
        var dy = Random.Next(-radius, radius + 1);
        var end = Math.Min(source.Peak + 1, start + Random.Next(1, 5));
        Candidate.Prefix = start / 4 * 4;

        for (var i = start; i < end; i++)
        {
            Candidate.Targets[i] = source.Destination(i).Offset(dx, dy);
        }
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
