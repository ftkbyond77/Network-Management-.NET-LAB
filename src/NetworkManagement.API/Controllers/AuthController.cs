using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NetworkManagement.API.Extensions;
using NetworkManagement.API.Security;
using NetworkManagement.Application.Auditing;
using NetworkManagement.Application.Users;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.API.Controllers;

public record SessionInfo(string UserName, UserRole Role);

[Route("api/v1/auth")]
public class AuthController(IUserService users, IAuditTrail audit) : PlatformController
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<SessionInfo>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var (user, needsCode) = request.Password.Length <= 128 && request.Code is not { Length: > 40 }
            ? await users.LoginAsync(request, cancellationToken)
            : new LoginResult(null);

        // The page asks for the code now. Nothing was refused yet.
        if (needsCode)
        {
            var problem = ProblemDetailsFactory.CreateProblemDetails(
                HttpContext, StatusCodes.Status401Unauthorized, "Code needed", detail: "Enter the code from your authenticator app.");
            problem.Extensions["needsCode"] = true;
            return new ObjectResult(problem) { StatusCode = StatusCodes.Status401Unauthorized };
        }

        await audit.WriteAsync(
            request.UserName, "Login", user is null ? "Refused" : "Signed in",
            HttpContext.Connection.RemoteIpAddress?.ToString(), user is not null, cancellationToken);

        if (user is null)
            return Problem(
                (request.Code is null ? "Check the user name and password." : "The code is wrong or was used before.") + " After several wrong attempts the account is locked for 15 minutes.",
                statusCode: StatusCodes.Status401Unauthorized, title: "Sign-in failed");

        await SignInAsync(user);
        return new SessionInfo(user.UserName, user.Role);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpGet("me")]
    public SessionInfo Me() =>
        new(User.GetName(), Enum.Parse<UserRole>(User.FindFirstValue(ClaimTypes.Role)!));

    [HttpPost("password")]
    [EnableRateLimiting(RateLimits.Login)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        await ValidateAsync(request, cancellationToken);
        var changed = await users.ChangePasswordAsync(User.GetUserId(), request, cancellationToken);
        await AuditAsync("ChangePassword", "Own password", cancellationToken, changed);

        if (!changed)
            return Problem("The current password is wrong.", statusCode: StatusCodes.Status400BadRequest);

        // Every session, this one included, has to sign in with the new password.
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    [HttpGet("two-factor")]
    public Task<TwoFactorStatus> TwoFactor(CancellationToken cancellationToken) =>
        users.GetTwoFactorAsync(User.GetUserId(), cancellationToken);

    [HttpPost("two-factor/setup")]
    public Task<TwoFactorSetup> SetUpTwoFactor(CancellationToken cancellationToken) =>
        users.SetUpTwoFactorAsync(User.GetUserId(), cancellationToken);

    [HttpPost("two-factor/enable")]
    [EnableRateLimiting(RateLimits.Login)]
    public async Task<ActionResult<IReadOnlyList<string>>> EnableTwoFactor(
        TwoFactorCodeRequest request, CancellationToken cancellationToken)
    {
        var codes = await users.EnableTwoFactorAsync(User.GetUserId(), request.Code, cancellationToken);
        await AuditAsync("EnableTwoFactor", "Own account", cancellationToken, codes is not null);

        return codes is null
            ? Problem("The code is wrong. Check that the clock of your phone is right.", statusCode: StatusCodes.Status400BadRequest)
            : Ok(codes);
    }

    [HttpPost("two-factor/disable")]
    [EnableRateLimiting(RateLimits.Login)]
    public async Task<IActionResult> DisableTwoFactor(PasswordRequest request, CancellationToken cancellationToken)
    {
        var done = await users.DisableTwoFactorAsync(User.GetUserId(), request.Password, cancellationToken);
        await AuditAsync("DisableTwoFactor", "Own account", cancellationToken, done);

        if (!done)
            return Problem("The password is wrong.", statusCode: StatusCodes.Status400BadRequest);

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    private Task SignInAsync(ApplicationUser user)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(Policies.SecurityStampClaim, user.SecurityStamp.ToString())
        ], CookieAuthenticationDefaults.AuthenticationScheme);

        return HttpContext.SignInAsync(new ClaimsPrincipal(identity));
    }
}

[Route("api/v1/users")]
[Authorize(Policy = Policies.Admin)]
public class UsersController(IUserService users) : PlatformController
{
    [HttpGet]
    public Task<List<UserInfo>> GetAll(CancellationToken cancellationToken) => users.GetAllAsync(cancellationToken);

    [HttpPost]
    public async Task<ActionResult<UserInfo>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        await ValidateAsync(request, cancellationToken);
        var user = await users.CreateAsync(request, cancellationToken);
        await AuditAsync("CreateUser", $"{user.UserName} as {user.Role}", cancellationToken);
        return Created($"api/v1/users/{user.Id}", user);
    }

    [HttpPut("{id:int}")]
    public async Task<UserInfo> Update(int id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await users.UpdateAsync(id, request, cancellationToken);
        await AuditAsync("UpdateUser", $"{user.UserName}: {user.Role}, enabled: {user.IsEnabled}", cancellationToken);
        return user;
    }

    [HttpPost("{id:int}/reset-two-factor")]
    public async Task<UserInfo> ResetTwoFactor(int id, CancellationToken cancellationToken)
    {
        var user = await users.ResetTwoFactorAsync(id, cancellationToken);
        await AuditAsync("ResetTwoFactor", user.UserName, cancellationToken);
        return user;
    }
}
