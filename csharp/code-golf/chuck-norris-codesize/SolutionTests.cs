using System;
using System.Linq;
using NUnit.Framework;

[TestFixture]
public sealed class SolutionTests : GolfTests
{
    [TestCase("C", "0 0 00 0000 0 00")]
    [TestCase("CC", "0 0 00 0000 0 000 00 0000 0 00")]
    [TestCase(" ", "00 0 0 0 00 00000")]
    [TestCase("@", "0 0 00 000000")]
    [TestCase("\0", "00 0000000")]
    [TestCase("\u007f", "0 0000000")]
    public void EncodesSevenBitsPerCharacter(string message, string expected)
    {
        Assert.That(Play(message + "\n"), Is.EqualTo(expected));
    }

    [Test]
    public void PreservesAllBitsInLongMessage()
    {
        var message = new string(Enumerable.Range(0, 99).Select(i => (char)(32 + i % 95)).ToArray());
        var bits = string.Concat(message.Select(c => Convert.ToString(c, 2).PadLeft(7, '0')));
        var encoded = Play(message + "\n");
        var decoded = string.Concat(encoded.Split().Chunk(2).Select(Decode));

        Assert.That(decoded, Is.EqualTo(bits));
        Assert.That(encoded, Does.Match("^00? 0+( 00? 0+)*$"));
    }

    private static string Decode(string[] blocks)
    {
        var bit = '0';

        if (blocks[0] == "0")
        {
            bit = '1';
        }

        return new string(bit, blocks[1].Length);
    }

    [Test]
    public void KeepsCodeShort()
    {
        CheckLength(159);
    }
}
