namespace ModularSlices.Architecture.Tests;

/// <summary>Each rule takes the model and returns one message per violation, saying what to do instead.</summary>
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

    public static IEnumerable<string> EveryEndpointDeclaresAccess(IReadOnlyList<ModuleEndpoint> endpoints)
    {
        foreach (var endpoint in endpoints.Where(e => !e.RequiresAuthorization && !e.AllowsAnonymous))
            yield return $"{endpoint.Route} declares no access. Add RequirePermission(...) or AllowAnonymous().";
    }

    private static bool IsBaseOrContracts(string reference) =>
        reference.EndsWith(".Contracts", StringComparison.Ordinal)
        || BaseLibrary.Any(b => reference == b || reference.StartsWith(b + ".", StringComparison.Ordinal));
}
