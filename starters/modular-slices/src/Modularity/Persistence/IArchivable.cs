namespace ModularSlices.Modularity.Persistence;

/// <summary>Soft delete: archived rows are hidden by the named "archive" query filter.</summary>
public interface IArchivable
{
    bool Archived { get; }
}
