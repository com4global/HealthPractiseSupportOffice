using Microsoft.AspNetCore.Authorization;

namespace HealthPractiseSupportOffice.Authorization;

public sealed class ScopeAuthorizationHandler : AuthorizationHandler<ScopeRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ScopeRequirement requirement)
    {
        var hasScope = context.User.FindAll(requirement.ClaimType)
            .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Any(scope => string.Equals(scope, requirement.Scope, StringComparison.Ordinal));

        if (hasScope)
            context.Succeed(requirement);

        return Task.CompletedTask;
    }
}
