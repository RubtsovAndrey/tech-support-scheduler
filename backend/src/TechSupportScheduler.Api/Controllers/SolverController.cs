using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Entities;
using TechSupportScheduler.Core.Interfaces;
using TechSupportScheduler.Infrastructure.Data;

namespace TechSupportScheduler.Api.Controllers;

[ApiController]
[Route("api/solver")]
public class SolverController : ControllerBase
{
    private readonly ISolverService _solver;
    private readonly AppDbContext _db;
    private readonly ILogger<SolverController> _logger;

    public SolverController(ISolverService solver, AppDbContext db, ILogger<SolverController> logger)
    {
        _solver = solver;
        _db = db;
        _logger = logger;
    }

    [HttpPost("run")]
    public async Task<ActionResult<SolverResultDto>> Run([FromBody] RunSolverRequest request)
    {
        _logger.LogInformation("Solver run requested: year={Year}, month={Month}", request.Year, request.Month);
        try
        {
            var result = await _solver.RunAsync(request.Year, request.Month);
            _logger.LogInformation("Solver completed: success={Success}, penalty={Penalty}, duration={Duration}ms",
                result.Success, result.TotalPenalty, result.DurationMs);

            // Auto-save to DB
            var run = new SolverRun
            {
                Year = request.Year,
                Month = request.Month,
                Success = result.Success,
                DurationMs = result.DurationMs,
                TotalPenalty = result.TotalPenalty,
                UnfilledShifts = result.UnfilledShifts,
                TotalShifts = result.TotalShifts,
                ResultJson = JsonSerializer.Serialize(result, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase }),
                CreatedAt = DateTime.UtcNow,
            };
            _db.SolverRuns.Add(run);
            await _db.SaveChangesAsync();
            _logger.LogInformation("Solver run saved: id={Id}", run.Id);

            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Solver failed with exception");
            return StatusCode(500, new { detail = $"{ex.GetType().Name}: {ex.Message}" });
        }
    }

    [HttpGet("runs")]
    public async Task<ActionResult<List<SolverRunListDto>>> ListRuns([FromQuery] int? year, [FromQuery] int? month)
    {
        var query = _db.SolverRuns.AsQueryable();
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (month.HasValue) query = query.Where(r => r.Month == month.Value);

        var runs = await query
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new SolverRunListDto
            {
                Id = r.Id,
                Year = r.Year,
                Month = r.Month,
                Success = r.Success,
                DurationMs = r.DurationMs,
                TotalPenalty = r.TotalPenalty,
                UnfilledShifts = r.UnfilledShifts,
                TotalShifts = r.TotalShifts,
                CreatedAt = r.CreatedAt,
            })
            .Take(50)
            .ToListAsync();

        return Ok(runs);
    }

    [HttpGet("runs/latest")]
    public async Task<ActionResult<SolverResultDto>> GetLatest([FromQuery] int? year, [FromQuery] int? month)
    {
        var query = _db.SolverRuns.AsQueryable();
        if (year.HasValue) query = query.Where(r => r.Year == year.Value);
        if (month.HasValue) query = query.Where(r => r.Month == month.Value);

        var run = await query.OrderByDescending(r => r.CreatedAt).FirstOrDefaultAsync();
        if (run == null) return NotFound();

        var result = JsonSerializer.Deserialize<SolverResultDto>(run.ResultJson,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        return Ok(result);
    }

    [HttpGet("runs/{id:long}")]
    public async Task<ActionResult<SolverResultDto>> GetRun(long id)
    {
        var run = await _db.SolverRuns.FindAsync(id);
        if (run == null) return NotFound();

        var result = JsonSerializer.Deserialize<SolverResultDto>(run.ResultJson,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
        return Ok(result);
    }

    [HttpDelete("runs/{id:long}")]
    public async Task<ActionResult> DeleteRun(long id)
    {
        var run = await _db.SolverRuns.FindAsync(id);
        if (run == null) return NotFound();

        _db.SolverRuns.Remove(run);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
