using System.Linq;
using NUnit.Framework;

[TestFixture]
public sealed class SolutionTests : GolfTests
{
    [TestCase("5\n1 -2 -8 4 5\n", "1")]
    [TestCase("0\n", "0")]
    [TestCase("0\n\n", "0")]
    [TestCase("2\n-5 5\n", "5")]
    [TestCase("2\n5 -5\n", "5")]
    [TestCase("3\n1 -1 0\n", "0")]
    [TestCase("2\n-273 5526\n", "-273")]
    [TestCase("1\n5526\n", "5526")]
    public void FindsClosestTemperature(string input, string expected)
    {
        Assert.That(Play(input), Is.EqualTo(expected));
    }

    [Test]
    public void HandlesMaximumCount()
    {
        var input = string.Join(' ', Enumerable.Repeat(5526, 9998).Append(-1));

        Assert.That(Play($"9999\n{input}\n"), Is.EqualTo("-1"));
    }

    [Test]
    public void KeepsCodeShort()
    {
        CheckLength(127);
    }
}
