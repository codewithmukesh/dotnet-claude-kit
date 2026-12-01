using Xunit;

namespace ModularSlices.Architecture.Tests;

/// <summary>Every rule against the real solution.</summary>
public sealed class ModuleBoundaryTests
{
    private static readonly IReadOnlyList<ModuleProject> Projects = Solution.Projects();
    private static readonly IReadOnlyList<ModuleAssembly> Assemblies = Solution.Assemblies();

    [Fact]
    public void Scan_RealSolution_SeesEveryModule()
    {
        // Without this, a broken scan finds nothing and every rule passes.
        Assert.Contains(Projects, p => p is { Module: "Orders", Part: ModulePart.Contracts });
        Assert.Contains(Assemblies, a => a.Name == Solution.ModulesPrefix + "Orders");
        Assert.Equal(
            Projects.Select(p => (p.Module, p.Part)).Order(),
            Assemblies.Select(a => (a.Module, a.Part)).Order());
    }

    [Fact]
    public void Modules_EachModule_HasImplementationAndContracts() =>
        AssertNone(Rules.EveryModuleHasBothParts(Projects));

    [Fact]
    public void Modules_UsingEachOther_GoThroughContractsOnly() =>
        AssertNone(Rules.ModulesUseOtherModulesOnlyThroughContracts(Projects, Assemblies));

    [Fact]
    public void Contracts_References_StayPlain() =>
        AssertNone(Rules.ContractsStayPlain(Projects, Assemblies));

    [Fact]
    public void Modules_PublicSurface_IsModuleAndDtosOnly() =>
        AssertNone(Rules.ModuleInternalsStayInternal(Assemblies));

    [Fact]
    public void Endpoints_EveryModuleEndpoint_DeclaresAccess()
    {
        var endpoints = Solution.Endpoints();

        Assert.NotEmpty(endpoints);
        AssertNone(Rules.EveryEndpointDeclaresAccess(endpoints));
    }

    private static void AssertNone(IEnumerable<string> violations)
    {
        var list = violations.ToList();
        Assert.True(list.Count == 0, string.Join(Environment.NewLine, list));
    }
}
