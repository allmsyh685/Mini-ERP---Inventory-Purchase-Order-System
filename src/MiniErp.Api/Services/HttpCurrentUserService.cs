using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using MiniErp.Application.Common.Interfaces;

namespace MiniErp.Api.Services;

public sealed class HttpCurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public HttpCurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public Guid? UserId
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            var rawId = user?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? user?.FindFirstValue(JwtRegisteredClaimNames.Sub);

            return Guid.TryParse(rawId, out var parsed) ? parsed : null;
        }
    }

    public string Username
    {
        get
        {
            var user = _httpContextAccessor.HttpContext?.User;
            var name = user?.FindFirstValue(ClaimTypes.Name)
                ?? user?.FindFirstValue(JwtRegisteredClaimNames.UniqueName);

            return string.IsNullOrWhiteSpace(name) ? "system" : name;
        }
    }

    public string? Role => _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role);

    public bool IsAuthenticated => _httpContextAccessor.HttpContext?.User?.Identity?.IsAuthenticated == true;
}

