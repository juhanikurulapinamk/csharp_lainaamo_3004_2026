
using API.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace API.Middlewares;

public class CurrentUserMiddleware(IUserService _userService) : IMiddleware
{
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var endpoint = context.GetEndpoint();

        // Haetaan käyttäjä vain, jos endpoint on suojattu.
        // Muuten anonyymit endpointit hidastuisivat turhaan.
        var authorizeAttr = endpoint?.Metadata.GetMetadata<AuthorizeAttribute>();

        if (authorizeAttr != null)
        {
            var idClaim = context.User.Claims.FirstOrDefault(c => c.Type == "sub");

            if (idClaim == null || !int.TryParse(idClaim.Value, out var userId))
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { title = "Unauthorized" });
                return;
            }

            try
            {
                context.Items["currentUser"] = await _userService.GetById(userId);
            }
            // Token on kelvollinen, mutta käyttäjää ei enää ole (esim. poistettu)
            catch (Exception)
            {
                context.Response.StatusCode = 401;
                await context.Response.WriteAsJsonAsync(new { title = "Unauthorized" });
                return;
            }
        }

        await next(context);
    }
}