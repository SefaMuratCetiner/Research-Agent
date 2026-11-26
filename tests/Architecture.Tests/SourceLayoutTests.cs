using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Architecture.Tests;

/// <summary>
/// The source layout rules of the architecture skill, checked on the .cs files: one top-level type per file named
/// after it, namespaces that follow folders, feature folders instead of technical ones, and unit tests that mirror
/// the production tree.
/// </summary>
public sealed class SourceLayoutTests
{
    /// <summary>Technical folder names. Code is grouped by feature, with Shared for what several features use.</summary>
    private static readonly HashSet<string> BannedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Abstractions", "Behaviors", "Behaviours", "Common", "Dtos", "Extensions", "Features", "Handlers", "Helpers", "Http",
        "Interfaces", "Jobs", "Models", "Services", "Utilities", "Utils",
    };

    /// <summary>Projects with more than this many files keep everything but their registration entry point in folders.</summary>
    private const int FlatProjectLimit = 15;

    /// <summary>Files that may sit at the root of a large project: the registration entry point.</summary>
    private static bool IsEntryPointFile(string fileName) =>
        fileName is "Program.cs" or "AppHost.cs" or "ServiceCollectionExtensions.cs"
        || fileName.EndsWith("Module.cs", StringComparison.Ordinal)
        || fileName.EndsWith("Host.cs", StringComparison.Ordinal)
        || fileName.EndsWith("EntryPoints.cs", StringComparison.Ordinal);

    /// <summary>Projects whose namespace deliberately differs from their name, with the reason.</summary>
    private static readonly Dictionary<string, string> NamespaceExceptions = new(StringComparer.Ordinal)
    {
        // The Aspire convention: AddServiceDefaults is found without a using directive.
        ["ResearchAgent.ServiceDefaults"] = "Microsoft.Extensions.Hosting",
    };

    private static readonly Lazy<IReadOnlyList<SourceFile>> Files = new(LoadFiles);

    [Fact]
    public void There_are_source_files_to_check() => Assert.True(Files.Value.Count > 200);

    [Fact]
    public void Each_file_holds_one_top_level_type()
    {
        // Generic siblings (IAgentRole and IAgentRole<T>) share a name, so they share a file. Nested types are not counted.
        var wrong = Files.Value.Where(f => !f.HasTopLevelStatements && f.TypeNames.Distinct(StringComparer.Ordinal).Count() != 1)
            .Select(f => $"{f.RelativePath} ({string.Join(", ", f.TypeNames)})")
            .ToList();
        Assert.True(wrong.Count == 0, "Files without exactly one top-level type:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void Each_file_is_named_after_its_type()
    {
        var wrong = Files.Value.Where(f => !f.HasTopLevelStatements && f.TypeNames.Count > 0 && f.TypeNames[0] != Path.GetFileNameWithoutExtension(f.RelativePath))
            .Select(f => $"{f.RelativePath} holds {f.TypeNames[0]}")
            .ToList();
        Assert.True(wrong.Count == 0, "Files not named after their type:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void Namespaces_follow_folders()
    {
        var wrong = new List<string>();
        foreach (var file in Files.Value.Where(f => f.Namespace is not null))
        {
            var root = NamespaceExceptions.GetValueOrDefault(file.Project, file.Project);
            var expected = file.ProjectFolder.Length == 0 ? root : root + "." + file.ProjectFolder.Replace('/', '.');
            if (NamespaceExceptions.ContainsKey(file.Project))
            {
                expected = root;
            }

            if (file.Namespace != expected)
            {
                wrong.Add($"{file.RelativePath}: {file.Namespace}, expected {expected}");
            }
        }

        Assert.True(wrong.Count == 0, "Namespaces that do not follow the folder:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void No_folder_has_a_technical_name()
    {
        var wrong = Files.Value.SelectMany(f => f.ProjectFolder.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Where(BannedFolders.Contains).Select(folder => $"{f.Project}: {folder}"))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Assert.True(wrong.Count == 0, "Folders named after a technical role, not a feature:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void No_folder_is_named_after_a_type_it_holds()
    {
        var wrong = Files.Value.Where(f => f.ProjectFolder.Length > 0 && f.TypeNames.Contains(f.ProjectFolder.Split('/')[^1]))
            .Select(f => f.RelativePath)
            .ToList();
        Assert.True(wrong.Count == 0, "Folders named after a type they hold, which clashes with the namespace:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void Large_projects_keep_only_their_entry_point_at_the_root()
    {
        var wrong = Files.Value.Where(f => f.IsProduction)
            .GroupBy(f => f.Project)
            .Where(g => g.Count() > FlatProjectLimit)
            .SelectMany(g => g.Where(f => f.ProjectFolder.Length == 0 && !IsEntryPointFile(Path.GetFileName(f.RelativePath))))
            .Select(f => f.RelativePath)
            .ToList();
        Assert.True(wrong.Count == 0, $"Root files in projects with more than {FlatProjectLimit} files:\n" + string.Join("\n", wrong));
    }

    [Fact]
    public void Unit_tests_mirror_the_production_tree()
    {
        // FooTests.cs sits at the path of Foo.cs: tests/Sources.Tests/Application/CaptureSnapshot/AddressPolicyTests.cs
        // for src/Services/Sources/Sources.Application/CaptureSnapshot/AddressPolicy.cs.
        var production = Files.Value.Where(f => f.IsProduction).ToList();
        var wrong = new List<string>();
        foreach (var test in Files.Value.Where(f => !f.IsProduction && f.RelativePath.EndsWith("Tests.cs", StringComparison.Ordinal)))
        {
            var subject = Path.GetFileNameWithoutExtension(test.RelativePath)[..^"Tests".Length];
            var area = test.Project[..^".Tests".Length];
            var expected = production
                .Where(p => p.TypeNames.Contains(subject) && (p.Project == area || p.Project.StartsWith(area + ".", StringComparison.Ordinal)))
                .Select(p => p.Project == area ? p.ProjectFolder : string.Join('/', new[] { p.Project[(area.Length + 1)..], p.ProjectFolder }.Where(s => s.Length > 0)))
                .ToList();
            if (expected.Count > 0 && !expected.Contains(test.ProjectFolder))
            {
                wrong.Add($"{test.RelativePath}, expected under {string.Join(" or ", expected.Select(e => e.Length == 0 ? "the project root" : e))}");
            }
        }

        Assert.True(wrong.Count == 0, "Tests that do not mirror their subject's path:\n" + string.Join("\n", wrong));
    }

    private sealed record SourceFile(
        string RelativePath, string Project, string ProjectFolder, bool IsProduction, string? Namespace, IReadOnlyList<string> TypeNames,
        bool HasTopLevelStatements);

    private static List<SourceFile> LoadFiles()
    {
        var root = RepositoryRoot();
        var files = new List<SourceFile>();
        foreach (var top in new[] { "src", "tests" })
        {
            foreach (var csproj in Directory.EnumerateFiles(Path.Combine(root, top), "*.csproj", SearchOption.AllDirectories))
            {
                var projectDir = Path.GetDirectoryName(csproj)!;
                var project = Path.GetFileNameWithoutExtension(csproj);
                foreach (var path in Directory.EnumerateFiles(projectDir, "*.cs", SearchOption.AllDirectories))
                {
                    var relativeToProject = Path.GetRelativePath(projectDir, path).Replace('\\', '/');
                    if (relativeToProject.StartsWith("bin/", StringComparison.Ordinal) || relativeToProject.StartsWith("obj/", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    var syntax = CSharpSyntaxTree.ParseText(File.ReadAllText(path)).GetCompilationUnitRoot();
                    var namespaces = syntax.Members.OfType<BaseNamespaceDeclarationSyntax>().ToList();
                    var types = namespaces.SelectMany(n => n.Members).Concat(syntax.Members).Select(NameOf).OfType<string>().ToList();
                    files.Add(new SourceFile(
                        Path.GetRelativePath(root, path).Replace('\\', '/'),
                        project,
                        Path.GetDirectoryName(relativeToProject)!.Replace('\\', '/'),
                        top == "src",
                        namespaces.FirstOrDefault()?.Name.ToString(),
                        types,
                        syntax.Members.OfType<GlobalStatementSyntax>().Any()));
                }
            }
        }

        return files;
    }

    private static string? NameOf(Microsoft.CodeAnalysis.SyntaxNode member) => member switch
    {
        BaseTypeDeclarationSyntax type => type.Identifier.Text,
        DelegateDeclarationSyntax @delegate => @delegate.Identifier.Text,
        _ => null,
    };

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ResearchAgentV4.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
