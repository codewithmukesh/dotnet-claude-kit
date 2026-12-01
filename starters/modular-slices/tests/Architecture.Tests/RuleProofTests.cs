using Xunit;

namespace ModularSlices.Architecture.Tests;

/// <summary>Each rule, shown a deliberate violation, reports it. A rule that cannot fail only looks like protection.</summary>
public sealed class RuleProofTests
{
    [Fact]
    public void ModulesUseOtherModulesOnlyThroughContracts_ImplementationReference_IsCaught()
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
    public void ModulesUseOtherModulesOnlyThroughContracts_ContractsReference_IsAllowed()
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
    [InlineData("ModularSlices.Modularity")]
    public void ContractsStayPlain_NonBaseReference_IsCaught(string reference)
    {
        var contracts = new ModuleAssembly("Orders", ModulePart.Contracts, "ModularSlices.Modules.Orders.Contracts",
            ["System.Runtime", reference], [], []);

        var violation = Assert.Single(Rules.ContractsStayPlain([], [contracts]));

        Assert.Contains(reference, violation, StringComparison.Ordinal);
    }

    [Fact]
    public void ModuleInternalsStayInternal_PublicHandler_IsCaught()
    {
        var orders = Implementation(
            new("ModularSlices.Modules.Orders.OrdersModule", IsModule: true, IsFeatureDto: false),
            new("ModularSlices.Modules.Orders.Features.PlaceOrder.PlaceOrderHandler", IsModule: false, IsFeatureDto: false));

        var violation = Assert.Single(Rules.ModuleInternalsStayInternal([orders]));

        Assert.Contains("PlaceOrderHandler", violation, StringComparison.Ordinal);
    }

    [Fact]
    public void ModuleInternalsStayInternal_GeneratedMigration_IsAllowed()
    {
        var orders = Implementation(
            new("ModularSlices.Modules.Orders.OrdersModule", IsModule: true, IsFeatureDto: false),
            new("ModularSlices.Modules.Orders.Persistence.Migrations.Initial", IsModule: false, IsFeatureDto: false, IsMigration: true));

        Assert.Empty(Rules.ModuleInternalsStayInternal([orders]));
    }

    [Fact]
    public void EveryEndpointDeclaresAccess_EndpointWithNeither_IsCaught()
    {
        ModuleEndpoint[] endpoints =
        [
            new("/api/v1/orders/", RequiresAuthorization: true, AllowsAnonymous: false),
            new("/api/v1/catalog/products/{id}", RequiresAuthorization: false, AllowsAnonymous: true),
            new("/api/v1/orders/export", RequiresAuthorization: false, AllowsAnonymous: false),
        ];

        var violation = Assert.Single(Rules.EveryEndpointDeclaresAccess(endpoints));

        Assert.Contains("/api/v1/orders/export", violation, StringComparison.Ordinal);
    }

    private static ModuleAssembly Implementation(params ExportedType[] types) =>
        new("Orders", ModulePart.Implementation, "ModularSlices.Modules.Orders", [], types, []);

    private static ModuleProject Project(string module, ModulePart part, string[]? references = null) =>
        new(module, part, $"src/Modules/{module}/{module}{Suffix(part)}/{module}{Suffix(part)}.csproj",
            references ?? [], [], []);

    private static string Suffix(ModulePart part) => part == ModulePart.Contracts ? ".Contracts" : "";
}
