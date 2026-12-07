namespace PetroVision.API.Hubs;

// Client event names (keep in sync with frontend/js/realtime.js).
public static class EventNames
{
    public const string AlertCreated = "AlertCreated";
    public const string AlertUpdated = "AlertUpdated";
    public const string IncidentCreated = "IncidentCreated";
    public const string IncidentUpdated = "IncidentUpdated";
    public const string CameraStatusChanged = "CameraStatusChanged";
    public const string CamerasChanged = "CamerasChanged";
    public const string TeamRequestsChanged = "TeamRequestsChanged";
    public const string NotesChanged = "NotesChanged";
}
