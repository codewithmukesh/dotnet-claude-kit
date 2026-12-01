# Modular Slices: Architecture Tests

Module boundaries hold only if a test fails when someone crosses them. These tests use plain xUnit v3, `System.Xml.Linq` to read `.csproj` files, and reflection over the built assemblies. No architecture-testing package is needed, and every rule is a pure function you can prove with a deliberate violation.

## The shape

1. **Model**: read every module project file and every module assembly into small records.
2. **Rules**: static methods that take the model and return one message per violation (`IEnumerable<string>`).
3. **Boundary tests**: run each rule against the real solution and assert there are no messages.
4. **Rule proofs**: run each rule against a hand-built model with one violation and assert it is reported. A rule that cannot fail is worse than no rule, because it looks like protection.
5. **A sanity test** that the model found the modules at all, so an empty scan cannot pass every rule.

## Model

```csharp
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

namespace MyApp.Architecture.Tests;

public enum ModulePart { Implementation, Contracts }

public sealed record ModuleProject(
    string Module, ModulePart Part, string Path,
    IReadOnlyList<string> ProjectReferences, IReadOnlyList<string> PackageReferences, IReadOnlyList<string> FrameworkReferences);

public sealed record ModuleAssembly(
    string Module, ModulePart Part, string Name,
    IReadOnlyList<string> References, IReadOnlyList<ExportedType> ExportedTypes, IReadOnlyList<string> InternalsVisibleTo);

/// <summary>A public type. EF Core migrations are generated public, so they are marked and allowed.</summary>
public sealed record ExportedType(string FullName, bool IsModule, bool IsFeatureDto, bool IsMigration = false);

internal static class Solution
{
    public const string ModulesPrefix = "MyApp.Modules.";

    public static string Root { get; } = FindRoot();

    /// <summary>Every project under src/Modules/&lt;Name&gt;/, read from its .csproj.</summary>
    public static IReadOnlyList<ModuleProject> Projects() =>
        Directory.EnumerateFiles(System.IO.Path.Combine(Root, "src", "Modules"), "*.csproj", SearchOption.AllDirectories)
            .Select(Read)
            .ToList();

    /// <summary>Every module assembly, found by walking the Api host's references (contracts are only reachable through their module).</summary>
    public static IReadOnlyList<ModuleAssembly> Assemblies()
    {
        var found = new Dictionary<string, Assembly>(StringComparer.Ordinal);
        var queue = new Queue<Assembly>([typeof(Program).Assembly]);   // Api: public partial class Program

        while (queue.TryDequeue(out var assembly))
            foreach (var reference in assembly.GetReferencedAssemblies()
                         .Where(r => r.Name!.StartsWith(ModulesPrefix, StringComparison.Ordinal)))
                if (!found.ContainsKey(reference.Name!))
                    queue.Enqueue(found[reference.Name!] = Assembly.Load(reference));

        return [.. found.Values.Select(Describe)];
    }

    private static ModuleProject Read(string path)
    {
        var xml = XDocument.Load(path);
        var name = System.IO.Path.GetFileNameWithoutExtension(path);
        var part = name.EndsWith(".Contracts", StringComparison.Ordinal) ? ModulePart.Contracts : ModulePart.Implementation;
        var module = part == ModulePart.Contracts ? name[..^".Contracts".Length] : name;
        string[] Items(string element) =>
            [.. xml.Descendants(element).Select(e => (string?)e.Attribute("Include")).OfType<string>()];

        return new ModuleProject(module, part, System.IO.Path.GetRelativePath(Root, path).Replace('\\', '/'),
            [.. Items("ProjectReference").Select(r => Normalise(path, r))],
            Items("PackageReference"), Items("FrameworkReference"));
    }

    private static ModuleAssembly Describe(Assembly assembly)
    {
        var name = assembly.GetName().Name!;
        var local = name[ModulesPrefix.Length..];
        var part = local.EndsWith(".Contracts", StringComparison.Ordinal) ? ModulePart.Contracts : ModulePart.Implementation;
        var module = part == ModulePart.Contracts ? local[..^".Contracts".Length] : local;

        return new ModuleAssembly(module, part, name,
            [.. assembly.GetReferencedAssemblies().Select(r => r.Name!)],
            [.. assembly.GetExportedTypes().Select(t => new ExportedType(
                t.FullName!,
                IsModule: typeof(IModule).IsAssignableFrom(t),
                IsFeatureDto: t.Namespace?.Contains(".Features.", StringComparison.Ordinal) == true
                    && (t.Name.EndsWith("Request", StringComparison.Ordinal) || t.Name.EndsWith("Response", StringComparison.Ordinal)),
                IsMigration: typeof(Migration).IsAssignableFrom(t)))],
            [.. assembly.GetCustomAttributes<InternalsVisibleToAttribute>().Select(a => a.AssemblyName)]);
    }

    private static string Normalise(string projectPath, string reference) =>
        System.IO.Path.GetRelativePath(Root,
            System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(projectPath)!, reference)))
        .Replace('\\', '/');

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !dir.EnumerateFiles("*.slnx").Any())
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Solution root not found.");
    }
}
```

The test project references the Api host, which references every module, so all module assemblies are reachable. Do not also reference the Worker: both define a `Program`, and `typeof(Program)` becomes ambiguous. Reading project files and assemblies both matters: the project check catches a bad reference before anything compiles against it, the assembly check catches what the project check misses (a transitive reference that is actually used).

## Rules

```csharp
namespace MyApp.Architecture.Tests;

public static class Rules
{
    private static readonly string[] BaseLibrary = ["System", "netstandard", "mscorlib", "Microsoft.CSharp"];

    public static IEnumerable<string> EveryModuleHasBothParts(IReadOnlyList<ModuleProject> projects)
    {
        foreach (var module in projects.GroupBy(p => p.Module))
            foreach (var part in Enum.GetValues<ModulePart>())
                if (module.Count(p => p.Part == part) != 1)
                    yield return $"Module {module.Key} needs exactly one {part} project.";
    }

    public static IEnumerable<string> ModulesUseOtherModulesOnlyThroughContracts(
        IReadOnlyList<ModuleProject> projects, IReadOnlyList<ModuleAssembly> assemblies)
    {
        var implementations = projects.Where(p => p.Part == ModulePart.Implementation).ToDictionary(p => p.Path, p => p.Module);

        foreach (var project in projects.Where(p => p.Part == ModulePart.Implementation))
            foreach (var reference in project.ProjectReferences)
                if (implementations.TryGetValue(reference, out var other) && other != project.Module)
                    yield return $"Module {project.Module} references {other}'s implementation. Reference {other}.Contracts instead.";

        foreach (var assembly in assemblies.Where(a => a.Part == ModulePart.Implementation))
            foreach (var other in assemblies.Where(o => o.Part == ModulePart.Implementation && o.Module != assembly.Module))
                if (assembly.References.Contains(other.Name))
                    yield return $"Module {assembly.Module} uses {other.Module}'s implementation. Use {other.Module}.Contracts instead.";
    }

    public static IEnumerable<string> ContractsStayPlain(
        IReadOnlyList<ModuleProject> projects, IReadOnlyList<ModuleAssembly> assemblies)
    {
        var contracts = projects.Where(p => p.Part == ModulePart.Contracts).Select(p => p.Path).ToHashSet();

        foreach (var project in projects.Where(p => p.Part == ModulePart.Contracts))
        {
            foreach (var reference in project.ProjectReferences.Where(r => !contracts.Contains(r)))
                yield return $"{project.Module} contracts reference {reference}. Contracts may only reference other contracts.";
            foreach (var package in project.PackageReferences)
                yield return $"{project.Module} contracts reference the package {package}. Contracts take no packages.";
            foreach (var framework in project.FrameworkReferences)
                yield return $"{project.Module} contracts reference the {framework} framework. Contracts stay plain .NET.";
        }

        foreach (var assembly in assemblies.Where(a => a.Part == ModulePart.Contracts))
            foreach (var reference in assembly.References.Where(r => !IsBaseOrContracts(r)))
                yield return $"{assembly.Module} contracts use {reference}. Contracts may only use the base library and other contracts.";
    }

    public static IEnumerable<string> ModuleInternalsStayInternal(IReadOnlyList<ModuleAssembly> assemblies)
    {
        foreach (var assembly in assemblies.Where(a => a.Part == ModulePart.Implementation))
        {
            foreach (var type in assembly.ExportedTypes.Where(t => !t.IsModule && !t.IsFeatureDto && !t.IsMigration))
                yield return $"Module {assembly.Module} makes {type.FullName} public. Make it internal, or move it to {assembly.Module}.Contracts.";

            if (assembly.ExportedTypes.Count(t => t.IsModule) != 1)
                yield return $"Module {assembly.Module} must have exactly one public IModule class.";

            foreach (var friend in assembly.InternalsVisibleTo.Where(f => !f.EndsWith(".Tests", StringComparison.Ordinal)))
                yield return $"Module {assembly.Module} shows its internals to {friend}. Only test assemblies may see them.";
        }
    }

    private static bool IsBaseOrContracts(string reference) =>
        reference.EndsWith(".Contracts", StringComparison.Ordinal)
        || BaseLibrary.Any(b => reference == b || reference.StartsWith(b + ".", StringComparison.Ordinal));
}
```

Rules worth adding as the solution grows, each with its own proof:

- **Features are found**: a class named `*Endpoint` or `*Handler` under `Features/` that does not implement `IEndpoint` / `IHandler` would be silently skipped by discovery. Fail on it.
- **Every endpoint declares access**: build the API with `WebApplicationFactory`, walk `EndpointDataSource`, and fail on any module endpoint with neither authorization metadata nor `AllowAnonymous`.
- **Only the archive filter is lifted**: scan source files for `IgnoreQueryFilters(` and fail unless the call names only the archive filter, so the tenant filter is never removed by accident.
- **No module touches another module's schema**: scan for raw SQL that names a schema other than the module's own.

## Boundary tests

```csharp
public sealed class ModuleBoundaryTests
{
    private static readonly IReadOnlyList<ModuleProject> Projects = Solution.Projects();
    private static readonly IReadOnlyList<ModuleAssembly> Assemblies = Solution.Assemblies();

    [Fact]
    public void Rules_see_every_module()
    {
        // Without this, a broken scan finds nothing and every rule passes.
        Assert.Contains(Projects, p => p is { Module: "Orders", Part: ModulePart.Contracts });
        Assert.Contains(Assemblies, a => a.Name == Solution.ModulesPrefix + "Orders");
        Assert.Equal(
            Projects.Select(p => (p.Module, p.Part)).Order(),
            Assemblies.Select(a => (a.Module, a.Part)).Order());
    }

    [Fact]
    public void Every_module_has_an_implementation_and_a_contracts_project() =>
        AssertNone(Rules.EveryModuleHasBothParts(Projects));

    [Fact]
    public void Modules_use_each_other_only_through_contracts() =>
        AssertNone(Rules.ModulesUseOtherModulesOnlyThroughContracts(Projects, Assemblies));

    [Fact]
    public void Contracts_stay_plain() =>
        AssertNone(Rules.ContractsStayPlain(Projects, Assemblies));

    [Fact]
    public void Module_internals_stay_internal() =>
        AssertNone(Rules.ModuleInternalsStayInternal(Assemblies));

    private static void AssertNone(IEnumerable<string> violations)
    {
        var list = violations.ToList();
        Assert.True(list.Count == 0, string.Join(Environment.NewLine, list));
    }
}
```

## Rule proofs

```csharp
/// <summary>Each rule, shown a deliberate violation, reports it.</summary>
public sealed class RuleProofTests
{
    [Fact]
    public void A_module_referencing_another_modules_implementation_is_caught()
    {
        ModuleProject[] projects =
        [
            Project("Billing", ModulePart.Implementation, references: ["src/Modules/Orders/Orders/Orders.csproj"]),
            Project("Orders", ModulePart.Implementation),
        ];

        var violation = Assert.Single(Rules.ModulesUseOtherModulesOnlyThroughContracts(projects, []));

        Assert.Contains("Billing references Orders's implementation", violation, StringComparison.Ordinal);
    }

    [Fact]
    public void Referencing_another_modules_contracts_is_allowed()
    {
        ModuleProject[] projects =
        [
            Project("Billing", ModulePart.Implementation, references: ["src/Modules/Orders/Orders.Contracts/Orders.Contracts.csproj"]),
            Project("Orders", ModulePart.Contracts),
        ];

        Assert.Empty(Rules.ModulesUseOtherModulesOnlyThroughContracts(projects, []));
    }

    [Theory]
    [InlineData("Microsoft.EntityFrameworkCore")]
    [InlineData("Microsoft.AspNetCore.Http.Abstractions")]
    [InlineData("MyApp.Modularity")]
    public void Contracts_using_anything_but_the_base_library_are_caught(string reference)
    {
        var contracts = new ModuleAssembly("Orders", ModulePart.Contracts, "MyApp.Modules.Orders.Contracts",
            ["System.Runtime", reference], [], []);

        var violation = Assert.Single(Rules.ContractsStayPlain([], [contracts]));

        Assert.Contains(reference, violation, StringComparison.Ordinal);
    }

    [Fact]
    public void A_public_handler_is_caught()
    {
        var orders = new ModuleAssembly("Orders", ModulePart.Implementation, "MyApp.Modules.Orders", [],
            [
                new("MyApp.Modules.Orders.OrdersModule", IsModule: true, IsFeatureDto: false),
                new("MyApp.Modules.Orders.Features.PlaceOrder.PlaceOrderHandler", IsModule: false, IsFeatureDto: false),
            ],
            []);

        var violation = Assert.Single(Rules.ModuleInternalsStayInternal([orders]));

        Assert.Contains("PlaceOrderHandler", violation, StringComparison.Ordinal);
    }

    [Fact]
    public void A_public_migration_is_allowed()
    {
        var orders = new ModuleAssembly("Orders", ModulePart.Implementation, "MyApp.Modules.Orders", [],
            [
                new("MyApp.Modules.Orders.OrdersModule", IsModule: true, IsFeatureDto: false),
                new("MyApp.Modules.Orders.Persistence.Migrations.Initial", IsModule: false, IsFeatureDto: false, IsMigration: true),
            ],
            []);

        Assert.Empty(Rules.ModuleInternalsStayInternal([orders]));
    }

    private static ModuleProject Project(string module, ModulePart part, string[]? references = null) =>
        new(module, part, $"src/Modules/{module}/{module}{suffix(part)}/{module}{suffix(part)}.csproj",
            references ?? [], [], []);

    private static string suffix(ModulePart part) => part == ModulePart.Contracts ? ".Contracts" : "";
}
```

## Why not NetArchTest or ArchUnitNET

They work, and the `architecture-advisor` Clean Architecture reference uses NetArchTest for layer rules. For modules, hand-written rules win for three reasons: they read project files as well as assemblies, the messages name the modules and say what to do instead, and proving each rule with a fake violation is trivial because the rules take plain records.
