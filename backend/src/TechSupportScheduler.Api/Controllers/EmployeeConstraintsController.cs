using Microsoft.AspNetCore.Mvc;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Interfaces;

namespace TechSupportScheduler.Api.Controllers;

[ApiController]
[Route("api/golden-templates/{templateId:long}/constraints")]
public class EmployeeConstraintsController : ControllerBase
{
    private readonly IEmployeeConstraintService _constraintService;

    public EmployeeConstraintsController(IEmployeeConstraintService constraintService)
    {
        _constraintService = constraintService;
    }

    [HttpGet]
    public async Task<ActionResult<List<EmployeeConstraintDto>>> GetByTemplate(
        long templateId, [FromQuery] long? employeeId = null)
    {
        var constraints = await _constraintService.GetByTemplateAsync(templateId, employeeId);
        return Ok(constraints);
    }

    [HttpGet("{constraintId:long}")]
    public async Task<ActionResult<EmployeeConstraintDto>> GetById(long templateId, long constraintId)
    {
        var constraint = await _constraintService.GetByIdAsync(templateId, constraintId);

        if (constraint is null)
            return NotFound(new { message = $"Constraint with id {constraintId} not found in template {templateId}" });

        return Ok(constraint);
    }

    [HttpPost]
    public async Task<ActionResult<EmployeeConstraintDto>> Create(
        long templateId, [FromBody] CreateEmployeeConstraintRequest request)
    {
        try
        {
            var constraint = await _constraintService.CreateAsync(templateId, request);
            return CreatedAtAction(nameof(GetById),
                new { templateId, constraintId = constraint.Id }, constraint);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("bulk")]
    public async Task<ActionResult<List<EmployeeConstraintDto>>> BulkCreate(
        long templateId, [FromBody] BulkCreateEmployeeConstraintsRequest request)
    {
        if (request.Constraints == null || !request.Constraints.Any())
            return BadRequest(new { message = "At least one constraint is required" });

        try
        {
            var constraints = await _constraintService.BulkCreateAsync(templateId, request);
            return Ok(constraints);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{constraintId:long}")]
    public async Task<ActionResult<EmployeeConstraintDto>> Update(
        long templateId, long constraintId, [FromBody] UpdateEmployeeConstraintRequest request)
    {
        try
        {
            var constraint = await _constraintService.UpdateAsync(templateId, constraintId, request);

            if (constraint is null)
                return NotFound(new { message = $"Constraint with id {constraintId} not found in template {templateId}" });

            return Ok(constraint);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{constraintId:long}")]
    public async Task<ActionResult> Delete(long templateId, long constraintId)
    {
        var result = await _constraintService.DeleteAsync(templateId, constraintId);

        if (!result)
            return NotFound(new { message = $"Constraint with id {constraintId} not found in template {templateId}" });

        return NoContent();
    }
}
