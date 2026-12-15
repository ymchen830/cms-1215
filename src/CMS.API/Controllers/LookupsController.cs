using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

/// <summary>Slim lookup lists for entities used as FK targets.</summary>
[ApiController]
[Route("api/lookups")]
[Produces("application/json")]
public class LookupsController(IAppRoleRepository appRoleRepository) : ControllerBase
{
    [HttpGet("appRoles")]
    public async Task<ActionResult<IEnumerable<AppRoleLookup>>> GetAppRoles() =>
        Ok(await appRoleRepository.GetLookupAsync());
}
