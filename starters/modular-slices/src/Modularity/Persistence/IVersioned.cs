namespace ModularSlices.Modularity.Persistence;

/// <summary>Optimistic concurrency: mapped to PostgreSQL's xmin, so a lost race throws DbUpdateConcurrencyException (409).</summary>
public interface IVersioned
{
    uint Version { get; }
}
