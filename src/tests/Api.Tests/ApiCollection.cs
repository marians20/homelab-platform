namespace Api.Tests;

/// <summary>
/// One <see cref="ApiFactory"/> for every test class: Serilog freezes its static logger when the first host is
/// built, so a second host in the same process fails to start.
/// </summary>
[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}
