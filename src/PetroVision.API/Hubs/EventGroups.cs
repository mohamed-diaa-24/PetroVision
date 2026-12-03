namespace PetroVision.API.Hubs;

public static class EventGroups
{
    public const string Owners = "owners";

    public static string Department(int departmentId) => $"dept-{departmentId}";
}
