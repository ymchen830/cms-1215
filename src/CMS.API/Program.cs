using CMS.API.Infrastructure;
using CMS.API.Repositories;
using Dapper;
using Microsoft.OpenApi.Models;

const string LocalhostCorsPolicy = "Localhost";

var builder = WebApplication.CreateBuilder(args);

// Dapper type handlers for DateOnly / TimeOnly columns (date, time(7)).
SqlMapper.AddTypeHandler(new DateOnlyTypeHandler());
SqlMapper.AddTypeHandler(new NullableDateOnlyTypeHandler());
SqlMapper.AddTypeHandler(new TimeOnlyTypeHandler());
SqlMapper.AddTypeHandler(new NullableTimeOnlyTypeHandler());

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "CMS API", Version = "v1" });

    // "Authorize" button in Swagger UI: paste the accessToken from POST /api/auth/login.
    var bearer = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
    };
    options.AddSecurityDefinition("Bearer", bearer);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement { [bearer] = [] });

    // The agent token report endpoint takes the shared key (AgentTokenReport:ApiKey) instead of a JWT.
    options.AddSecurityDefinition(AgentReportApiKeySwagger.SchemeId, AgentReportApiKeySwagger.Scheme);
    options.OperationFilter<AgentReportApiKeySwagger>();
});

// JWT bearer authentication; the signing key comes from SysConfig 'appConfig'.symmetricSecurityKey.
builder.Services.AddCmsJwtAuthentication();
builder.Services.AddAuthorization();

// Allow any localhost origin (any port), e.g. the Angular dev server on http://localhost:4200.
builder.Services.AddCors(options =>
{
    options.AddPolicy(LocalhostCorsPolicy, policy => policy
        .SetIsOriginAllowed(origin => Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.IsLoopback)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

builder.Services.AddSingleton<IDbConnectionFactory, SqlConnectionFactory>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ModelPricing>(); // prices from the ModelPricing settings

// Row audit: reads the signed-in user from the current request's JWT, so it needs IHttpContextAccessor.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IRowAuditWriter, RowAuditWriter>();
builder.Services.AddScoped<IRowAuditRepository, RowAuditRepository>();

builder.Services.AddScoped<IAppRoleRepository, AppRoleRepository>();
builder.Services.AddScoped<IAppUserRepository, AppUserRepository>();
builder.Services.AddScoped<ISysConfigRepository, SysConfigRepository>();
builder.Services.AddScoped<IDefaultPasswordProvider, DefaultPasswordProvider>();
builder.Services.AddScoped<IPublishStatusRepository, PublishStatusRepository>();
builder.Services.AddScoped<IPartnerRepository, PartnerRepository>();
builder.Services.AddScoped<ICourseGroupRepository, CourseGroupRepository>();
builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<ITrainingCenterRepository, TrainingCenterRepository>();
builder.Services.AddScoped<IPromotion2Repository, Promotion2Repository>();
builder.Services.AddScoped<IFeaturedPromoItemRepository, FeaturedPromoItemRepository>();
builder.Services.AddScoped<IMenuGroupRepository, MenuGroupRepository>();
builder.Services.AddScoped<IMenuItemRepository, MenuItemRepository>();
builder.Services.AddScoped<IAppRoleMenuItemRepository, AppRoleMenuItemRepository>();
builder.Services.AddScoped<IAuthRepository, AuthRepository>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();

// Failed sign-in attempts per UserId and per client IP; one instance, so the counts outlive each request.
builder.Services.Configure<LoginThrottleOptions>(builder.Configuration.GetSection(LoginThrottleOptions.SectionName));
builder.Services.AddSingleton<ILoginThrottle, LoginThrottle>();
builder.Services.AddScoped<IAgentTokenSessionRepository, AgentTokenSessionRepository>();
builder.Services.AddScoped<IAgentTokenDailyRepository, AgentTokenDailyRepository>();

var app = builder.Build();

// First in the pipeline, so it catches exceptions from everything after it.
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseSwagger();
app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint("/swagger/v1/swagger.json", "CMS API v1");
    options.RoutePrefix = "swagger";
});

app.UseCors(LocalhostCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();

// Every controller requires an authenticated user; only [AllowAnonymous] ones (AuthController) are public.
app.MapControllers().RequireAuthorization();

await app.RunAsync();

// Exposed so the test project can use WebApplicationFactory<Program>.
public partial class Program { }
