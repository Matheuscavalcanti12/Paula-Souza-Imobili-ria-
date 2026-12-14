using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace PaulaSouza.Controllers.Api;

[ApiController, Route("api/database")]
public sealed class HealthController(NpgsqlDataSource dataSource) : ControllerBase
{
    [HttpGet("health")]
    public async Task<IActionResult> Health(CancellationToken ct)
    { await using var connection = await dataSource.OpenConnectionAsync(ct); await using var command = new NpgsqlCommand("SELECT 1", connection); return Ok(new { status = "ok", database = (int?)await command.ExecuteScalarAsync(ct) }); }
}
