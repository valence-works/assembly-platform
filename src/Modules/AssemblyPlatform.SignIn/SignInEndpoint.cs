using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace AssemblyPlatform.SignIn;

/// <summary>A link, so that the founder can open it from the place where Assembly prints it.</summary>
internal static class SignInEndpoint
{
    public static void Map(IEndpointRouteBuilder endpoints) =>
        endpoints.MapGet("sign-in", SignInAsync).AllowAnonymous().ExcludeFromDescription();

    private static async Task<IResult> SignInAsync(
        string? key,
        HttpContext http,
        [FromServices] IConfiguration configuration)
    {
        var expected = configuration["SignIn:Key"];
        if (string.IsNullOrEmpty(expected) || !IsSame(key ?? "", expected))
        {
            return Results.Redirect("/?refused");
        }

        var founder = new ClaimsIdentity(
            [new Claim(ClaimTypes.Name, "Founder")], CookieAuthenticationDefaults.AuthenticationScheme);
        await http.SignInAsync(new ClaimsPrincipal(founder), new AuthenticationProperties { IsPersistent = true });
        return Results.Redirect("/");
    }

    /// <summary>Takes as long for a wrong key as for a right one, so that time gives nothing away.</summary>
    private static bool IsSame(string key, string expected) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(expected));
}
