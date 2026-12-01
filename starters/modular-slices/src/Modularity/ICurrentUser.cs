namespace ModularSlices.Modularity;

/// <summary>The signed-in user of the current request. Handlers scope by-id queries to <see cref="Id"/>.</summary>
public interface ICurrentUser
{
    /// <summary>The user's stable ID (the token's "sub" claim). Throws when nobody is signed in.</summary>
    string Id { get; }
}
