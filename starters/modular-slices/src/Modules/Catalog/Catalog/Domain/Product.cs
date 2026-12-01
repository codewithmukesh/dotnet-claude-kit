namespace ModularSlices.Modules.Catalog.Domain;

/// <summary>A product for sale. Stock is reserved when an order is placed and released when it is cancelled.</summary>
internal sealed class Product : IVersioned
{
    public Guid Id { get; init; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public int Reserved { get; private set; }
    public uint Version { get; private set; }

    public int Available => Stock - Reserved;

    public void Reserve(int quantity) => Reserved += quantity;

    public void Release(int quantity) => Reserved = Math.Max(0, Reserved - quantity);
}
