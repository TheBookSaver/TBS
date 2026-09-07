using Microsoft.AspNetCore.Mvc;

namespace TBS.Services.CoreApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class MonitorController : ControllerBase
{
    [HttpGet("health")]
    public IActionResult Health() => Ok(new { status = "ok", utc = DateTime.UtcNow });

    [HttpGet("settings")]
    public IActionResult GetSettings()
        => Ok(); // TODO: Return FilterSettings from PostgreSQL

    [HttpPut("settings")]
    public IActionResult UpdateSettings([FromBody] object dto)
        => Ok(); // TODO: Persist to PostgreSQL, signal workers to reload
}