namespace PetroVision.API.IntegrationTests.Infrastructure;

// Accounts created by DbSeeder (see src/PetroVision.DAL/Seed/DbSeeder.cs).
public static class DemoUsers
{
    public static readonly (string Email, string Password) Manager = ("manager@petrovision.com", "Manager@123");   // Unit 1
    public static readonly (string Email, string Password) Agent = ("ahmed@petrovision.com", "Agent@123");         // Unit 1
    public static readonly (string Email, string Password) Owner = ("owner@petrovision.com", "Owner@123");

    // "Cam 1" in Unit 1: PPE model enabled, threshold 0.7, cooldown 2 minutes.
    public const string Unit1PpeCamera = "Cam 1";
}
