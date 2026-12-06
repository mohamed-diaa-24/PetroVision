using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public sealed class IncidentQueryDto
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 50)]
    public int PageSize { get; set; } = 15;

    public IncidentStatus? Status { get; set; }
    public IncidentType? Type { get; set; }
}

public sealed record IncidentPageDto(List<IncidentDto> Items, int Page, int PageSize, int TotalItems, int TotalPages);
