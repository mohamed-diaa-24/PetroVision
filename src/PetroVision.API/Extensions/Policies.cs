namespace PetroVision.API.Extensions;

public static class Policies
{
    public const string Staff = "Staff";                         // Manager or Agent (not Owner)
    public const string ManagerOnly = "ManagerOnly";
    public const string OwnerOnly = "OwnerOnly";
    public const string ManageCameras = "ManageCameras";
    public const string EditModelSettings = "EditModelSettings";
    public const string ReassignIncidents = "ReassignIncidents";
    public const string ViewTeamLogs = "ViewTeamLogs";
    public const string Reviewers = "Reviewers";                 // Manager or Owner
    public const string PostAnnouncements = "PostAnnouncements";
}
