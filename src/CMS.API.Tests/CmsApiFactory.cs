using System.Net.Http.Headers;
using CMS.API.Infrastructure;
using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CMS.API.Tests;

/// <summary>
/// Hosts the real API pipeline in memory with the repositories swapped for in-memory fakes.
/// Clients from <see cref="WebApplicationFactory{TEntryPoint}.CreateClient()"/> are signed in as
/// <see cref="TestUserId"/> with the Admin role (a valid Bearer token), because every controller except Auth
/// requires authentication and the Admin pages require the Admin role. Use <see cref="CreateAnonymousClient"/>
/// for requests without a token, and <see cref="CreateAccessToken"/> for other users / roles.
/// </summary>
public class CmsApiFactory : WebApplicationFactory<Program>
{
    public const string TestUserId = "tester@example.com";

    /// <summary>The X-Api-Key the agent token report endpoint accepts in tests.</summary>
    public const string TestAgentReportApiKey = "test-agent-report-key";

    /// <summary>A client with no Authorization header.</summary>
    public HttpClient CreateAnonymousClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = null;
        return client;
    }

    /// <summary>A token signed with the current SysConfig key, exactly as AuthController issues it.</summary>
    public string CreateAccessToken(string userId = TestUserId, string userName = "Tester", params string[] roleIds) =>
        new JwtTokenService(Services.GetRequiredService<ISysConfigRepository>())
            .CreateAccessTokenAsync(userId, userName, roleIds)
            .GetAwaiter()
            .GetResult();

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(TestUserId, "Tester", AuthRoles.Admin));
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [AgentReportApiKeyAttribute.ConfigKey] = TestAgentReportApiKey,
        }));

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAppRoleRepository>();
            services.AddSingleton<IAppRoleRepository, FakeAppRoleRepository>();

            services.RemoveAll<IAppUserRepository>();
            services.AddSingleton<IAppUserRepository, FakeAppUserRepository>();

            services.RemoveAll<ISysConfigRepository>();
            services.AddSingleton<ISysConfigRepository, FakeSysConfigRepository>();

            services.RemoveAll<IPublishStatusRepository>();
            services.AddSingleton<IPublishStatusRepository, FakePublishStatusRepository>();

            services.RemoveAll<IPartnerRepository>();
            services.AddSingleton<IPartnerRepository, FakePartnerRepository>();

            services.RemoveAll<ICourseGroupRepository>();
            services.AddSingleton<ICourseGroupRepository, FakeCourseGroupRepository>();

            services.RemoveAll<ICourseRepository>();
            services.AddSingleton<ICourseRepository, FakeCourseRepository>();

            services.RemoveAll<ITrainingCenterRepository>();
            services.AddSingleton<ITrainingCenterRepository, FakeTrainingCenterRepository>();

            services.RemoveAll<IPromotion2Repository>();
            services.AddSingleton<IPromotion2Repository, FakePromotion2Repository>();

            services.RemoveAll<IFeaturedPromoItemRepository>();
            services.AddSingleton<IFeaturedPromoItemRepository, FakeFeaturedPromoItemRepository>();

            services.AddSingleton<FakeMenuStore>();

            services.RemoveAll<IMenuGroupRepository>();
            services.AddSingleton<IMenuGroupRepository, FakeMenuGroupRepository>();

            services.RemoveAll<IMenuItemRepository>();
            services.AddSingleton<IMenuItemRepository, FakeMenuItemRepository>();

            services.RemoveAll<IAppRoleMenuItemRepository>();
            services.AddSingleton<IAppRoleMenuItemRepository, FakeAppRoleMenuItemRepository>();

            services.RemoveAll<IAuthRepository>();
            services.AddSingleton<IAuthRepository, FakeAuthRepository>();

            services.RemoveAll<IRowAuditWriter>();
            services.AddSingleton<IRowAuditWriter, FakeRowAuditWriter>();

            services.RemoveAll<IRowAuditRepository>();
            services.AddSingleton<IRowAuditRepository, FakeRowAuditRepository>();

            // One instance: FakeAppUserRepository reads its rows, as the FK from AgentTokenSession to AppUser does.
            services.AddSingleton<FakeAgentTokenSessionRepository>();
            services.RemoveAll<IAgentTokenSessionRepository>();
            services.AddSingleton<IAgentTokenSessionRepository>(sp => sp.GetRequiredService<FakeAgentTokenSessionRepository>());

            services.RemoveAll<IAgentTokenDailyRepository>();
            services.AddSingleton<IAgentTokenDailyRepository, FakeAgentTokenDailyRepository>();
        });
    }
}
