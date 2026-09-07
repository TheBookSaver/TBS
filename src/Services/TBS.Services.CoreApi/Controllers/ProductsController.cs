using Microsoft.AspNetCore.Mvc;

namespace TBS.Services.CoreApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController : ControllerBase
{
    [HttpGet]
    public IActionResult GetAll([FromQuery] int page = 1, [FromQuery] int size = 50)
        => Ok(Array.Empty<object>()); // TODO: Query PostgreSQL via Dapper

    [HttpGet("{id:long}")]
    public IActionResult GetById(long id)
        => Ok(); // TODO

    [HttpPost]
    public IActionResult Create([FromBody] object dto)
        => Created(string.Empty, null); // TODO

    [HttpPut("{id:long}")]
    public IActionResult Update(long id, [FromBody] object dto)
        => Ok(); // TODO

    [HttpDelete("{id:long}")]
    public IActionResult Deactivate(long id)
        => Ok(); // TODO
}