using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetroVision.API.Extensions;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Controllers;

// Owners receive access requests and can route agent requests to the appropriate department.
[ApiController]
[Authorize(Policy = Policies.Reviewers)]
[Route("api/[controller]")]
public class SignupRequestsController : ControllerBase
{
    private readonly ISignupReviewService _reviews;

    public SignupRequestsController(ISignupReviewService reviews) => _reviews = reviews;

    [HttpGet]
    public async Task<ActionResult<List<SignupRequestItemDto>>> GetPending() => Ok(await _reviews.GetPendingAsync());

    [HttpGet("{userId:int}")]
    public async Task<ActionResult<SignupRequestItemDto>> GetById(int userId) => Ok(await _reviews.GetByIdAsync(userId));

    [HttpPost("{userId:int}/approve")]
    public async Task<ActionResult<SignupRequestItemDto>> Approve(int userId, ApproveSignupDto dto)
        => Ok(await _reviews.ApproveAsync(userId, dto));

    [Authorize(Policy = Policies.OwnerOnly)]
    [HttpPost("{userId:int}/route")]
    public async Task<ActionResult<SignupRequestItemDto>> RouteToDepartment(int userId, RouteSignupDto dto)
        => Ok(await _reviews.RouteAsync(userId, dto.DepartmentId));

    [HttpPost("{userId:int}/reject")]
    public async Task<ActionResult<SignupRequestItemDto>> Reject(int userId, RejectRequestDto dto)
        => Ok(await _reviews.RejectAsync(userId, dto.Reason));
}
