using CMS.API.Infrastructure;
using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>Slim lookup lists for entities used as FK targets.</summary>
[ApiController]
[Route("api/lookups")]
[Produces("application/json")]
public class LookupsController(
    IAppRoleRepository appRoleRepository,
    IAppUserRepository appUserRepository,
    IPublishStatusRepository publishStatusRepository,
    IPartnerRepository partnerRepository,
    ICourseGroupRepository courseGroupRepository,
    ITrainingCenterRepository trainingCenterRepository,
    IPromotion2Repository promotion2Repository) : ControllerBase
{
    /// <summary>Most rows a keyword lookup returns.</summary>
    private const int MaxSearchResults = 20;

    /// <summary>Admin only: the role list is used only by the AppUser maintenance pages.</summary>
    [HttpGet("appRoles")]
    [Authorize(Roles = AuthRoles.Admin)]
    public async Task<ActionResult<IEnumerable<AppRoleLookup>>> GetAppRoles() =>
        Ok(await appRoleRepository.GetLookupAsync());

    /// <summary>Admin only: the user list is used only by Admin pages (the Agent Token usage filter).</summary>
    [HttpGet("appUsers")]
    [Authorize(Roles = AuthRoles.Admin)]
    public async Task<ActionResult<IEnumerable<AppUserLookup>>> GetAppUsers() =>
        Ok(await appUserRepository.GetLookupAsync());

    /// <summary>Open to every signed-in user: the Course pages (not Admin-only) need it.</summary>
    [HttpGet("publishStatuses")]
    public async Task<ActionResult<IEnumerable<PublishStatusLookup>>> GetPublishStatuses() =>
        Ok(await publishStatusRepository.GetLookupAsync());

    [HttpGet("partners")]
    public async Task<ActionResult<IEnumerable<PartnerLookup>>> GetPartners() =>
        Ok(await partnerRepository.GetLookupAsync());

    [HttpGet("courseGroups")]
    public async Task<ActionResult<IEnumerable<CourseGroupLookup>>> GetCourseGroups() =>
        Ok(await courseGroupRepository.GetLookupAsync());

    [HttpGet("trainingCenters")]
    public async Task<ActionResult<IEnumerable<TrainingCenterLookup>>> GetTrainingCenters() =>
        Ok(await trainingCenterRepository.GetLookupAsync());

    /// <summary>Promotions whose PromoCode contains the keyword (exact match first), at most 20.</summary>
    [HttpGet("promotion2s")]
    public async Task<ActionResult<IEnumerable<Promotion2Lookup>>> GetPromotion2s([FromQuery] string? keyword) =>
        Ok(await promotion2Repository.SearchLookupAsync(keyword, MaxSearchResults));
}
