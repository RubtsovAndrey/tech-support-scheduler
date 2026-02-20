using Microsoft.AspNetCore.Mvc;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Interfaces;

namespace TechSupportScheduler.Api.Controllers;

[ApiController]
[Route("api/golden-templates/{templateId:long}/slots")]
public class TemplateSlotsController : ControllerBase
{
    private readonly ITemplateSlotService _slotService;

    public TemplateSlotsController(ITemplateSlotService slotService)
    {
        _slotService = slotService;
    }

    [HttpGet]
    public async Task<ActionResult<List<TemplateSlotDto>>> GetByTemplate(long templateId)
    {
        var slots = await _slotService.GetByTemplateAsync(templateId);
        return Ok(slots);
    }

    [HttpGet("{slotId:long}")]
    public async Task<ActionResult<TemplateSlotDto>> GetById(long templateId, long slotId)
    {
        var slot = await _slotService.GetByIdAsync(templateId, slotId);

        if (slot is null)
            return NotFound(new { message = $"Slot with id {slotId} not found in template {templateId}" });

        return Ok(slot);
    }

    [HttpPost]
    public async Task<ActionResult<TemplateSlotDto>> Create(long templateId, [FromBody] CreateTemplateSlotRequest request)
    {
        try
        {
            var slot = await _slotService.CreateAsync(templateId, request);
            return CreatedAtAction(nameof(GetById), new { templateId, slotId = slot.Id }, slot);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("bulk")]
    public async Task<ActionResult<List<TemplateSlotDto>>> BulkCreate(long templateId, [FromBody] BulkCreateTemplateSlotsRequest request)
    {
        if (request.Slots == null || !request.Slots.Any())
            return BadRequest(new { message = "At least one slot is required" });

        try
        {
            var slots = await _slotService.BulkCreateAsync(templateId, request);
            return Ok(slots);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{slotId:long}")]
    public async Task<ActionResult<TemplateSlotDto>> Update(long templateId, long slotId, [FromBody] UpdateTemplateSlotRequest request)
    {
        try
        {
            var slot = await _slotService.UpdateAsync(templateId, slotId, request);

            if (slot is null)
                return NotFound(new { message = $"Slot with id {slotId} not found in template {templateId}" });

            return Ok(slot);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{slotId:long}")]
    public async Task<ActionResult> Delete(long templateId, long slotId)
    {
        var result = await _slotService.DeleteAsync(templateId, slotId);

        if (!result)
            return NotFound(new { message = $"Slot with id {slotId} not found in template {templateId}" });

        return NoContent();
    }
}
