using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using PaulaSouza.Data;
using PaulaSouza.Services;

namespace PaulaSouza.Controllers.Api;

[ApiController, Route("api/properties")]
public sealed class PropertiesController(IPropertyDatabaseService service) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PublicPropertyListResponse>(StatusCodes.Status200OK)]
    public Task<PublicPropertyListResponse> GetAll([FromQuery] PropertyQuery query, CancellationToken ct) => service.SearchPublicAsync(query, ct);

    [HttpGet("{code}")]
    [ProducesResponseType<PublicPropertyResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PublicPropertyResponse>> Get(string code, CancellationToken ct) => (await service.GetPublicAsync(code, ct)) is { } property ? Ok(property) : NotFound();

    [HttpPost, Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    [ProducesResponseType<AdminPropertyResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AdminPropertyResponse>> Create(AdminPropertyRequest request, CancellationToken ct)
    { if (await service.GetAdminAsync(request.Code, ct) is not null) return Conflict(new ProblemDetails { Title = "Código já cadastrado", Status = 409 }); var result = await service.CreateAsync(request, ct); return CreatedAtAction(nameof(GetAdmin), new { code = result.Code }, result); }

    [HttpGet("admin/{code}"), Authorize(Roles = "Admin")]
    [ProducesResponseType<AdminPropertyResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AdminPropertyResponse>> GetAdmin(string code, CancellationToken ct) => (await service.GetAdminAsync(code, ct)) is { } property ? Ok(property) : NotFound();

    [HttpPut("{code}"), Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<ActionResult<AdminPropertyResponse>> Update(string code, AdminPropertyRequest request, CancellationToken ct) => (await service.UpdateAsync(code, request, ct)) is { } property ? Ok(property) : NotFound();

    [HttpDelete("{code}"), Authorize(Roles = "Admin"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string code, CancellationToken ct) => await service.DeleteAsync(code, ct) ? NoContent() : NotFound();
}
