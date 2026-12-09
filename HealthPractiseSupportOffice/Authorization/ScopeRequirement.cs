using Microsoft.AspNetCore.Authorization;

namespace HealthPractiseSupportOffice.Authorization;

public sealed record ScopeRequirement(string Scope, string ClaimType) : IAuthorizationRequirement;
