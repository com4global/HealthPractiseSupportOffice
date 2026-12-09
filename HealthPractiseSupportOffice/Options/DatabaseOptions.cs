using System.ComponentModel.DataAnnotations;

namespace HealthPractiseSupportOffice.Options;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    [Required, MinLength(1)]
    public string ConnectionString { get; set; } = string.Empty;
}
