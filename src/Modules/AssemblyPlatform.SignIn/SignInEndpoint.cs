using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace AssemblyPlatform.SignIn;

/// <summary>A link, so that the founder can open it from the place where Assembly prints it.</summary>
internal static class SignInEndpoint
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("sign-in", SignInAsync).AllowAnonymous().ExcludeFromDescription();

    private static async Task<IResult> SignInAsync(
        string? key,
        HttpContext http,
        [FromServices] FounderKey founderKey)
    {
        if (!founderKey.IsRight(key ?? ""))
        {
            return Results.Redirect("/?refused");
        }

        await http.SignInAsync(founderKey.CreateFounder(), new AuthenticationProperties { IsPersistent = true });
        return Results.Redirect("/");
    }
}
