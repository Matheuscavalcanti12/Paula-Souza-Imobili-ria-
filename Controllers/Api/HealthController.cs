using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace PaulaSouza.Controllers.Api;

[ApiController, Route("api/database")]
public sealed class HealthController(IConfiguration configuration) : ControllerBase
{
    [HttpGet("health")]
    public async Task<IActionResult> Health(CancellationToken ct)
    { await using var connection = new NpgsqlConnection(configuration.GetConnectionString("Default")); await connection.OpenAsync(ct); await using var command = new NpgsqlCommand("SELECT current_database()", connection); return Ok(new { status = "ok", database = (string?)await command.ExecuteScalarAsync(ct) }); }
}
