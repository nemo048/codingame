using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class FuelBoundsTests
{
    [TestCaseSource(typeof(SolutionTests), nameof(SolutionTests.Flights))]
    public void ExcludesOneMoreLitreOnTheOpenMap(string state, int map, int reserve)
    {
        var ship = Ship.Read(state);
        var terrain = SolutionTests.ReadTerrain(map);
        var budget = ship.Fuel - reserve - 1;
        var commands = Guidance.Find(ship, terrain);
        Assert.That(ship.Speed.Y, Is.Zero);
        Assert.That(ship.Engine.Power, Is.Zero);
        Assert.That(commands.Sum(action => action.Power), Is.EqualTo(budget + 1));
        var control = new FuelBound(ship, terrain, commands.Length);

        if (map == 4)
        {
            var crossing = CrossingTime(ship, commands);
            control.RequireRidgeCrossing(crossing, crossing);
        }

        Assert.That(control.Solve(budget + 1), Is.LessThanOrEqualTo(budget + 1.00001));
        var drop = ship.Position.Y - terrain.Height;
        var first = (int)Math.Ceiling(Math.Sqrt(2 * drop / 3.711));
        var last = (int)Math.Floor((budget + 40.5) / 3.711);
        var minimum = double.PositiveInfinity;
        Assert.That(first, Is.InRange(6, last));

        for (var duration = first; duration <= last; duration++)
        {
            var model = new FuelBound(ship, terrain, duration);
            var result = LowerBound(model, budget, map);
            minimum = Math.Min(minimum, result);
            Assert.That(double.IsFinite(result), Is.True);
            Assert.That(result, Is.GreaterThan(budget + .001), $"Duration {duration}");
        }

        TestContext.WriteLine($"Checked {first}–{last} s, lower bound {minimum:F6} L, budget {budget} L.");
    }

    private static double CrossingTime(Ship ship, Command[] commands)
    {
        var second = 0;
        var previous = ship;

        while (ship.Position.X < 3500)
        {
            previous = ship;
            ship = ship.Fly(commands[second++]);
        }

        var fraction = (3500 - previous.Position.X) / (ship.Position.X - previous.Position.X);

        return second - 1 + fraction;
    }

    private static double LowerBound(FuelBound model, int budget, int map)
    {
        var direct = model.Solve(budget);

        if (direct > budget + .001 || map != 4)
        {
            return direct;
        }

        Assert.That(model.Duration, Is.InRange(59, 74));
        var intervals = new Stack<(double Left, double Right)>();
        intervals.Push((20, model.Duration - 38));
        var minimum = double.PositiveInfinity;

        while (intervals.TryPop(out var interval))
        {
            var branch = new FuelBound(model.Initial, model.Map, model.Duration);
            branch.RequireRidgeCrossing(interval.Left, interval.Right);
            var bound = branch.Solve(budget);
            var cost = Refine(intervals, interval, (bound, budget));
            minimum = Math.Min(minimum, cost);
        }

        return minimum;
    }

    private static double Refine(Stack<(double, double)> intervals, (double Left, double Right) range,
        (double Bound, int Budget) result)
    {
        if (result.Bound > result.Budget + .001 || range.Right - range.Left <= .0001)
        {
            return result.Bound;
        }

        var middle = (range.Left + range.Right) / 2;
        intervals.Push((range.Left, middle));
        intervals.Push((middle, range.Right));

        return double.PositiveInfinity;
    }
}

internal sealed class FuelBound
{
    public Ship Initial { get; }
    public Terrain Map { get; }
    public int Duration { get; }
    private List<Constraint> Requirements { get; } = new();
    private double[] Minimum { get; }
    private double[] Maximum { get; }
    private int[,] Parents { get; }
    private Point[] Directions { get; }
    private int[] Powers { get; }

    public FuelBound(Ship ship, Terrain map, int duration)
    {
        Initial = ship;
        Duration = duration;
        Map = map;
        Minimum = new double[duration];
        Maximum = new double[duration];
        Directions = new Point[duration];
        Parents = new int[duration, 5];
        Powers = new int[duration];
    }

    private void Initialize()
    {
        for (var i = 0; i < Duration; i++)
        {
            var limit = 15 * (i + 1);
            var range = Math.Min(90, 15 * (Duration - i - 1));
            Minimum[i] = Math.Max(-range, Initial.Engine.Angle - limit) * Math.PI / 180;
            Maximum[i] = Math.Min(range, Initial.Engine.Angle + limit) * Math.PI / 180;
        }
    }

    private void RequireLanding()
    {
        var n = Duration;
        var x = Initial.Position.X + n * Initial.Speed.X;
        var drop = Initial.Position.Y - Map.Height;
        var height = drop - 3.711 * n * n / 2;
        var previous = drop - 3.711 * (n - 1) * (n - 1) / 2;
        var v = Initial.Speed.X;
        Add(new Point(1, 0), i => 1, 20.5 + v);
        Add(new Point(-1, 0), i => 1, 20.5 - v);
        Add(new Point(0, 1), i => 1, 40.5 - 3.711 * n);
        Add(new Point(0, -1), i => n - i - .5, -height);
        Add(new Point(0, 1), i => Math.Max(0, n - i - 1.5), previous + .5);
        var minDrop = 40.5 - 3.711 / 2 - 1;
        var maxDrop = 40.5 + (4 - 3.711) / 2 + 1;
        var k = 20.5 / minDrop;
        var drift = k * (.5 - height + 40.5 - 3.711 * n);
        var continuation = new Point(0, k);
        AddPosition(new Point(1, -k), continuation, x - Map.Left + .5 + drift);
        AddPosition(new Point(-1, -k), continuation, Map.Right + .5 - x + drift);
        var slope = 20.5 / maxDrop;
        var rightMargin = Map.Right + 21 - x + v + slope * (height + .5);
        AddPosition(new Point(-1, slope), new Point(1, 0), rightMargin);
    }

    private void AddPosition(Point position, Point velocity, double offset)
    {
        var factors = Enumerable.Range(0, Duration).Select(i => Duration - i - .5).ToArray();
        Requirements.Add(new Constraint(position, factors, offset) { Velocity = velocity });
    }

    public void RequireRidgeCrossing(double low, double high)
    {
        Assert.That(Map.Ground[3500], Is.EqualTo(2000));
        var x = Initial.Position.X + high * Initial.Speed.X;
        var y = Initial.Position.Y - 3.711 * low * low / 2;
        Add(new Point(1, 0), i => Weight(high, i), x - 3499.5);
        Add(new Point(0, 1), i => Weight(low, i), y - 1999.5 - 1.8555 * (low % 1) * (1 - low % 1));
    }

    private static double Weight(double time, int i)
    {
        var amount = Math.Max(0, time - i);

        return Math.Max(amount / 2, amount - .5);
    }

    private void Add(Point direction, Func<int, double> weight, double offset)
    {
        var factors = Enumerable.Range(0, Duration).Select(weight).ToArray();
        Requirements.Add(new Constraint(direction, factors, offset));
    }

    public double Solve(int budget)
    {
        Initialize();
        RequireLanding();
        var problem = new DualProgram(Requirements.Count + 1);
        var best = double.NegativeInfinity;
        var prices = new double[Requirements.Count + 1];

        var converged = false;

        for (var pass = 0; pass < 160 && !converged && best <= budget + .01; pass++)
        {
            var cut = Optimize(prices);
            var lower = cut.Fuel - Dot(cut.Slack, prices);
            Assert.That(double.IsFinite(lower), Is.True);
            best = Math.Max(best, lower);

            converged = pass > 0 && prices[0] - best < 1e-6;

            cut.Slack[0] = 1;
            problem.Add(cut.Slack, cut.Fuel);
            prices = problem.Prices();
        }

        return best;
    }

    private static double Dot(double[] x, double[] y)
    {
        var result = 0.0;

        for (var i = 1; i < x.Length; i++)
        {
            result += x[i] * y[i];
        }

        return result;
    }

    private (double[] Slack, int Fuel) Optimize(double[] prices)
    {
        var costs = Enumerable.Repeat(double.PositiveInfinity, 5).ToArray();
        costs[0] = 0;
        var next = new double[costs.Length];

        for (var i = 0; i < Duration; i++)
        {
            var value = BestDirection(prices, i);
            Advance(i, value, (costs, next));
            (next, costs) = (costs, next);
        }

        var power = Array.IndexOf(costs, costs.Min());

        for (var i = Duration - 1; i >= 0; i--)
        {
            Powers[i] = power;
            power = Parents[i, power];
        }

        var slack = new double[Requirements.Count + 1];

        for (var j = 0; j < Requirements.Count; j++)
        {
            slack[j + 1] = Evaluate(Requirements[j]);
        }

        return (slack, Powers.Sum());
    }

    private double Evaluate(Constraint constraint)
    {
        var total = constraint.Offset;
        var axis = constraint.Axis;

        for (var i = 0; i < Duration; i++)
        {
            var unit = Directions[i];
            total += Powers[i] * (constraint.Velocity.X * unit.X + constraint.Velocity.Y * unit.Y);
            total += constraint.Factors[i] * Powers[i] * (axis.X * unit.X + axis.Y * unit.Y);
        }

        return total;
    }

    private double BestDirection(double[] prices, int i)
    {
        var x = 0.0;
        var y = 0.0;

        for (var j = 0; j < Requirements.Count; j++)
        {
            var constraint = Requirements[j];
            var weight = prices[j + 1] * constraint.Factors[i];
            x += constraint.Axis.X * weight + constraint.Velocity.X * prices[j + 1];
            y += constraint.Axis.Y * weight + constraint.Velocity.Y * prices[j + 1];
        }

        var angle = Math.Clamp(Math.Atan2(-x, y), Minimum[i], Maximum[i]);
        var value = Value(angle, x, y);
        var left = Value(Minimum[i], x, y);
        var right = Value(Maximum[i], x, y);

        if (left > value || right > value)
        {
            angle = Maximum[i];
        }

        if (left > value && left > right)
        {
            angle = Minimum[i];
        }

        Directions[i] = new Point(-Math.Sin(angle), Math.Cos(angle));

        return 1 - Value(angle, x, y);
    }

    private static double Value(double angle, double x, double y)
    {
        return y * Math.Cos(angle) - x * Math.Sin(angle);
    }

    private void Advance(int i, double value, (double[] Costs, double[] Next) step)
    {
        for (var p = 0; p <= 4; p++)
        {
            var a = Math.Max(0, p - 1);
            var b = Math.Min(4, p + 1);
            var min = Math.Min(step.Costs[p], Math.Min(step.Costs[a], step.Costs[b]));
            Parents[i, p] = Array.IndexOf(step.Costs, min, a, b - a + 1);
            step.Next[p] = min + p * value;
        }
    }

    private record Constraint(Point Axis, double[] Factors, double Offset)
    {
        public Point Velocity { get; init; }
    }
}

internal sealed class DualProgram
{
    private int Dimension { get; }
    private List<double[]> Cuts { get; } = new();

    public DualProgram(int dimension)
    {
        Dimension = dimension;
    }

    public void Add(double[] coefficients, double bound)
    {
        Cuts.Add(coefficients.Append(bound).ToArray());
    }

    public double[] Prices()
    {
        var rows = Cuts.Select(c => (double[])c.Clone()).ToList();

        for (var j = 0; j < Dimension; j++)
        {
            var row = new double[Dimension + 1];
            row[j] = 1;
            row[Dimension] = 5000;
            rows.Add(row);
        }

        var basic = Enumerable.Range(Dimension, rows.Count).ToArray();
        var free = Enumerable.Range(0, Dimension).ToArray();
        var objective = new double[Dimension + 1];
        objective[0] = 1;

        for (var i = 0; i < 500 && objective.Take(Dimension).Max() > 1e-8; i++)
        {
            var entering = Array.IndexOf(objective, objective.Take(Dimension).Max());
            var leaving = Exit(rows, entering);
            Pivot(rows, objective, (leaving, entering));
            (basic[leaving], free[entering]) = (free[entering], basic[leaving]);
        }

        return Extract(rows, basic);
    }

    private double[] Extract(List<double[]> rows, int[] basic)
    {
        var result = new double[Dimension];

        for (var i = 0; i < Dimension; i++)
        {
            result[i] = Read(rows, Array.IndexOf(basic, i));
        }

        return result;
    }

    private double Read(List<double[]> rows, int index)
    {
        if (index < 0)
        {
            return 0;
        }

        return Math.Clamp(rows[index][Dimension], 0, 5000);
    }

    private int Exit(List<double[]> rows, int j)
    {
        return Enumerable.Range(0, rows.Count).MinBy(i => Ratio(rows[i], j));
    }

    private double Ratio(double[] row, int j)
    {
        if (row[j] <= 1e-10)
        {
            return double.PositiveInfinity;
        }

        return Math.Max(0, row[Dimension]) / row[j];
    }

    private void Pivot(List<double[]> rows, double[] objective, (int I, int J) cell)
    {
        var pivot = rows[cell.I];
        var factor = 1 / pivot[cell.J];
        pivot[cell.J] = 1;

        for (var k = 0; k <= Dimension; k++)
        {
            pivot[k] *= factor;
        }

        Subtract(objective, pivot, cell.J);

        foreach (var row in rows.Where(row => row != pivot))
        {
            Subtract(row, pivot, cell.J);
        }
    }

    private static void Subtract(double[] row, double[] pivot, int j)
    {
        var value = row[j];
        row[j] = 0;

        for (var k = 0; k < row.Length; k++)
        {
            row[k] -= value * pivot[k];
        }
    }
}
