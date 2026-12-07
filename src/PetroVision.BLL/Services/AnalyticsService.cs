using Microsoft.EntityFrameworkCore;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Context;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public class AnalyticsService(PetroVisionDbContext db, ICurrentUser user, TimeProvider time) : IAnalyticsService
{
    private const int MaxDays = 90;

    public async Task<AnalyticsDto> GetAsync(int days, int? departmentId)
    {
        if (days < 1 || days > MaxDays)
            throw new BadRequestException($"Days must be between 1 and {MaxDays}.");

        int? scope = user.Role == "Owner"
            ? departmentId
            : user.DepartmentId ?? throw new ForbiddenException("Your account is not assigned to a department yet.");

        var to = time.GetUtcNow().UtcDateTime;
        var from = to.Date.AddDays(1 - days);
        var previousFrom = from.AddDays(-days);
        var previousTo = to.AddDays(-days);
        var alerts = db.Alerts.AsNoTracking();
        var incidents = db.Incidents.AsNoTracking();
        if (scope is { } department)
        {
            alerts = alerts.Where(a => a.Camera.DepartmentId == department);
            incidents = incidents.Where(i => i.Camera.DepartmentId == department);
        }

        var previousCount = await alerts.CountAsync(a => a.CreatedAt >= previousFrom && a.CreatedAt < previousTo);
        var currentAlerts = alerts.Where(a => a.CreatedAt >= from && a.CreatedAt < to);
        var currentIncidents = incidents.Where(i => i.CreatedAt >= from && i.CreatedAt < to);

        var alertGroups = await currentAlerts
            .GroupBy(a => new { Day = a.CreatedAt.Date, a.Type, a.CameraId, Camera = a.Camera.Name })
            .Select(g => new { g.Key, Count = g.Count(), Dismissed = g.Count(a => a.Status == AlertStatus.Dismissed) })
            .ToListAsync();
        var incidentGroups = await currentIncidents
            .GroupBy(i => new { Day = i.CreatedAt.Date, i.Type, i.CameraId, Camera = i.Camera.Name })
            .Select(g => new { g.Key, Count = g.Count(), Open = g.Count(i => i.Status != IncidentStatus.Closed) })
            .ToListAsync();

        // A later dismissal overwrites HandledAt. Use the first audit action when one exists.
        var audits = db.AuditLogs.AsNoTracking().Where(l => l.CreatedAt >= from && l.CreatedAt <= to);
        var alertHandling = await currentAlerts.Where(a => a.HandledAt.HasValue)
            .Select(a => new
            {
                a.CreatedAt,
                First = audits.Where(l => l.EntityType == "Alert" && l.EntityId == a.Id && l.CreatedAt >= a.CreatedAt
                    && (l.Action == AuditAction.AlertAcknowledged || l.Action == AuditAction.AlertDismissed
                        || l.Action == AuditAction.AlertEscalated))
                    .Min(l => (DateTime?)l.CreatedAt) ?? a.HandledAt
            }).ToListAsync();
        var incidentHandling = await currentIncidents.Where(i => i.Status != IncidentStatus.Active)
            .Select(i => new
            {
                i.CreatedAt,
                First = audits.Where(l => l.EntityType == "Incident" && l.EntityId == i.Id && l.CreatedAt >= i.CreatedAt
                    && (l.Action == AuditAction.IncidentAcknowledged || l.Action == AuditAction.IncidentClosed
                        || l.Action == AuditAction.IncidentReassigned))
                    .Min(l => (DateTime?)l.CreatedAt) ?? i.ClosedAt
            }).ToListAsync();
        var seconds = alertHandling.Concat(incidentHandling)
            .Where(x => x.First >= x.CreatedAt && x.First <= to)
            .Select(x => (x.First!.Value - x.CreatedAt).TotalSeconds).ToList();

        var warningCount = alertGroups.Sum(g => g.Count);
        var incidentCount = incidentGroups.Sum(g => g.Count);
        var dismissed = alertGroups.Sum(g => g.Dismissed);
        var total = warningCount + incidentCount;
        var categories = alertGroups.Select(g => (Type: g.Key.Type.ToString(), g.Count))
            .Concat(incidentGroups.Select(g => (Type: g.Key.Type.ToString(), g.Count)))
            .GroupBy(row => row.Type)
            .Select(g => new CategoryShareDto { Type = g.Key, Count = g.Sum(x => x.Count) })
            .OrderByDescending(row => row.Count).ThenBy(row => row.Type).ToList();
        foreach (var category in categories)
            category.Percent = Math.Round(category.Count * 100.0 / total, 1);

        var alertsByDay = alertGroups.GroupBy(g => g.Key.Day).ToDictionary(g => g.Key, g => g.Sum(x => x.Count));
        var incidentsByDay = incidentGroups.GroupBy(g => g.Key.Day).ToDictionary(g => g.Key, g => g.Sum(x => x.Count));

        return new AnalyticsDto
        {
            From = from,
            To = to,
            Days = days,
            Warnings = warningCount,
            PreviousWarnings = previousCount,
            WarningsChangePercent = previousCount == 0 ? null : Math.Round((warningCount - previousCount) * 100.0 / previousCount, 1),
            Incidents = incidentCount,
            OpenIncidents = incidentGroups.Sum(g => g.Open),
            FalseAlarms = dismissed,
            FalseAlarmRate = warningCount == 0 ? 0 : Math.Round(dismissed * 100.0 / warningCount, 1),
            AvgAcknowledgeSeconds = seconds.Count == 0 ? null : Math.Round(seconds.Average()),
            ResponseSampleCount = seconds.Count,
            EventsPerDay = Enumerable.Range(0, days).Select(offset => from.AddDays(offset)).Select(day => new DailyEventsDto
            {
                Date = DateOnly.FromDateTime(day),
                Alerts = alertsByDay.GetValueOrDefault(day),
                Incidents = incidentsByDay.GetValueOrDefault(day)
            }).ToList(),
            Categories = categories,
            TopCameras = alertGroups.Select(g => (g.Key.CameraId, g.Key.Camera, Alerts: g.Count, Incidents: 0))
                .Concat(incidentGroups.Select(g => (g.Key.CameraId, g.Key.Camera, Alerts: 0, Incidents: g.Count)))
                .GroupBy(row => (row.CameraId, row.Camera))
                .Select(g => new CameraEventsDto
                {
                    CameraId = g.Key.CameraId, Camera = g.Key.Camera, Alerts = g.Sum(x => x.Alerts),
                    Incidents = g.Sum(x => x.Incidents), Events = g.Sum(x => x.Alerts + x.Incidents)
                }).OrderByDescending(row => row.Events).ThenBy(row => row.CameraId).Take(5).ToList()
        };
    }
}
