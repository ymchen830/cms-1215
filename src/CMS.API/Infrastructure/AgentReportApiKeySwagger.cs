using System.Reflection;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace CMS.API.Infrastructure;

/// <summary>In Swagger, the endpoints under [AgentReportApiKey] ask for the X-Api-Key header instead of a Bearer token.</summary>
public sealed class AgentReportApiKeySwagger : IOperationFilter
{
    public const string SchemeId = "ApiKey";

    public static readonly OpenApiSecurityScheme Scheme = new()
    {
        Name = AgentReportApiKeyAttribute.HeaderName,
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = SchemeId },
    };

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType?.GetCustomAttribute<AgentReportApiKeyAttribute>() is not null)
        {
            operation.Security = [new OpenApiSecurityRequirement { [Scheme] = [] }];
        }
    }
}
