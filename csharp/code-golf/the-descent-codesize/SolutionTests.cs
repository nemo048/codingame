using System.IO;
using System.Linq;
using NUnit.Framework;

[TestFixture]
public sealed class SolutionTests : GolfTests
{
    private sealed class TurnReader(string input) : StringReader(input)
    {
        public override string ReadLine()
        {
            return base.ReadLine() ?? throw new EndOfStreamException();
        }
    }

    [TestCase("90000000", "0")]
    [TestCase("12345678", "7")]
    [TestCase("00222000", "2")]
    [TestCase("00001000", "4")]
    [TestCase("00000000", "0")]
    public void TargetsHighestMountain(string heights, string expected)
    {
        using var reader = new TurnReader(string.Join('\n', heights.ToCharArray()));

        Assert.That(Play(reader), Is.EqualTo(expected + "\n"));
    }

    [Test]
    public void RechecksAllHeightsEveryTurn()
    {
        var heights = "000000090200000000070000".Select(c => c.ToString());
        using var reader = new TurnReader(string.Join('\n', heights));

        Assert.That(Play(reader), Is.EqualTo("7\n1\n3\n"));
    }

    [Test]
    public void KeepsCodeShort()
    {
        CheckLength(107);
    }
}
