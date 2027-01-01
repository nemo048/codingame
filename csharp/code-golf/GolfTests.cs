using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;

[NonParallelizable]
public abstract class GolfTests
{
    protected static string Play(string input)
    {
        using var reader = new StringReader(input);

        return Play(reader);
    }

    protected static string Play(TextReader reader)
    {
        var originalInput = Console.In;
        var originalOutput = Console.Out;
        using var writer = new StringWriter();

        try
        {
            Console.SetIn(reader);
            Console.SetOut(writer);
            var entry = typeof(GolfTests).Assembly.EntryPoint!;
            entry.Invoke(null, [Array.Empty<string>()]);
        }
        catch (TargetInvocationException error) when (error.InnerException is EndOfStreamException)
        {
            return writer.ToString().ReplaceLineEndings("\n");
        }
        finally
        {
            Console.SetIn(originalInput);
            Console.SetOut(originalOutput);
        }

        return writer.ToString().ReplaceLineEndings("\n");
    }

    protected static void CheckLength(int limit)
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "../../..");
        var code = File.ReadAllText(Path.Combine(folder, "Solution.cs"));

        Assert.That(code.Length, Is.LessThanOrEqualTo(limit));
    }
}
