using System.Runtime.CompilerServices;
using System.Text;

namespace LineTrace;

public sealed class Frame
{
    internal Frame? Parent;
    internal int Depth;
    internal int Line;
    internal bool Muted;
    internal readonly Dictionary<string, (object? Value, string Text)> Seen = new();
    internal Dictionary<string, string> Changes = new();
}

// The rewriter inserts calls to these methods into the student's compiled code.
// Each line is written to the caller's pipe as it starts, with the variables changed
// since the last line of the same method call.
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
        var parent = current;
        return new Frame { Parent = parent, Depth = parent is null ? 0 : parent.Depth + 1, Muted = Formatting };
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
                Out!.WriteLine($"@lines_stopped\t{line}");
                return;
            }
            frame.Line = line;
            last = frame;
            Write("line", frame);
        }
    }

    public static void Leave(Frame frame)
    {
        if (frame.Muted) return;
        current = frame.Parent;
        last = null;
        if (Off || frame.Changes.Count == 0) return;
        // No later line of this call can carry what its last line changed.
        lock (Lock) Write("variables", frame);
    }

    static void Write(string type, Frame frame)
    {
        var text = new StringBuilder($"@{type}\t{frame.Line}\t{{\"depth\":{frame.Depth}");
        if (frame.Changes.Count > 0)
        {
            text.Append(",\"variables\":{").AppendJoin(',', frame.Changes.Select(v => $"{Format.Json(v.Key)}:{Format.Json(v.Value)}")).Append('}');
            frame.Changes.Clear();
        }
        Out!.WriteLine(text.Append('}'));
    }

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
