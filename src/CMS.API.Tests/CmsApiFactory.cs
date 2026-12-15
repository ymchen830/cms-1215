using CMS.API.Repositories;
using CMS.API.Tests.Fakes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CMS.API.Tests;

/// <summary>Hosts the real API pipeline in memory with the repositories swapped for in-memory fakes.</summary>
public class CmsApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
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
        });
    }
}
