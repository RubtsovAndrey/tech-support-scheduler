using Microsoft.AspNetCore.Mvc;
using TechSupportScheduler.Core.DTOs;
using TechSupportScheduler.Core.Interfaces;

namespace TechSupportScheduler.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StationsController : ControllerBase
{
    private readonly IStationService _stationService;

    public StationsController(IStationService stationService)
    {
        _stationService = stationService;
    }

    [HttpGet]
    public async Task<ActionResult<List<StationListDto>>> GetAll()
    {
        var stations = await _stationService.GetAllAsync();
        return Ok(stations);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<StationDetailDto>> GetById(long id)
    {
        var station = await _stationService.GetByIdAsync(id);

        if (station is null)
            return NotFound(new { message = $"Station with id {id} not found" });

        return Ok(station);
    }

    [HttpPost]
    public async Task<ActionResult<StationDetailDto>> Create([FromBody] CreateStationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Name is required" });

        try
        {
            var station = await _stationService.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = station.Id }, station);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<StationDetailDto>> Update(long id, [FromBody] UpdateStationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new { message = "Name is required" });

        try
        {
            var station = await _stationService.UpdateAsync(id, request);

            if (station is null)
                return NotFound(new { message = $"Station with id {id} not found" });

            return Ok(station);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpDelete("{id:long}")]
    public async Task<ActionResult> Delete(long id)
    {
        try
        {
            var result = await _stationService.DeleteAsync(id);

            if (!result)
                return NotFound(new { message = $"Station with id {id} not found" });

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}
