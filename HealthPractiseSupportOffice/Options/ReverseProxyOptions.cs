using System.ComponentModel.DataAnnotations;

namespace HealthPractiseSupportOffice.Options;

public sealed class ReverseProxyOptions
{
    public const string SectionName = "ReverseProxy";

    [Required]
    public string[] KnownProxies { get; set; } = [];
}
