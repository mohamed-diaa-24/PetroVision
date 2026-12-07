using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using PetroVision.API.Extensions;
using Microsoft.AspNetCore.Mvc;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Controllers;

[ApiController]
[Authorize(Policy = Policies.OwnerOnly)]
[Route("api/[controller]")]
public class DepartmentsController : ControllerBase
{
    private readonly IDepartmentService _departments;

    public DepartmentsController(IDepartmentService departments) => _departments = departments;

    [HttpGet]
    public async Task<ActionResult<List<DepartmentDto>>> GetAll() => Ok(await _departments.GetAllAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DepartmentDto>> Get(int id) => Ok(await _departments.GetByIdAsync(id));

    [HttpPost]
    public async Task<ActionResult<DepartmentDto>> Create(CreateDepartmentRequest request)
        {
        var department = await _departments.CreateAsync(request.Name);
        return CreatedAtAction(nameof(Get), new { id = department.Id }, department);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<DepartmentDto>> Rename(int id, CreateDepartmentRequest request)
        => Ok(await _departments.RenameAsync(id, request.Name));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _departments.DeleteAsync(id);
        return NoContent();
    }

    public sealed record CreateDepartmentRequest([Required, StringLength(100, MinimumLength = 2)] string Name);
}
