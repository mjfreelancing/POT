namespace Pot.AspNetCore.Concerns.Client.Configuration;

/// <summary>Provides the public base address of the client application, used to build credential links.</summary>
public sealed class ClientOptions
{
    /// <summary>Gets or sets the public base address of the client application.</summary>
    public string PublicUrl { get; init; } = string.Empty;

    /// <summary>Gets the public base address without a trailing slash.</summary>
    /// <returns>The configured public base address.</returns>
    public string GetPublicUrl()
    {
        return PublicUrl.TrimEnd('/');
    }
}
