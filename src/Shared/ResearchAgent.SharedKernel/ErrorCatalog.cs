using System.Reflection;

namespace ResearchAgent.SharedKernel;

/// <summary>
/// Collects the <see cref="Error"/> constants declared as public static fields or properties on error classes and
/// checks at startup that each code is unique and prefixed by its module.
/// </summary>
public static class ErrorCatalog
{
    public static IReadOnlyList<Error> Collect(params Type[] errorClasses) =>
        errorClasses
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(Error))
                .Select(f => (Error)f.GetValue(null)!)
                .Concat(t.GetProperties(BindingFlags.Public | BindingFlags.Static)
                    .Where(p => p.PropertyType == typeof(Error))
                    .Select(p => (Error)p.GetValue(null)!)))
            .ToList();

    /// <summary>Throws when a code repeats or lacks a <c>module.</c> prefix. Call it while the host starts.</summary>
    public static void EnsureValid(IEnumerable<Error> errors)
    {
        var problems = new List<string>();
        foreach (var group in errors.GroupBy(e => e.Code))
        {
            if (group.Count() > 1)
            {
                problems.Add($"Error code '{group.Key}' is declared {group.Count()} times.");
            }

            if (!group.Key.Contains('.', StringComparison.Ordinal))
            {
                problems.Add($"Error code '{group.Key}' has no module prefix.");
            }
        }

        if (problems.Count > 0)
        {
            throw new InvalidOperationException(string.Join(Environment.NewLine, problems));
        }
    }
}
