namespace ModularSlices.Architecture.Tests;

public enum ModulePart { Implementation, Contracts }

/// <summary>A module project, read from its .csproj.</summary>
public sealed record ModuleProject(
    string Module, ModulePart Part, string Path,
    IReadOnlyList<string> ProjectReferences, IReadOnlyList<string> PackageReferences, IReadOnlyList<string> FrameworkReferences);

/// <summary>A built module assembly.</summary>
public sealed record ModuleAssembly(
    string Module, ModulePart Part, string Name,
    IReadOnlyList<string> References, IReadOnlyList<ExportedType> ExportedTypes, IReadOnlyList<string> InternalsVisibleTo);

/// <summary>A public type. EF Core migrations are generated public, so they are marked and allowed.</summary>
public sealed record ExportedType(string FullName, bool IsModule, bool IsFeatureDto, bool IsMigration = false);

/// <summary>One module endpoint as routing sees it.</summary>
public sealed record ModuleEndpoint(string Route, bool RequiresAuthorization, bool AllowsAnonymous);
