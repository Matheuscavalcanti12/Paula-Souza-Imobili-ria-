using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using PaulaSouza.Data;
using PaulaSouza.Services;

namespace PaulaSouza.Controllers.Api;

[ApiController, Route("api/properties")]
public sealed class PropertiesController(IPropertyDatabaseService service) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PropertyListResponse>(StatusCodes.Status200OK)]
    public Task<PropertyListResponse> GetAll([FromQuery] PropertyQuery query, CancellationToken ct) => service.SearchAsync(query, ct);

    [HttpGet("{code}")]
    [ProducesResponseType<PropertyResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PropertyResponse>> Get(string code, CancellationToken ct) => (await service.GetAsync(code, ct)) is { } property ? Ok(property) : NotFound();

    [HttpPost, Authorize(Roles = "Admin")]
    [ProducesResponseType<PropertyResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PropertyResponse>> Create(SavePropertyRequest request, CancellationToken ct)
    { if (await service.GetAsync(request.Code, ct) is not null) return Conflict(new ProblemDetails { Title = "Código já cadastrado", Status = 409 }); var result = await service.CreateAsync(request, ct); return CreatedAtAction(nameof(Get), new { code = result.Code }, result); }

    [HttpPut("{code}"), Authorize(Roles = "Admin")]
    public async Task<ActionResult<PropertyResponse>> Update(string code, SavePropertyRequest request, CancellationToken ct) => (await service.UpdateAsync(code, request, ct)) is { } property ? Ok(property) : NotFound();

    [HttpDelete("{code}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string code, CancellationToken ct) => await service.DeleteAsync(code, ct) ? NoContent() : NotFound();
}
