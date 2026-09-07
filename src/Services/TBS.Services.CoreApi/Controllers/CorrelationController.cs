using Microsoft.AspNetCore.Mvc;

namespace TBS.Services.CoreApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CorrelationController : ControllerBase
{
    /// <summary>Returns pending operator decision queue from PostgreSQL correlation_queue.</summary>
    [HttpGet("queue")]
    public IActionResult GetQueue([FromQuery] int page = 1, [FromQuery] int size = 50)
        => Ok(Array.Empty<object>()); // TODO

    [HttpPost("{id:long}/approve")]
    public IActionResult Approve(long id, [FromBody] string? operatorNote = null)
        => Ok(); // TODO: Update status=ApprovedByOperator, set DecidedAt

    [HttpPost("{id:long}/reject")]
    public IActionResult Reject(long id, [FromBody] string? operatorNote = null)
        => Ok(); // TODO: Update status=RejectedByOperator
}