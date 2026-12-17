using CMS.API.Models;
using CMS.API.Repositories;
using Microsoft.AspNetCore.Mvc;

namespace CMS.API.Controllers;

[ApiController]
[Route("api/featuredPromoItems")]
[Produces("application/json")]
public class FeaturedPromoItemsController(
    IFeaturedPromoItemRepository repository,
    ITrainingCenterRepository trainingCenterRepository,
    IPromotion2Repository promotionRepository) : ControllerBase
{
    /// <summary>All featured promo items.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FeaturedPromoItem>>> GetAll() =>
        Ok(await repository.GetAllAsync());

    /// <summary>Filtered search: by training center and/or by the Monday-Sunday week containing weekOf.</summary>
    [HttpPost("query")]
    public async Task<ActionResult<IEnumerable<FeaturedPromoItem>>> Query([FromBody] FeaturedPromoItemQuery query) =>
        Ok(await repository.QueryAsync(query));

    /// <summary>Single item by pkid.</summary>
    [HttpGet("{id}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<FeaturedPromoItem>> GetById(int id)
    {
        var item = await repository.GetByIdAsync(id);
        return item is null ? NotFound() : Ok(item);
    }

    /// <summary>Create an item. The pkid is IDENTITY; any value in the body is ignored.</summary>
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeaturedPromoItem>> Create([FromBody] FeaturedPromoItemRequest request)
    {
        await ValidateForeignKeysAsync(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (await FindSlotConflictAsync(request, ownPkid: null) is { } conflict)
        {
            return conflict;
        }

        var created = await repository.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Pkid }, created);
    }

    /// <summary>Update an item (pkid taken from the body).</summary>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<FeaturedPromoItem>> Update([FromBody] FeaturedPromoItemRequest request)
    {
        await ValidateForeignKeysAsync(request);
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }

        if (await repository.GetByIdAsync(request.Pkid.GetValueOrDefault()) is null)
        {
            return NotFound();
        }

        if (await FindSlotConflictAsync(request, ownPkid: request.Pkid.GetValueOrDefault()) is { } conflict)
        {
            return conflict;
        }

        if (!await repository.UpdateAsync(request))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(request.Pkid.GetValueOrDefault()));
    }

    /// <summary>Move the item one slot up (e.g. 2 -> 1), swapping with the item already there.</summary>
    [HttpPost("{id}/moveUp")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<FeaturedPromoItem>> MoveUp(int id) => MoveAsync(id, -1);

    /// <summary>Move the item one slot down (e.g. 1 -> 2), swapping with the item already there.</summary>
    [HttpPost("{id}/moveDown")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<ActionResult<FeaturedPromoItem>> MoveDown(int id) => MoveAsync(id, 1);

    /// <summary>Delete an item.</summary>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id) =>
        await repository.DeleteAsync(id) ? NoContent() : NotFound();

    private async Task<ActionResult<FeaturedPromoItem>> MoveAsync(int id, int offset)
    {
        var item = await repository.GetByIdAsync(id);
        if (item is null)
        {
            return NotFound();
        }

        var newSlot = item.Slot + offset;
        if (newSlot < FeaturedPromoItemRequest.MinSlot || newSlot > FeaturedPromoItemRequest.MaxSlot)
        {
            return BadRequest(new { message = $"Slot {item.Slot} cannot be moved {(offset < 0 ? "up" : "down")}." });
        }

        if (!await repository.MoveAsync(id, (byte)newSlot))
        {
            return NotFound();
        }

        return Ok(await repository.GetByIdAsync(id));
    }

    /// <summary>409 when another item already occupies the requested date + training center + slot.</summary>
    private async Task<ConflictObjectResult?> FindSlotConflictAsync(FeaturedPromoItemRequest request, int? ownPkid)
    {
        var occupant = await repository.GetBySlotAsync(
            request.ScheduleOn!.Value, request.TrainingCenterPkid!.Value, request.Slot!.Value);
        if (occupant is null || occupant.Pkid == ownPkid)
        {
            return null;
        }

        return Conflict(new
        {
            message = $"Slot {request.Slot} on {request.ScheduleOn:yyyy-MM-dd} is already used by item '{occupant.Pkid}'.",
        });
    }

    /// <summary>Adds a model error for each FK pkid that does not exist (instead of failing on the FK constraint).</summary>
    private async Task ValidateForeignKeysAsync(FeaturedPromoItemRequest request)
    {
        if (request.TrainingCenterPkid is { } centerPkid
            && !(await trainingCenterRepository.GetLookupAsync()).Any(c => c.Pkid == centerPkid))
        {
            ModelState.AddModelError(nameof(request.TrainingCenterPkid), $"Unknown training center: {centerPkid}");
        }

        if (request.PromotionPkid is { } promotionPkid
            && await promotionRepository.GetLookupByIdAsync(promotionPkid) is null)
        {
            ModelState.AddModelError(nameof(request.PromotionPkid), $"Unknown promotion: {promotionPkid}");
        }
    }
}
