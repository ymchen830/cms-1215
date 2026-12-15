using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>Slim lookup lists for entities used as FK targets.</summary>
[ApiController]
[Route("api/lookups")]
[Produces("application/json")]
public class LookupsController(
    IAppRoleRepository appRoleRepository,
    IPublishStatusRepository publishStatusRepository,
    IPartnerRepository partnerRepository,
    ICourseGroupRepository courseGroupRepository) : ControllerBase
{
    [HttpGet("appRoles")]
    public async Task<ActionResult<IEnumerable<AppRoleLookup>>> GetAppRoles() =>
        Ok(await appRoleRepository.GetLookupAsync());

    [HttpGet("publishStatuses")]
    public async Task<ActionResult<IEnumerable<PublishStatusLookup>>> GetPublishStatuses() =>
        Ok(await publishStatusRepository.GetLookupAsync());

    [HttpGet("partners")]
    public async Task<ActionResult<IEnumerable<PartnerLookup>>> GetPartners() =>
        Ok(await partnerRepository.GetLookupAsync());

    [HttpGet("courseGroups")]
    public async Task<ActionResult<IEnumerable<CourseGroupLookup>>> GetCourseGroups() =>
        Ok(await courseGroupRepository.GetLookupAsync());
}
