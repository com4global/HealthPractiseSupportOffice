using System.ComponentModel.DataAnnotations;

namespace HealthPractiseSupportOffice.Options;

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimit";

    [Range(1, 100000)]
    public int PermitLimit { get; set; } = 120;

    [Range(1, 86400)]
    public int WindowSeconds { get; set; } = 60;
}
