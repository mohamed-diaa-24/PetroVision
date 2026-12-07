using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetroVision.API.Extensions;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Controllers;

[ApiController]
[Authorize(Policy = Policies.Staff)]
[Route("api/[controller]")]
public sealed class TeamChatController(INotesService notes) : ControllerBase
{
    [HttpGet]
    public Task<List<TeamMessageDto>> Get([FromQuery] int? beforeId, CancellationToken ct)
        => notes.GetMessagesAsync(beforeId, ct);

    [HttpPost]
    public Task<TeamMessageDto> Send(SendTeamMessageDto dto, CancellationToken ct)
        => notes.SendMessageAsync(dto, ct);
}
