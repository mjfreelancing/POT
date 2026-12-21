using AllOverIt.Extensions;
using Microsoft.Extensions.Options;

namespace Pot.AspNetCore.Concerns.Client.Configuration;

internal sealed class ClientOptionsSetup : IConfigureOptions<ClientOptions>, IValidateOptions<ClientOptions>
{
    private const string SectionName = "Client";

    private readonly IConfiguration _configuration;

    public ClientOptionsSetup(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public void Configure(ClientOptions options)
    {
        _configuration.GetSection(SectionName).Bind(options);
    }

    public ValidateOptionsResult Validate(string? name, ClientOptions options)
    {
        if (options.PublicUrl.IsNullOrEmpty())
        {
            return InvalidOption(nameof(ClientOptions.PublicUrl));
        }

        if (!Uri.TryCreate(options.PublicUrl, UriKind.Absolute, out var publicUrl) ||
            (publicUrl.Scheme != Uri.UriSchemeHttp && publicUrl.Scheme != Uri.UriSchemeHttps) ||
            publicUrl.Query.IsNotNullOrEmpty() ||
            publicUrl.Fragment.IsNotNullOrEmpty())
        {
            return InvalidOption(nameof(ClientOptions.PublicUrl));
        }

        return ValidateOptionsResult.Success;
    }

    private static ValidateOptionsResult InvalidOption(string optionName)
    {
        return ValidateOptionsResult.Fail($"{SectionName} option '{optionName}' must be an absolute http or https URL.");
    }
}
