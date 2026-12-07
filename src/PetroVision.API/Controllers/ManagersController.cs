using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetroVision.API.Extensions;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Controllers;

[ApiController]
[Authorize(Policy = Policies.OwnerOnly)]
[Route("api/[controller]")]
public sealed class ManagersController(IManagerService managers) : ControllerBase
{
    [HttpGet]
    public Task<List<ManagerDto>> GetAll() => managers.GetAllAsync();

    [HttpGet("{id:int}")]
    public Task<ManagerDto> Get(int id) => managers.GetByIdAsync(id);

    [HttpPost]
    public async Task<ActionResult<ManagerDto>> Create(SaveManagerDto request)
    {
        var manager = await managers.CreateAsync(request);
        return CreatedAtAction(nameof(Get), new { id = manager.Id }, manager);
    }

    [HttpPut("{id:int}")]
    public Task<ManagerDto> Update(int id, SaveManagerDto request) => managers.UpdateAsync(id, request);

    // End access while retaining the manager's ID for incident history and auditing.
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await managers.SetActiveAsync(id, false);
        return NoContent();
    }

    [HttpPost("{id:int}/reactivate")]
    public Task<ManagerDto> Reactivate(int id) => managers.SetActiveAsync(id, true);
}
