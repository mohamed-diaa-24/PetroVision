namespace PetroVision.API.Hubs;

// kind: "signup" | "camera". Carries no personal data: managers reload their counters and lists.
public sealed record TeamRequestsChangedPayload(string Kind);
