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

    [HttpPost]
    public async Task<ActionResult<DepartmentDto>> Create(CreateDepartmentRequest request)
        => StatusCode(StatusCodes.Status201Created, await _departments.CreateAsync(request.Name));

    public sealed record CreateDepartmentRequest([Required, StringLength(100, MinimumLength = 2)] string Name);
}
