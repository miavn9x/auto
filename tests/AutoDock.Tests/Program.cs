using System.Reflection;
using System.Text;

namespace AutoDock.V2.Tests;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class TestCaseAttribute(string id) : Attribute
{
    public string Id { get; } = id;
}

internal static class Check
{
    public static void True(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new Exception($"{what}: expected <{Format(expected)}>, got <{Format(actual)}>");
    }

    public static void Sequence<T>(IEnumerable<T> expected, IEnumerable<T> actual, string what)
    {
        var e = expected.ToArray();
        var a = actual.ToArray();
        if (!e.SequenceEqual(a))
            throw new Exception($"{what}: expected [{string.Join(", ", e)}], got [{string.Join(", ", a)}]");
    }

    public static void Null(object? value, string what)
    {
        if (value is not null) throw new Exception($"{what}: expected null, got <{value}>");
    }

    public static void NotNull(object? value, string what)
    {
        if (value is null) throw new Exception($"{what}: expected non-null");
    }

    public static TException Throws<TException>(Action action, string what) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException ex)
        {
            return ex;
        }
        catch (Exception ex)
        {
            throw new Exception($"{what}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }
        throw new Exception($"{what}: expected {typeof(TException).Name}, but nothing was thrown");
    }

    public static async Task<TException> ThrowsAsync<TException>(Func<Task> action, string what)
        where TException : Exception
    {
        try
        {
            await action();
        }
        catch (TException ex)
        {
            return ex;
        }
        catch (Exception ex)
        {
            throw new Exception($"{what}: expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message}");
        }
        throw new Exception($"{what}: expected {typeof(TException).Name}, but nothing was thrown");
    }

    private static string Format<T>(T value) => value switch
    {
        null => "null",
        string s => $"\"{s}\"",
        _ => value.ToString() ?? ""
    };
}

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        string? filter = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] == "--filter" && i + 1 < args.Length)
                filter = args[++i];
        }

        var cases = typeof(Program).Assembly.GetTypes()
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Select(m => (Method: m, Id: m.GetCustomAttribute<TestCaseAttribute>()?.Id))
            .Where(x => x.Id is not null)
            .Select(x => (x.Method, Id: x.Id!))
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .ToList();

        var duplicate = cases.GroupBy(c => c.Id).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
        {
            Console.WriteLine($"Duplicate test id: {duplicate.Key}");
            return 2;
        }

        if (filter is not null)
            cases = cases.Where(c => c.Id.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                c.Method.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();

        var passed = 0;
        var failed = 0;
        foreach (var (method, id) in cases)
        {
            try
            {
                var result = method.Invoke(null, null);
                if (result is Task task) await task;
                passed++;
                Console.WriteLine($"PASS  [{id}] {method.Name}");
            }
            catch (Exception ex)
            {
                failed++;
                var error = ex is TargetInvocationException { InnerException: not null } tie ? tie.InnerException! : ex;
                Console.WriteLine($"FAIL  [{id}] {method.Name}");
                Console.WriteLine($"      {error.GetType().Name}: {error.Message.Replace("\n", "\n      ")}");
            }
        }

        Console.WriteLine();
        Console.WriteLine($"SUMMARY passed={passed} failed={failed} total={cases.Count}");
        return failed == 0 && cases.Count > 0 ? 0 : 1;
    }
}
