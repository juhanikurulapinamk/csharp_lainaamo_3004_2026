using API.Interfaces;
using API.Policies.Requirements;
using Microsoft.AspNetCore.Authorization;

namespace API.Policies.Handlers;

public class TrustedBorrowerHandler(IBorrowerStatus _borrowerStatus) : AuthorizationHandler<TrustedBorrowerRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, TrustedBorrowerRequirement requirement)
    {
        var idClaim = context.User.FindFirst(c => c.Type == "sub");

        if (idClaim == null || !int.TryParse(idClaim.Value, out int userId))
        {
            // Ei kutsuta Succeed -> vaatimus jää täyttymättä
            return;
        }

        if (await _borrowerStatus.IsTrusted(userId))
        {
            context.Succeed(requirement);
        }
    }
}