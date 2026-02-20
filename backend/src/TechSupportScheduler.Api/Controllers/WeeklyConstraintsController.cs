using Microsoft.AspNetCore.Mvc;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Interfaces;

namespace TechSupportScheduler.Api.Controllers;

[ApiController]
[Route("api/weekly-constraints")]
public class WeeklyConstraintsController : ControllerBase
{
    private readonly IWeeklyHourConstraintService _service;

    public WeeklyConstraintsController(IWeeklyHourConstraintService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<ActionResult<List<WeeklyHourConstraintDto>>> GetAll()
    {
        return Ok(await _service.GetAllAsync());
    }

    [HttpPost("toggle")]
    public async Task<ActionResult> Toggle([FromBody] ToggleWeeklyConstraintRequest request)
    {
        try
        {
            var result = await _service.ToggleAsync(request);
            return Ok(new { constraint = result });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("bulk-toggle")]
    public async Task<ActionResult> BulkToggle([FromBody] BulkToggleWeeklyConstraintRequest request)
    {
        if (request.Items == null || request.Items.Count == 0)
            return BadRequest(new { message = "At least one item is required" });

        try
        {
            var results = await _service.BulkToggleAsync(request);
            return Ok(new { constraints = results });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("copy-week")]
    public async Task<ActionResult> CopyWeek([FromBody] CopyWeekConstraintsRequest request)
    {
        if (request.TargetWeeks == null || request.TargetWeeks.Count == 0)
            return BadRequest(new { message = "At least one target week is required" });

        var created = await _service.CopyWeekAsync(request);
        return Ok(new { copiedConstraints = created });
    }
}
