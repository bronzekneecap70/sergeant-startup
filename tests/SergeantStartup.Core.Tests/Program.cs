using System.Reflection;

namespace SergeantStartup.Core.Tests;

/// <summary>A small test runner: every public static void method of a class in this project whose name ends in "Tests".</summary>
public static class Program
{
    public static int Main()
    {
        var failed = 0;
        var passed = 0;
        var tests = typeof(Program).Assembly.GetTypes()
            .Where(t => t.Name.EndsWith("Tests", StringComparison.Ordinal))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .Where(m => m.ReturnType == typeof(void) && m.GetParameters().Length == 0)
            .OrderBy(m => m.DeclaringType!.Name).ThenBy(m => m.Name);

        foreach (var test in tests)
        {
            var name = $"{test.DeclaringType!.Name}.{test.Name}";
            try
            {
                test.Invoke(null, null);
                passed++;
            }
            catch (TargetInvocationException ex)
            {
                failed++;
                Console.WriteLine($"FAIL {name}: {ex.InnerException?.Message}");
            }
        }

        Console.WriteLine($"{passed} passed, {failed} failed.");
        return failed == 0 ? 0 : 1;
    }
}

public sealed class TestFailure(string message) : Exception(message);

public static class Assert
{
    public static void True(bool value, string what)
    {
        if (!value) throw new TestFailure(what);
    }

    public static void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new TestFailure($"{what}: expected \"{expected}\", got \"{actual}\".");
    }
}
