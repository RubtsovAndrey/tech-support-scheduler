using Microsoft.AspNetCore.Mvc;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Interfaces;

namespace TechSupportScheduler.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class GoldenTemplatesController : ControllerBase
{
    private readonly IGoldenTemplateService _templateService;

    public GoldenTemplatesController(IGoldenTemplateService templateService)
    {
        _templateService = templateService;
    }

    [HttpGet]
    public async Task<ActionResult<List<GoldenTemplateListDto>>> GetAll([FromQuery] bool activeOnly = true)
    {
        var templates = await _templateService.GetAllAsync(activeOnly);
        return Ok(templates);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<GoldenTemplateDetailDto>> GetById(long id)
    {
        var template = await _templateService.GetByIdAsync(id);

        if (template is null)
            return NotFound(new { message = $"Template with id {id} not found" });

        return Ok(template);
    }

    [HttpPost]
    public async Task<ActionResult<GoldenTemplateDetailDto>> Create([FromBody] CreateGoldenTemplateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Name is required" });

        if (request.EndDate <= request.StartDate)
            return BadRequest(new { message = "EndDate must be after StartDate" });

        var template = await _templateService.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = template.Id }, template);
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<GoldenTemplateDetailDto>> Update(long id, [FromBody] UpdateGoldenTemplateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Name is required" });

        if (request.EndDate <= request.StartDate)
            return BadRequest(new { message = "EndDate must be after StartDate" });

        var template = await _templateService.UpdateAsync(id, request);

        if (template is null)
            return NotFound(new { message = $"Template with id {id} not found" });

        return Ok(template);
    }

    [HttpDelete("{id:long}")]
    public async Task<ActionResult> Delete(long id)
    {
        try
        {
            var result = await _templateService.DeleteAsync(id);

            if (!result)
                return NotFound(new { message = $"Template with id {id} not found" });

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}
