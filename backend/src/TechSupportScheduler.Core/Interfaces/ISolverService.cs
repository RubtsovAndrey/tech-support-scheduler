using TechSupportScheduler.Core.DTOs;

namespace TechSupportScheduler.Core.Interfaces;

public interface ISolverService
{
    Task<SolverResultDto> RunAsync(int year, int month);
}
