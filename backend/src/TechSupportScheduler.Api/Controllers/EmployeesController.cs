using Microsoft.AspNetCore.Mvc;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Interfaces;

namespace TechSupportScheduler.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EmployeesController : ControllerBase
{
    private readonly IEmployeeService _employeeService;
    private readonly IGoogleSheetsService _sheetsService;

    public EmployeesController(IEmployeeService employeeService, IGoogleSheetsService sheetsService)
    {
        _employeeService = employeeService;
        _sheetsService = sheetsService;
    }

    [HttpGet]
    public async Task<ActionResult<List<EmployeeListDto>>> GetAll([FromQuery] bool activeOnly = true)
    {
        var employees = await _employeeService.GetAllAsync(activeOnly);
        return Ok(employees);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<EmployeeDetailDto>> GetById(long id)
    {
        var employee = await _employeeService.GetByIdAsync(id);

        if (employee is null)
            return NotFound(new { message = $"Employee with id {id} not found" });

        return Ok(employee);
    }

    [HttpPost]
    public async Task<ActionResult<EmployeeDetailDto>> Create([FromBody] CreateEmployeeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            return BadRequest(new { message = "FirstName and LastName are required" });

        var employee = await _employeeService.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = employee.Id }, employee);
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<EmployeeDetailDto>> Update(long id, [FromBody] UpdateEmployeeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName))
            return BadRequest(new { message = "FirstName and LastName are required" });

        var employee = await _employeeService.UpdateAsync(id, request);

        if (employee is null)
            return NotFound(new { message = $"Employee with id {id} not found" });

        return Ok(employee);
    }

    [HttpPost("{id:long}/archive")]
    public async Task<ActionResult> Archive(long id)
    {
        var result = await _employeeService.ArchiveAsync(id);
        if (!result) return NotFound(new { message = $"Employee with id {id} not found" });
        return NoContent();
    }

    [HttpPost("{id:long}/restore")]
    public async Task<ActionResult> Restore(long id)
    {
        var result = await _employeeService.RestoreAsync(id);
        if (!result) return NotFound(new { message = $"Employee with id {id} not found" });
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<ActionResult> Delete(long id)
    {
        try
        {
            var result = await _employeeService.DeleteAsync(id);
            if (!result) return NotFound(new { message = $"Employee with id {id} not found" });
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("sync-from-sheets")]
    public async Task<ActionResult<SyncEmployeesResponse>> SyncFromSheets()
    {
        try
        {
            var wishSchedule = await _sheetsService.GetWishScheduleAsync();
            var names = wishSchedule.Employees.Select(e => e.Name).ToList();
            var result = await _employeeService.SyncFromNamesAsync(names);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Failed to sync from Google Sheets", detail = ex.Message });
        }
    }
}
