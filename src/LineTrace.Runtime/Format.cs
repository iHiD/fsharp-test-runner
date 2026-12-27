using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LineTrace;

// Turns a value into short text.
internal static class Format
{
    const int ValueLimit = 100;

    [ThreadStatic] static int nesting;
    static readonly ConcurrentDictionary<Type, bool> Lazy = new();
    static readonly ConcurrentDictionary<Type, bool> UsesFSharp = new();
    static readonly ConcurrentDictionary<Type, bool> Immutable = new();
    static readonly Lazy<Func<object, string>?> FSharp = new(FSharpPrinter);
    static readonly JsonSerializerOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static string Json(string text) => JsonSerializer.Serialize(text, Relaxed);

    internal static string Value<T>(T value)
    {
        // Formatting can run the student's own code (a ToString, say), which must not be traced.
        Trace.Formatting = true;
        nesting = 0;
        try
        {
            var text = value is null ? Null(typeof(T)) : Text(value);
            return text.Length > ValueLimit ? text[..ValueLimit] : text;
        }
        catch (Exception)
        {
            return "?";
        }
        finally
        {
            Trace.Formatting = false;
        }
    }

    // True when a variable's new value is sure to print as its old one did, so it needn't be printed again.
    // That holds for a value that can't change in place (a number, a string, a record or union with no
    // mutable part, an option, a list, a map, a set or a tuple of those) and that equals the old value.
    // Anything else, such as an array or an object, can change in place, so it is always printed.
    internal static bool Unchanged<T>(object? old, T value)
    {
        if (value is null) return old is null;
        if (old is null || old.GetType() != value.GetType() || !Immutable.GetOrAdd(old.GetType(), type => IsImmutable(type, []))) return false;
        Trace.Formatting = true;
        try
        {
            return ReferenceEquals(old, value) || old.Equals(value);
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            Trace.Formatting = false;
        }
    }

    static bool IsImmutable(Type type, HashSet<Type> checking)
    {
        if (type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)) return true;
        if (type.IsArray || type.IsPointer || type.IsGenericParameter) return false;
        // A type that refers to itself, such as a tree, is as immutable as its other parts.
        if (!checking.Add(type)) return true;

        var library = type.Assembly.GetName().Name;
        var collection = library == "FSharp.Core" && type.Name is "FSharpList`1" or "FSharpOption`1" or "FSharpMap`2" or "FSharpSet`1";
        var tuple = type.Namespace == "System" && type.Name.StartsWith("Tuple`");
        if (collection || tuple) return type.GetGenericArguments().All(argument => IsImmutable(argument, checking));

        if (!type.IsValueType)
        {
            // The F# compiler marks a record with 2 and a union with 1. A union's cases are classes inside it.
            var kind = type.GetCustomAttributes(true).Where(a => a.GetType().Name == "CompilationMappingAttribute")
                .Select(a => Convert.ToInt32(a.GetType().GetProperty("SourceConstructFlags")!.GetValue(a)) & 31).FirstOrDefault();
            if (kind is not (1 or 2)) return false;
            // A `mutable` field of a record has a property that can be set.
            if (type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Any(p => p.CanWrite)) return false;
        }
        for (var each = type; each is not null && each != typeof(object) && each != typeof(ValueType); each = each.BaseType)
            foreach (var field in each.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!IsImmutable(field.FieldType, checking)) return false;
        return true;
    }

    // F# stores `None` and `()` as null, so only the declared type can tell them apart.
    static string Null(Type declared) =>
        declared.Name == "FSharpOption`1" ? "None" : declared.Name == "Unit" ? "()" : "null";

    static string Text(object value)
    {
        switch (value)
        {
            case string s: return Json(s);
            case char c: return $"'{c}'";
            case bool b: return b ? "true" : "false";
            case Enum: return value.ToString()!;
            case double or float:
                var number = ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture);
                return number.All(c => char.IsDigit(c) || c == '-') ? number + ".0" : number;
            case IFormattable f when value.GetType().IsPrimitive || value is decimal: return f.ToString(null, CultureInfo.InvariantCulture);
            case Delegate: return "<lambda>";
            case Exception e: return $"{e.GetType().Name}: {e.Message}";
        }
        var type = value.GetType();
        if (type.Name == "FSharpRef`1") return Text(type.GetProperty("Value")!.GetValue(value)!);
        if (Inherits(type, "FSharpFunc`2")) return "<fun>";
        // Listing a lazy sequence would run the student's code again, so only collections with a known size are listed.
        if (Lazy.GetOrAdd(type, IsLazy)) return "<sequence>";
        if (Fields(value, type) is { } fields) return fields;
        var fsharp = FSharp.Value;
        if (fsharp is not null && UsesFSharp.GetOrAdd(type, IsFSharp)) return Regex.Replace(fsharp(value), @"\s+", " ");
        return value switch
        {
            IDictionary d => "{" + string.Join(", ", d.Keys.Cast<object>().Select(k => $"{Item(k)}: {Item(d[k])}")) + "}",
            Array a when fsharp is not null => "[|" + string.Join("; ", a.Cast<object>().Select(Item)) + "|]",
            IEnumerable e => "[" + string.Join(fsharp is null ? ", " : "; ", e.Cast<object>().Select(Item)) + "]",
            ITuple t => "(" + string.Join(", ", Enumerable.Range(0, t.Length).Select(i => Item(t[i]))) + ")",
            _ => value.ToString() ?? "null",
        };
    }

    static string Item(object? value) => value is null ? "null" : Text(value);

    // An object of one of the student's own classes, with no ToString of its own, is shown
    // with its fields: Robot { Position = 3 }.
    static string? Fields(object value, Type type)
    {
        if (type.Assembly != Assembly.GetEntryAssembly() || type.Name.Contains('<') || type.Name.Contains('@')) return null;
        if (type.GetMethod("ToString", Type.EmptyTypes)!.DeclaringType is { } owner && owner != typeof(object) && owner != typeof(ValueType)) return null;
        if (++nesting > 2) return type.Name;
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Select(f => $"{Regex.Replace(f.Name, "^<(.+)>(k__BackingField|P)$|@$", "$1")} = {Item(f.GetValue(value))}");
        return $"{type.Name.Split('`')[0]} {{ {string.Join(", ", fields)} }}";
    }

    static bool Inherits(Type? type, string name)
    {
        for (; type is not null; type = type.BaseType)
            if (type.Name == name) return true;
        return false;
    }

    static bool IsLazy(Type type) =>
        typeof(IEnumerable).IsAssignableFrom(type) && !typeof(ICollection).IsAssignableFrom(type) &&
        !type.GetInterfaces().Any(i => i.IsGenericType &&
            (i.GetGenericTypeDefinition() == typeof(ICollection<>) || i.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>)));

    // `%A` takes about 65 microseconds a value (measured), so it is kept for records, unions, options, maps and sets.
    // Lists, arrays and tuples are written out here in the same style.
    static bool IsFSharp(Type type) =>
        type.Name != "FSharpList`1" && (type.Assembly.GetName().Name == "FSharp.Core" ||
            type.GetCustomAttributes().Any(a => a.GetType().Name == "CompilationMappingAttribute"));

    // In an F# program, values are printed with F#'s own `%A` format, found by
    // reflection so that this library needs no reference to FSharp.Core.
    static Func<object, string>? FSharpPrinter()
    {
        if (Assembly.GetEntryAssembly()?.GetReferencedAssemblies().Any(a => a.Name == "FSharp.Core") != true) return null;
        var core = Assembly.Load("FSharp.Core");
        var func = core.GetType("Microsoft.FSharp.Core.FSharpFunc`2")!.MakeGenericType(typeof(object), typeof(string));
        var format = core.GetType("Microsoft.FSharp.Core.PrintfFormat`4")!
            .MakeGenericType(func, core.GetType("Microsoft.FSharp.Core.Unit")!, typeof(string), typeof(string));
        var sprintf = core.GetType("Microsoft.FSharp.Core.ExtraTopLevelOperators")!.GetMethod("PrintFormatToString")!.MakeGenericMethod(func);
        var printer = sprintf.Invoke(null, [Activator.CreateInstance(format, "%A")])!;
        return func.GetMethod("Invoke")!.CreateDelegate<Func<object, string>>(printer);
    }
}
