using System;
using System.IO;
using NUnit.Framework;

[TestFixture]
[NonParallelizable]
public class SolutionTests
{
    [TestCase("0 10 RIGHT", "WAIT")]
    [TestCase("0 10 LEFT", "BLOCK")]
    [TestCase("0 98 RIGHT", "BLOCK")]
    [TestCase("0 98 LEFT", "WAIT")]
    [TestCase("0 20 RIGHT", "WAIT")]
    [TestCase("0 20 LEFT", "WAIT")]
    [TestCase("1 2 RIGHT", "BLOCK")]
    [TestCase("1 2 LEFT", "WAIT")]
    [TestCase("-1 -1 NONE", "WAIT")]
    public void DirectsTheLeaderTowardsTheElevatorOrExit(string turn, string action)
    {
        var input = $"2 100 200 1 0 10 0 1\n0 20\n{turn}\n";

        Assert.That(Play(input), Is.EqualTo(action + "\n"));
    }

    [Test]
    public void HandlesAnExitOnTheGroundFloor()
    {
        var input = "1 5 10 0 1 2 0 0\n0 3 RIGHT\n-1 -1 NONE\n0 3 LEFT\n";

        Assert.That(Play(input), Is.EqualTo("BLOCK\nWAIT\nWAIT\n"));
    }

    [Test]
    public void ReadsElevatorsInArbitraryOrder()
    {
        var input = "3 100 200 2 99 10 0 2\n1 42\n0 10\n0 2 RIGHT\n1 55 RIGHT\n2 55 RIGHT\n";

        Assert.That(Play(input), Is.EqualTo("WAIT\nBLOCK\nWAIT\n"));
    }

    [Test]
    public void DistinguishesSingleDigitFloorNumbersAndNumericPositions()
    {
        var input = "10 100 200 9 10 20 0 9\n0 0\n1 1\n2 2\n3 3\n4 4\n5 5\n6 6\n7 7\n8 8\n9 9 RIGHT\n1 9 RIGHT\n";

        Assert.That(Play(input), Is.EqualTo("WAIT\nBLOCK\n"));
    }

    [Test]
    public void KeepsTheSubmissionUnderTwoHundredCharacters()
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "../../..");
        var code = File.ReadAllText(Path.Combine(folder, "Solution.cs"));

        Assert.That(code.Length, Is.LessThan(200));
    }

    private static string Play(string input)
    {
        var originalInput = Console.In;
        var originalOutput = Console.Out;
        using var reader = new StringReader(input);
        using var writer = new StringWriter();

        try
        {
            Console.SetIn(reader);
            Console.SetOut(writer);
            var entry = typeof(SolutionTests).Assembly.EntryPoint!;
            entry.Invoke(null, [Array.Empty<string>()]);

            return writer.ToString().ReplaceLineEndings("\n");
        }
        finally
        {
            Console.SetIn(originalInput);
            Console.SetOut(originalOutput);
        }
    }
}
