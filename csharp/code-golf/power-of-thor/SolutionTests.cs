using System.Linq;
using NUnit.Framework;

[TestFixture]
public sealed class SolutionTests : GolfTests
{
    [TestCase("3 8 3 6", "S S")]
    [TestCase("3 0 0 2", "NE NE E")]
    [TestCase("0 1 1 4", "NW N N")]
    [TestCase("39 17 37 16", "SE E")]
    [TestCase("0 17 2 16", "SW W")]
    [TestCase("0 0 2 0", "W W")]
    public void FollowsShortestRoute(string coordinates, string route)
    {
        var steps = route.Split();
        var input = string.Join('\n', Enumerable.Range(1, steps.Length).Reverse());

        Assert.That(Play($"{coordinates}\n{input}\n"), Is.EqualTo(string.Join('\n', steps) + "\n"));
    }

    [Test]
    public void CrossesEntireMap()
    {
        var input = string.Join('\n', Enumerable.Range(1, 39).Reverse());
        var route = string.Concat(Enumerable.Repeat("NW\n", 17).Concat(Enumerable.Repeat("W\n", 22)));

        Assert.That(Play($"0 0 39 17\n{input}\n"), Is.EqualTo(route));
    }

    [Test]
    public void KeepsCodeShort()
    {
        CheckLength(201);
    }
}
