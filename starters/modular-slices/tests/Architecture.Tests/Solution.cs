using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using ModularSlices.Modularity;

namespace ModularSlices.Architecture.Tests;

/// <summary>Reads the real solution into the model the rules check.</summary>
internal static class Solution
{
    public const string ModulesPrefix = "ModularSlices.Modules.";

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

    /// <summary>Every endpoint the Api maps under /api, read from routing. Builds the host; no database is opened.</summary>
    public static IReadOnlyList<ModuleEndpoint> Endpoints()
    {
        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:app", "Host=unused");
        });

        return [.. factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith(Modularity.ModuleExtensions.ApiPrefix, StringComparison.Ordinal) == true)
            .Select(e => new ModuleEndpoint(
                e.RoutePattern.RawText!,
                RequiresAuthorization: e.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0
                    || e.Metadata.GetOrderedMetadata<AuthorizationPolicy>().Count > 0,
                AllowsAnonymous: e.Metadata.GetMetadata<IAllowAnonymous>() is not null))];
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
