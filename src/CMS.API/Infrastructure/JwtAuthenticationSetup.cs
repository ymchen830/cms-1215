using CMS.API.Repositories;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace CMS.API.Infrastructure;

/// <summary>
/// JWT bearer authentication. Tokens are validated with the same SysConfig 'appConfig'.symmetricSecurityKey
/// that <see cref="JwtTokenService"/> signs them with. The key is read from the database per request
/// (only when an Authorization header is present), so rotating it in SysConfig takes effect immediately.
/// </summary>
public static class JwtAuthenticationSetup
{
    private const string SigningKeyItem = "CMS.JwtSigningKey";

    public static IServiceCollection AddCmsJwtAuthentication(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IHttpContextAccessor>((options, httpContextAccessor) =>
            {
                // Keep the claim names the token was issued with ("sub", "name", "role").
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromMinutes(1),
                    NameClaimType = "name",
                    RoleClaimType = "role",
                    // The key is loaded asynchronously in OnMessageReceived and kept on the current request.
                    IssuerSigningKeyResolver = (_, _, _, _) =>
                        httpContextAccessor.HttpContext?.Items[SigningKeyItem] is SecurityKey key ? [key] : [],
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = async context =>
                    {
                        if (string.IsNullOrEmpty(context.Request.Headers.Authorization))
                        {
                            return;
                        }

                        var sysConfig = context.HttpContext.RequestServices.GetRequiredService<ISysConfigRepository>();
                        try
                        {
                            context.HttpContext.Items[SigningKeyItem] = await JwtTokenService.LoadSigningKeyAsync(sysConfig);
                        }
                        catch (JwtConfigurationException ex)
                        {
                            // No usable key: every token fails validation, so the request gets 401.
                            context.HttpContext.RequestServices
                                .GetRequiredService<ILoggerFactory>()
                                .CreateLogger(typeof(JwtAuthenticationSetup))
                                .LogError(ex, "JWT signing key is not configured; bearer tokens cannot be validated.");
                        }
                    },
                };
            });

        return services;
    }
}
