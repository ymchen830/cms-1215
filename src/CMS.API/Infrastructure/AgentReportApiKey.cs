using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CMS.API.Infrastructure;

/// <summary>
/// Lets a request through only with the shared agent report key in the X-Api-Key header (setting AgentTokenReport:ApiKey).
/// Used instead of a JWT by the SessionEnd hook, which cannot sign in. With no key configured, every request gets 401.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class AgentReportApiKey : Attribute, IAuthorizationFilter
{
    public const string HeaderName = "X-Api-Key";
    public const string ConfigKey = "AgentTokenReport:ApiKey";

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()[ConfigKey];
        var given = context.HttpContext.Request.Headers[HeaderName].ToString();
        if (string.IsNullOrEmpty(expected) ||
            !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(expected)))
        {
            context.Result = new UnauthorizedResult();
        }
    }
}
