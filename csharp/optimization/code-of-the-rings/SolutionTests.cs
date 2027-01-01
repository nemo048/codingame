using System;
using System.Linq;
using NUnit.Framework;

[TestFixture]
public sealed class SolutionTests
{
    [TestCase("+.+.", "AB")]
    [TestCase("+.>++.", "AB")]
    [TestCase("+>-[<.>-]", "AAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [TestCase("<-.>.<+.", "Z  ")]
    [TestCase("[+[.]-]+.", "A")]
    [TestCase("++[>+[.+]<-]", "ABCDEFGHIJKLMNOPQRSTUVWXYZABCDEFGHIJKLMNOPQRSTUVWXYZ")]
    public void InterpreterExecutesCommands(string code, string expected)
    {
        Assert.That(Interpreter.Run(code), Is.EqualTo(expected));
    }

    [TestCase("[")]
    [TestCase("]")]
    [TestCase("x")]
    public void InterpreterRejectsInvalidPrograms(string code)
    {
        Assert.Throws<FormatException>(() => Interpreter.Run(code));
    }

    [Test]
    public void InterpreterRejectsFourThousandExecutedCommands()
    {
        Assert.That(Interpreter.Run(new string('.', 3999)), Has.Length.EqualTo(3999));
        Assert.Throws<InvalidOperationException>(() => Interpreter.Run(new string('.', 4000)));
        Assert.Throws<InvalidOperationException>(() => Interpreter.Run("+[]"));
    }

    [TestCase("AB", 4)]
    [TestCase("AZ", 5)]
    [TestCase(" ", 1)]
    [TestCase(" A  Z ", 10)]
    [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZ", 5)]
    [TestCase("ZYXWVUTSRQPONMLKJIHGFEDCBA", 5)]
    [TestCase("A B C D E F G H I J K L M N O P Q R S T U V W X Y Z ", 10)]
    [TestCase("ABCDEFGHIJKLMNOPQR", 18)]
    public void EncodesShortPhrasesAndSequences(string phrase, int limit)
    {
        CheckProgram(phrase, limit);
    }

    [TestCase("A", 26, 9)]
    [TestCase("AB", 20, 23)]
    [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZA", 11, 25)]
    [TestCase("ZYXWVUTSRQPONMLKJIHGFEDCBA ", 12, 26)]
    [TestCase("Z", 500, 60)]
    public void CompressesRepeatedWords(string word, int count, int limit)
    {
        CheckProgram(string.Concat(Enumerable.Repeat(word, count)), limit);
    }

    [Test]
    public void HandlesMaximumLengthWithMixedPatterns()
    {
        var random = new Random(421);
        var phrase = new string(Enumerable.Range(0, 500)
            .Select(_ => Ring.Alphabet[random.Next(Ring.Alphabet.Length)]).ToArray());

        CheckProgram(phrase, 3999);
        CheckProgram("HELLO " + new string('M', 100) + "   " + phrase[109..], 3999);
    }

    [TestCase(" DMZ")]
    [TestCase("AZ")]
    [TestCase(" APKD WNG")]
    [TestCase(Ring.Alphabet)]
    public void FallbackStaysWithinBudget(string pattern)
    {
        var phrase = string.Concat(Enumerable.Repeat(pattern, 500))[..500];
        var code = Fallback.Encode(phrase);

        Assert.That(code, Does.Not.Contain("["));
        Assert.That(code.Length, Is.LessThan(4000));
        Assert.That(Interpreter.Run(code), Is.EqualTo(phrase));
    }

    private static void CheckProgram(string phrase, int limit)
    {
        var code = new Encoder(phrase).Encode();

        Assert.That(code.Length, Is.LessThanOrEqualTo(limit));
        Assert.That(Interpreter.Run(code), Is.EqualTo(phrase));
    }
}
