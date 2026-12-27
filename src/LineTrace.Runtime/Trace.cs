using System.Runtime.CompilerServices;

namespace LineTrace;

public sealed class Frame
{
    internal Frame? Parent;
    internal int Line;
    internal bool Muted;
    internal readonly Dictionary<string, (object? Value, string Text)> Seen = new();
    internal Dictionary<string, string> Changes = new();
}

// The rewriter inserts calls to these methods into the student's compiled code.
// Each event is one line of tab-separated fields on the caller's pipe: "@line_started" and the line
// when a line is about to run, and "@variable_changed", the line, the name and the value for each
// variable that a line changed.
public static class Trace
{
    const int LineLimit = 10_000;

    // True when there is no caller, and once the line limit is reached. The inserted code checks it before it does anything.
    public static bool Off;

    static readonly TextWriter? Out = Open();
    static readonly ConditionalWeakTable<object, Frame> Resumable = new();
    static readonly object Lock = new();
    static readonly Frame Unused = new() { Muted = true };

    [ThreadStatic] static Frame? current;
    [ThreadStatic] static Frame? last;
    [ThreadStatic] internal static bool Formatting;
    static int lines;

    public static Frame Enter()
    {
        if (Off) return Unused;
        return new Frame { Parent = current, Muted = Formatting };
    }

    // A `seq { }` or `task { }` block runs as many calls to one object's MoveNext.
    // Keeping one frame per object stops every resume from reporting every variable again.
    public static Frame EnterFor(object stateMachine)
    {
        if (Off || Formatting) return Enter();
        var frame = Resumable.GetValue(stateMachine, _ => Enter());
        frame.Parent = current;
        return frame;
    }

    public static void Var<T>(Frame frame, string name, T value)
    {
        if (Off || frame.Muted || Formatting) return;
        var known = frame.Seen.TryGetValue(name, out var seen);
        // Turning a value into text is the slow part, so a value that can't have changed is left alone.
        if (known && Format.Unchanged(seen.Value, value)) return;
        var text = Format.Value(value);
        frame.Seen[name] = (value, text);
        if (!known || seen.Text != text) frame.Changes[name] = text;
    }

    // A variable that a closure shares with the function around it. The closure reports it
    // when the closure changes it, so the value it has when the closure starts is only noted.
    public static void Captured<T>(Frame frame, string name, T value)
    {
        if (Off || frame.Muted || Formatting) return;
        if (frame.Seen.ContainsKey(name)) Var(frame, name, value);
        else frame.Seen[name] = (value, Format.Value(value));
    }

    public static void Line(Frame frame, int line)
    {
        if (Off || frame.Muted || Formatting) return;
        current = frame;
        // Several statements on one line make one event.
        if (last == frame && frame.Line == line) return;
        lock (Lock)
        {
            if (++lines > LineLimit)
            {
                Off = true;
                Write("@lines_stopped", line.ToString());
                return;
            }
            // What the call's last line changed is sent before the next line is announced. Before a
            // call's first line there are only its parameters, which go with that first line.
            if (frame.Line != 0) WriteChanges(frame);
            frame.Line = line;
            last = frame;
            Write("@line_started", line.ToString());
            WriteChanges(frame);
        }
    }

    public static void Leave(Frame frame)
    {
        if (frame.Muted) return;
        current = frame.Parent;
        last = null;
        if (Off || frame.Changes.Count == 0) return;
        // What the call's last line changed is sent before the function returns.
        lock (Lock) WriteChanges(frame);
    }

    static void WriteChanges(Frame frame)
    {
        foreach (var (name, value) in frame.Changes) Write("@variable_changed", frame.Line.ToString(), name, value);
        frame.Changes.Clear();
    }

    static void Write(params string[] fields) => Out!.WriteLine(string.Join('\t', fields.Select(Escape)));

    // A tab or a new line inside a field would split it, so each is written as two characters.
    static string Escape(string field) =>
        field.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");

    // The interop layer in the student's program has the same pipe open, and each of the two
    // writes whole lines one at a time, so the caller reads calls and events in the order they happened.
    static TextWriter? Open()
    {
        var path = Environment.GetEnvironmentVariable("INTEROP_CALLS");
        if (path is null)
        {
            Off = true;
            return null;
        }
        return new StreamWriter(new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
    }
}
