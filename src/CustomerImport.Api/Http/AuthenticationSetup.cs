using System.Security.Claims;
using CustomerImport.Application.Contracts;
using CustomerImport.Application.Services;
using CustomerImport.Domain.Exceptions;
using CustomerImport.Domain.Users;
using CustomerImport.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace CustomerImport.Api.Http;

public static class AuthenticationSetup
{
    /// <summary>
    /// Every endpoint requires a valid token unless it opts out with [AllowAnonymous] — the same
    /// shape as eczanem's global JwtAuthGuard with @Public().
    /// </summary>
    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = JwtTokenService.ValidationParameters(jwt.Value);
                bearer.Events = new JwtBearerEvents
                {
                    OnTokenValidated = RejectInactiveUsersAsync,
                    OnChallenge = WriteUnauthorizedProblemAsync,
                };
            });

        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }

    public static UserContext ToUserContext(this ClaimsPrincipal principal) =>
        new(Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!),
            Enum.Parse<UserRole>(principal.FindFirstValue(JwtTokenService.RoleClaimType)!));

    // Port of eczanem jwt.strategy: the user behind the token must still exist and be active.
    // The role must also be one this API issues, so ToUserContext can never fail on a signed token,
    // and it must equal the stored role, so a re-signed token cannot promote its holder.
    private static async Task RejectInactiveUsersAsync(TokenValidatedContext context)
    {
        var subject = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Sub);
        // Exactly one role: the API never issues more, and a list would let the first entry win silently.
        var roles = context.Principal?.FindAll(JwtTokenService.RoleClaimType).Select(c => c.Value).ToList() ?? [];
        var role = roles.Count == 1 ? roles[0] : null;
        var auth = context.HttpContext.RequestServices.GetRequiredService<AuthService>();
        if (!Guid.TryParse(subject, out var userId)
            || !Enum.GetNames<UserRole>().Contains(role, StringComparer.Ordinal)
            || !await auth.HasActiveRoleAsync(userId, Enum.Parse<UserRole>(role!), context.HttpContext.RequestAborted))
        {
            context.Fail("User is missing or inactive.");
        }
    }

    private static async Task WriteUnauthorizedProblemAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        // HandleResponse skips the default challenge, which is what normally names the scheme (RFC 6750).
        context.Response.Headers.WWWAuthenticate = "Bearer";
        var problem = ProblemFactory.Create(
            StatusCodes.Status401Unauthorized, ErrorCodes.Unauthorized, "Geçerli bir erişim jetonu gerekiyor.");
        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteAsync(new ProblemDetailsContext { HttpContext = context.HttpContext, ProblemDetails = problem });
    }
}
