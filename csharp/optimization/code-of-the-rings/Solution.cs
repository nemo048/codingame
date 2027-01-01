using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;

public static class Ring
{
    public const int Size = 30;
    public const string Alphabet = " ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    public static string Empty { get; } = new string(' ', Size);
    public static string[] Moves { get; } = Build(Size, '>', '<');
    public static string[] Changes { get; } = Build(Alphabet.Length, '+', '-');

    private static string[] Build(int size, char forward, char backward)
    {
        var codes = new string[size];

        for (var i = 0; i <= size / 2; i++)
        {
            codes[i] = new string(forward, i);
        }

        for (var i = size / 2 + 1; i < size; i++)
        {
            codes[i] = new string(backward, size - i);
        }

        return codes;
    }

    public static int Wrap(int position)
    {
        return (position + Size) % Size;
    }

    public static string Roll(char from, char to)
    {
        return Changes[(Alphabet.IndexOf(to) - Alphabet.IndexOf(from) + 27) % 27];
    }

    public static string Adjust(char from, char to)
    {
        var direct = Roll(from, to);
        var reset = Roll(' ', to);

        if (direct.Length > 3 + reset.Length)
        {
            return "[-]" + reset;
        }

        return direct;
    }

    public static string Replace(string cells, int position, char value)
    {
        return string.Create(Size, (cells, position, value), static (span, state) =>
        {
            state.cells.AsSpan(state.position).CopyTo(span);
            state.cells.AsSpan(0, state.position).CopyTo(span[(Size - state.position)..]);
            span[0] = state.value;
        });
    }
}

public sealed class Interpreter
{
    private int[] Cells { get; } = new int[Ring.Size];
    private StringBuilder Output { get; } = new();
    private int Position { get; set; }

    public static string Run(string code)
    {
        var jumps = Match(code);
        var machine = new Interpreter();
        var i = 0;

        for (var steps = 0; steps < 3999 && i < code.Length; steps++)
        {
            i = machine.Execute(code[i], i, jumps);
        }

        if (i < code.Length)
        {
            throw new InvalidOperationException("Action limit exceeded");
        }

        return machine.Output.ToString();
    }

    private int Execute(char command, int i, int[] jumps)
    {
        switch (command)
        {
            case '>': Position = (Position + 1) % 30; break;
            case '<': Position = (Position + 29) % 30; break;
            case '+': Cells[Position] = (Cells[Position] + 1) % 27; break;
            case '-': Cells[Position] = (Cells[Position] + 26) % 27; break;
            case '.': Output.Append(Ring.Alphabet[Cells[Position]]); break;
            case '[' when Cells[Position] == 0: return jumps[i] + 1;
            case ']' when Cells[Position] != 0: return jumps[i];
            case '[' or ']': break;
            default: throw new FormatException("Invalid command");
        }

        return i + 1;
    }

    private static int[] Match(string code)
    {
        var jumps = new int[code.Length];
        var stack = new Stack<int>();

        for (var i = 0; i < code.Length; i++)
        {
            Pair(code[i], i, (stack, jumps));
        }

        if (stack.Count != 0)
        {
            throw new FormatException("Missing closing bracket");
        }

        return jumps;
    }

    private static void Pair(char command, int i, (Stack<int> Stack, int[] Jumps) state)
    {
        if (command == '[')
        {
            state.Stack.Push(i);
        }

        if (command != ']')
        {
            return;
        }

        if (!state.Stack.TryPop(out var start))
        {
            throw new FormatException("Missing opening bracket");
        }

        state.Jumps[i] = start;
        state.Jumps[start] = i;
    }
}

public static class Fallback
{
    public static string Encode(string phrase)
    {
        return Enumerable.Range(0, 7)
            .Select(offset => Layout(phrase, offset))
            .OrderBy(code => code.Length)
            .First();
    }

    private static string Layout(string phrase, int offset)
    {
        var cells = Ring.Empty.ToCharArray();
        var head = 0;
        var code = new StringBuilder();

        foreach (var rune in phrase)
        {
            var zone = (Ring.Alphabet.IndexOf(rune) / 4 + offset) % 7;
            code.Append(Ring.Moves[Ring.Wrap(zone - head)]);
            code.Append(Ring.Roll(cells[zone], rune)).Append('.');
            head = zone;
            cells[head] = rune;
        }

        return code.ToString();
    }
}

public sealed class Plan
{
    public string Cells { get; }
    public int Length { get; }
    private Plan Previous { get; }
    private string Part { get; }

    public Plan()
    {
        Cells = Ring.Empty;
        Previous = this;
        Part = "";
    }

    public Plan(Plan previous, string cells, string part)
    {
        Cells = cells;
        Previous = previous;
        Part = part;
        Length = previous.Length + part.Length;
    }

    public string Program()
    {
        var result = new char[Length];

        for (var node = this; node.Length > 0; node = node.Previous)
        {
            node.Part.CopyTo(0, result, node.Previous.Length, node.Part.Length);
        }

        return new string(result);
    }
}

public sealed class Frontier
{
    private Dictionary<string, Plan> Paths { get; } = new();
    public int Best { get; private set; } = int.MaxValue / 2;

    public void Add(Plan previous, string cells, string part)
    {
        var cost = previous.Length + part.Length;

        if (cost > Best + 9 || Paths.TryGetValue(cells, out var saved) && saved.Length <= cost)
        {
            return;
        }

        Best = Math.Min(Best, cost);
        Paths[cells] = new Plan(previous, cells, part);
    }

    public Plan[] Select(int width)
    {
        var selected = Paths.Values.OrderBy(path => path.Length).Take(width).ToArray();
        Paths.Clear();

        return selected;
    }
}

public readonly record struct Pattern(string Word, int Count, int Copies)
{
    public int Length => Word.Length * Count * Copies;

    public static IEnumerable<Pattern> Find(string phrase, int start)
    {
        var limit = Math.Min(29, (phrase.Length - start) / 2);

        return Enumerable.Range(1, limit).SelectMany(length => Repeats(phrase, start, length));
    }

    private static IEnumerable<Pattern> Repeats(string phrase, int start, int length)
    {
        if (length > 1 && start > 0 && phrase[start - 1] == phrase[start + length - 1])
        {
            yield break;
        }

        var count = CountWords(phrase, start, length);

        if (count < 2 || count * length < 7)
        {
            yield break;
        }

        var word = phrase.Substring(start, length);

        if ((word + word).IndexOf(word, 1, StringComparison.Ordinal) < length)
        {
            yield break;
        }

        var copies = 1;

        if (length == 1)
        {
            copies = Math.Min(24, Math.Max(1, count / 3));
        }

        for (var i = 1; i <= copies; i++)
        {
            yield return new Pattern(word, Math.Min(26, count / i), i);
        }
    }

    public static int CountWords(string phrase, int start, int length)
    {
        var word = phrase.AsSpan(start, length);
        var count = 1;
        var index = start + length;

        while (index + length <= phrase.Length && word.SequenceEqual(phrase.AsSpan(index, length)))
        {
            count++;
            index += length;
        }

        return count;
    }

    public void Emit(Plan plan, int direction, Frontier output)
    {
        var cells = plan.Cells.ToCharArray();
        var setup = new StringBuilder();
        var move = Ring.Moves[Ring.Wrap(direction)];
        var back = new string(Ring.Moves[Ring.Wrap(-direction)][0], Word.Length);
        var head = 0;

        foreach (var letter in Word)
        {
            setup.Append(Ring.Adjust(cells[head], letter)).Append(move);
            cells[head] = letter;
            head = Ring.Wrap(head + direction);
        }

        var body = back + string.Concat(Enumerable.Repeat(new string('.', Copies) + move, Word.Length));
        var loop = Counter(cells[head], body, Count);
        var state = Ring.Replace(new string(cells), head, ' ');
        output.Add(plan, state, setup.Append(loop).ToString());
    }

    public static string Counter(char current, string body, int count)
    {
        var down = Ring.Adjust(current, Ring.Alphabet[count]);
        var up = Ring.Adjust(current, Ring.Alphabet[27 - count]);

        if (up.Length < down.Length)
        {
            return up + "[" + body + "+]";
        }

        return down + "[" + body + "-]";
    }
}

public readonly record struct AlphabetRun(string Word, int Stride, string Step)
{
    public static IEnumerable<AlphabetRun> Find(string phrase, int start)
    {
        return Enumerable.Range(1, 2).SelectMany(stride => Scan(phrase, start, stride));
    }

    private static IEnumerable<AlphabetRun> Scan(string phrase, int start, int stride)
    {
        if (start + 6 * stride > phrase.Length || phrase[start] == ' ')
        {
            yield break;
        }

        var step = Ring.Roll(phrase[start], phrase[start + stride]);

        if (step.Length != 1)
        {
            yield break;
        }

        var end = start + stride;

        while (end + stride <= phrase.Length && phrase[end] != ' ' &&
               Ring.Roll(phrase[end - stride], phrase[end]) == step &&
               (stride == 1 || phrase[start + 1] == phrase[end + 1]))
        {
            end += stride;
        }

        if (end - start >= 6 * stride)
        {
            yield return new AlphabetRun(phrase[start..end], stride, step);
        }
    }

    public void Emit(Plan plan, (string Phrase, int Start) input, Frontier[] layers)
    {
        var cells = plan.Cells.ToCharArray();
        var setup = Ring.Adjust(cells[0], Word[0]);
        var body = "." + Step;

        if (Stride == 2)
        {
            setup += ">" + Ring.Adjust(cells[1], Word[1]) + "<";
            cells[1] = Word[1];
            body += ">.<";
        }

        var next = Ring.Alphabet.IndexOf(Word[^Stride]) + 1;

        if (Step == "-")
        {
            next -= 2;
        }

        cells[0] = Ring.Alphabet[next % 27];
        var output = layers[input.Start + Word.Length];

        if (cells[0] == ' ')
        {
            output.Add(plan, new string(cells), setup + "[" + body + "]");
            EmitRepeated(plan, input, layers);

            return;
        }

        var loop = Pattern.Counter(cells[^1], ">" + body + "<", Word.Length / Stride);
        output.Add(plan, Ring.Replace(new string(cells), 29, ' '), setup + "<" + loop);
    }

    private void EmitRepeated(Plan plan, (string Phrase, int Start) input, Frontier[] layers)
    {
        if (Stride != 1)
        {
            return;
        }

        var limit = Math.Min(Word.Length + 3, (input.Phrase.Length - input.Start) / 2);

        for (var length = Word.Length; length <= limit; length++)
        {
            var count = Math.Min(26, Pattern.CountWords(input.Phrase, input.Start, length));
            var suffix = input.Phrase.Substring(input.Start + Word.Length, length - Word.Length);
            Repeat(plan, (count, suffix), layers[input.Start + length * count]);
        }
    }

    private void Repeat(Plan plan, (int Count, string Suffix) repeat, Frontier output)
    {
        if (repeat.Count < 2)
        {
            return;
        }

        var body = ">" + Ring.Roll(' ', Word[0]) + "[." + Step + "]";
        var rune = ' ';

        foreach (var letter in repeat.Suffix)
        {
            body += Ring.Roll(rune, letter) + ".";
            rune = letter;
        }

        body += Ring.Adjust(rune, ' ') + "<";
        var loop = Pattern.Counter(plan.Cells[^1], body, repeat.Count);
        var cells = Ring.Replace(plan.Cells, 0, ' ');
        output.Add(plan, Ring.Replace(cells, 29, ' '), Ring.Adjust(plan.Cells[0], ' ') + "<" + loop);
    }
}

public sealed class Encoder
{
    private string Phrase { get; }
    private Frontier[] Layers { get; }
    private Stopwatch Timer { get; } = Stopwatch.StartNew();

    public Encoder(string phrase)
    {
        Phrase = phrase;
        Layers = Enumerable.Range(0, phrase.Length + 1).Select(_ => new Frontier()).ToArray();
    }

    public string Encode()
    {
        var fallback = Fallback.Encode(Phrase);
        Layers[0].Add(new Plan(), Ring.Empty, "");

        for (var index = 0; index < Phrase.Length; index++)
        {
            Expand(index);
        }

        return Layers[^1].Select(40)
            .Where(path => path.Length < fallback.Length)
            .Select(path => path.Program())
            .FirstOrDefault(Valid) ?? fallback;
    }

    private bool Valid(string code)
    {
        try
        {
            return Interpreter.Run(code) == Phrase;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private void Expand(int index)
    {
        var width = 48;

        if (Timer.ElapsedMilliseconds > 1000)
        {
            width = 2;
        }

        var paths = Layers[index].Select(width);
        var next = Layers[index + 1];

        foreach (var plan in paths)
        {
            Letters(plan, Phrase[index], next);
        }

        if (Timer.ElapsedMilliseconds < 1200)
        {
            AddLoops(index, paths);
        }
    }

    private void AddLoops(int index, Plan[] paths)
    {
        foreach (var run in AlphabetRun.Find(Phrase, index))
        {
            AddRun(run, paths, index);
        }

        foreach (var pattern in Pattern.Find(Phrase, index))
        {
            AddPattern(pattern, paths, Layers[index + pattern.Length]);
        }
    }

    private void AddRun(AlphabetRun run, Plan[] paths, int index)
    {
        foreach (var plan in paths.Take(5))
        {
            run.Emit(plan, (Phrase, index), Layers);
        }
    }

    private static void AddPattern(Pattern pattern, Plan[] paths, Frontier output)
    {
        foreach (var plan in paths.Take(5))
        {
            pattern.Emit(plan, 1, output);
            pattern.Emit(plan, -1, output);
        }
    }

    private static void Letters(Plan plan, char letter, Frontier next)
    {
        Print(plan, letter, (next, 0));

        for (var i = 1; i < 15; i++)
        {
            Print(plan, letter, (next, i));
            Print(plan, letter, (next, Ring.Wrap(-i)));
        }

        Print(plan, letter, (next, 15));
    }

    private static void Print(Plan plan, char letter, (Frontier Next, int Position) target)
    {
        var (next, position) = target;
        var move = Ring.Moves[position];

        if (plan.Length + move.Length + 1 > next.Best + 4)
        {
            return;
        }

        var roll = Ring.Adjust(plan.Cells[position], letter);

        if (plan.Length + move.Length + roll.Length + 1 > next.Best + 4)
        {
            return;
        }

        var cells = Ring.Replace(plan.Cells, position, letter);
        next.Add(plan, cells, move + roll + ".");
    }
}

public static class Player
{
    public static void Main()
    {
        var phrase = Console.ReadLine() ?? "";
        Console.WriteLine(new Encoder(phrase).Encode());
    }
}
