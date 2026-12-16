using System.Security.Claims;
using CollateralValuation.Application.Dtos;
using CollateralValuation.Application.Services;
using CollateralValuation.Web.Infrastructure;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CollateralValuation.Web.Controllers;

public record RefreshRequest(string RefreshToken);

/// <summary>Вход. Возвращает { tokenType, accessToken, expiresIn, refreshToken }.</summary>
[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth, IOptionsMonitor<BearerTokenOptions> bearerOptions, TimeProvider time) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await auth.ValidateCredentialsAsync(request, ct);
        return SignIn(CreatePrincipal(user), BearerTokenDefaults.AuthenticationScheme);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshRequest request, CancellationToken ct)
    {
        var options = bearerOptions.Get(BearerTokenDefaults.AuthenticationScheme);
        var ticket = options.RefreshTokenProtector.Unprotect(request.RefreshToken);
        if (ticket?.Properties.ExpiresUtc is not { } expires || time.GetUtcNow() >= expires ||
            !Guid.TryParse(ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            return Unauthorized();

        // Пользователя перечитываем: роль могла измениться, учётка — быть отключена.
        var user = await auth.GetAsync(userId, ct);
        if (!user.IsActive) return Unauthorized();
        return SignIn(CreatePrincipal(user), BearerTokenDefaults.AuthenticationScheme);
    }

    [Authorize]
    [HttpGet("me")]
    public Task<UserDto> Me([FromServices] Application.Abstractions.ICurrentUser current, CancellationToken ct) =>
        auth.GetAsync(current.UserId, ct);

    private static ClaimsPrincipal CreatePrincipal(UserDto user) => new(new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.FullName),
        new Claim(ClaimTypes.Role, user.Role.ToString()),
        new Claim("login", user.Login)
    }, BearerTokenDefaults.AuthenticationScheme));
}

[ApiController]
[Route("api/users")]
[Authorize]
public class UsersController(UserService users) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Head},{Roles.Appraiser},{Roles.RiskManager}")]
    public Task<List<UserDto>> List([FromQuery] Domain.Enums.UserRole? role, CancellationToken ct) => users.ListAsync(role, ct);

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public Task<UserDto> Create(CreateUserRequest request, CancellationToken ct) => users.CreateAsync(request, ct);

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<UserDto> Update(Guid id, UpdateUserRequest request, CancellationToken ct) => users.UpdateAsync(id, request, ct);

    [HttpPut("{id:guid}/password")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ChangePassword(Guid id, ChangePasswordRequest request, CancellationToken ct)
    {
        await users.ChangePasswordAsync(id, request, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/branches")]
[Authorize]
public class BranchesController(BranchService branches) : ControllerBase
{
    [HttpGet]
    public Task<List<BranchDto>> List(CancellationToken ct) => branches.ListAsync(ct);

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public Task<BranchDto> Create(SaveBranchRequest request, CancellationToken ct) => branches.CreateAsync(request, ct);

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public Task<BranchDto> Update(Guid id, SaveBranchRequest request, CancellationToken ct) => branches.UpdateAsync(id, request, ct);
}
