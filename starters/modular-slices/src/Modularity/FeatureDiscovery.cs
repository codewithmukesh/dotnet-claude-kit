using System.Reflection;

namespace ModularSlices.Modularity;

internal static class FeatureDiscovery
{
    public static IEnumerable<Type> Handlers(Assembly assembly) => Concrete<IHandler>(assembly);

    public static IEnumerable<IEndpoint> Endpoints(Assembly assembly) =>
        Concrete<IEndpoint>(assembly).Select(t => (IEndpoint)Activator.CreateInstance(t)!);

    // Sorted so routes and the OpenAPI document come out in the same order on every build.
    private static IEnumerable<Type> Concrete<T>(Assembly assembly) =>
        assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(T).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal);
}
