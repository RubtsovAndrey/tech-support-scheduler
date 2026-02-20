using Microsoft.AspNetCore.Mvc;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Interfaces;

namespace TechSupportScheduler.Api.Controllers;

[ApiController]
[Route("api/sheets")]
public class GoogleSheetsController : ControllerBase
{
    private readonly IGoogleSheetsService _sheetsService;

    public GoogleSheetsController(IGoogleSheetsService sheetsService)
    {
        _sheetsService = sheetsService;
    }

    [HttpPost("export-schedule")]
    public async Task<IActionResult> ExportSchedule([FromBody] ExportScheduleRequest request)
    {
        try
        {
            var result = await _sheetsService.ExportScheduleAsync(request);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Failed to export schedule", detail = ex.Message });
        }
    }

    [HttpGet("wish-schedule")]
    public async Task<IActionResult> GetWishSchedule()
    {
        try
        {
            var result = await _sheetsService.GetWishScheduleAsync();
            return Ok(result);
        }
        catch (FileNotFoundException ex)
        {
            return StatusCode(500, new { error = "Credentials file not found", detail = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Failed to read Google Sheet", detail = ex.Message });
        }
    }

    [HttpGet("skeleton-template")]
    public async Task<IActionResult> GetSkeletonTemplate()
    {
        try
        {
            var result = await _sheetsService.GetSkeletonTemplateAsync();
            return Ok(result);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Failed to read skeleton template", detail = ex.Message });
        }
    }

    [HttpGet("vacations")]
    public async Task<IActionResult> GetVacations()
    {
        try
        {
            var result = await _sheetsService.GetVacationsAsync();
            return Ok(result);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Failed to read vacations", detail = ex.Message });
        }
    }

    [HttpGet("debug")]
    public async Task<IActionResult> DebugRawData(
        [FromQuery] int startRow = 0, [FromQuery] int endRow = 10,
        [FromQuery] int startCol = 0, [FromQuery] int endCol = 30)
    {
        try
        {
            var result = await _sheetsService.DebugRawDataAsync(startRow, endRow, startCol, endCol);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }

    [HttpGet("debug-sheet")]
    public async Task<IActionResult> DebugSheet(
        [FromQuery] string sheet = "Отпуска 2026",
        [FromQuery] int startRow = 0, [FromQuery] int endRow = 10,
        [FromQuery] int startCol = 0, [FromQuery] int endCol = 10)
    {
        try
        {
            var result = await _sheetsService.DebugSheetAsync(sheet, startRow, endRow, startCol, endCol);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.Message });
        }
    }
}
