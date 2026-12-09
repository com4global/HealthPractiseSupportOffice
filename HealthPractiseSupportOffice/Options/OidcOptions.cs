using System.ComponentModel.DataAnnotations;

namespace HealthPractiseSupportOffice.Options;

public sealed class OidcOptions
{
    public const string SectionName = "Authentication:Oidc";

    [Required, Url]
    public string Authority { get; set; } = string.Empty;

    [Required, MinLength(1)]
    public string Audience { get; set; } = string.Empty;

    [Required, MinLength(1)]
    public string ScopeClaimName { get; set; } = "scope";

    public bool RequireHttpsMetadata { get; set; } = true;
}
