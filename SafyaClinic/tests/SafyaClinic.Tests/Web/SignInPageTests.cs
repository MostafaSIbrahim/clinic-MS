using System.Runtime.CompilerServices;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using SafyaClinic.Web.Controllers;
using Xunit;

namespace SafyaClinic.Tests.Web;

/// <summary>H2: the sign-in page leads back to the home page, and signing out ends there.</summary>
public class SignInPageTests
{
    private sealed class NoAuthentication : IAuthenticationService
    {
        public Task<AuthenticateResult> AuthenticateAsync(HttpContext context, string? scheme) => Task.FromResult(AuthenticateResult.NoResult());
        public Task ChallengeAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task ForbidAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task SignInAsync(HttpContext context, string? scheme, ClaimsPrincipal principal, AuthenticationProperties? properties) => Task.CompletedTask;
        public Task SignOutAsync(HttpContext context, string? scheme, AuthenticationProperties? properties) => Task.CompletedTask;
    }

    [Fact]
    public async Task Signing_out_goes_to_the_home_page()
    {
        var services = new ServiceCollection().AddSingleton<IAuthenticationService, NoAuthentication>().BuildServiceProvider();
        var http = new DefaultHttpContext { RequestServices = services };
        var controller = new AuthController(null!)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            // RedirectToAction reads Url; the redirect's address is only worked out later, when it runs.
            Url = new UrlHelper(new ActionContext(http, new RouteData(), new ActionDescriptor())),
        };

        var redirect = Assert.IsType<RedirectToActionResult>(await controller.Logout());

        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Home", redirect.ControllerName);
    }

    [Fact]
    public void The_sign_in_page_has_a_link_back_to_the_home_page()
    {
        var page = File.ReadAllText(Path.Combine(WebProject(), "Views", "Auth", "Login.cshtml"));

        Assert.Contains("@T[\"Back to the home page\"]", page, StringComparison.Ordinal);
        Assert.Matches(@"<a asp-controller=""Home"" asp-action=""Index"" class=""link-secondary"">", page);
    }

    private static string WebProject([CallerFilePath] string source = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(source)!, "..", "..", "..", "SafyaClinic.Web"));
}
