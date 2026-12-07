using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.API.Services;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Email;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class FacilityManagementTests(FacilityManagementTests.FacilityApiFactory factory)
    : IClassFixture<FacilityManagementTests.FacilityApiFactory>
{
    private const string Departments = "/api/Departments";
    private const string Managers = "/api/Managers";

    [Fact]
    public async Task Owner_manages_departments_and_cannot_delete_a_department_with_operational_records()
    {
        using var owner = await SignedInAsync(DemoUsers.Owner);
        using var manager = await SignedInAsync(DemoUsers.Manager);

        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync(Departments, new { name = "Forbidden" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync(Managers)).StatusCode);

        var created = await owner.PostAsJsonAsync(Departments, new { name = " Utilities " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var department = await created.ReadAsync<DepartmentDto>();
        Assert.True(department.CanDelete);

        var route = $"{Departments}/{department.Id}";
        var renamed = await owner.PutAsJsonAsync(route, new { name = " Utilities East " });
        renamed.EnsureSuccessStatusCode();
        Assert.Equal("Utilities East", (await renamed.ReadAsync<DepartmentDto>()).Name);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PutAsJsonAsync(route, new { name = "unit 1" })).StatusCode);

        var all = await owner.GetFromJsonAsync<List<DepartmentDto>>(Departments);
        var inUse = all!.Single(row => row.Name == "Unit 1");
        Assert.True(inUse.ActiveManagers > 0);
        Assert.True(inUse.Cameras > 0);
        Assert.False(inUse.CanDelete);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.DeleteAsync($"{Departments}/{inUse.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(route)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task New_manager_sets_a_password_then_moves_departments_and_can_be_deactivated_and_restored()
    {
        using var owner = await SignedInAsync(DemoUsers.Owner);
        var all = await owner.GetFromJsonAsync<List<DepartmentDto>>(Departments);
        var original = all!.Single(department => department.Name == "Unit 1");
        var target = all!.Single(department => department.Name == "Unit 2");
        var input = new { fullName = "Maintenance Manager", employeeCode = "M-6001", email = "maint-manager@example.test", departmentId = original.Id };

        var created = await owner.PostAsJsonAsync(Managers, input);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var record = await created.ReadAsync<ManagerDto>();
        Assert.True(record.NeedsPasswordSetup);
        Assert.Equal(original.Id, record.DepartmentId);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(Managers, input)).StatusCode);
        var managerRoute = $"{Managers}/{record.Id}";

        using var manager = factory.CreateClient();
        const string password = "ManagerSetup42!";
        var beforeSetup = await manager.PostAsJsonAsync("/api/Auth/login", new { identifier = input.email, password });
        Assert.Equal(HttpStatusCode.Unauthorized, beforeSetup.StatusCode);
        (await manager.PostAsJsonAsync("/api/Auth/forgot-password", new { identifier = input.email })).EnsureSuccessStatusCode();
        var email = Assert.Single(factory.Messages, message => message.To == input.email);
        var code = Regex.Match(email.TextBody, @"\b\d{6}\b").Value;
        Assert.NotEmpty(code);
        (await manager.PostAsJsonAsync("/api/Auth/reset-password",
            new { identifier = input.email, code, newPassword = password })).EnsureSuccessStatusCode();

        manager.WithToken(await manager.LoginAsync((input.email, password)));
        var before = await manager.GetFromJsonAsync<UserDto>("/api/Auth/me");
        Assert.Equal("Manager", before!.Role);
        Assert.Equal(original.Id, before.DepartmentId);
        Assert.False(before.MustChangePassword);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PutAsJsonAsync(managerRoute, input)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.DeleteAsync(managerRoute)).StatusCode);

        var registry = factory.Services.GetRequiredService<OpenUserSessions>();
        var cancelled = false;
        using var session = registry.Register(record.Id, () => cancelled = true);
        (await owner.PutAsJsonAsync(managerRoute, input with { departmentId = target.Id })).EnsureSuccessStatusCode();
        Assert.True(cancelled);
        Assert.Equal(HttpStatusCode.Unauthorized, (await manager.GetAsync("/api/Auth/me")).StatusCode);

        manager.WithToken(await manager.LoginAsync((input.email, password)));
        var after = await manager.GetFromJsonAsync<UserDto>("/api/Auth/me");
        Assert.Equal(target.Id, after!.DepartmentId);
        var cameras = await manager.GetFromJsonAsync<List<CameraDto>>("/api/Cameras", HttpClientExtensions.Json);
        Assert.DoesNotContain(cameras!, camera => camera.Name == DemoUsers.Unit1PpeCamera);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(managerRoute)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await manager.GetAsync("/api/Auth/me")).StatusCode);
        var inactive = await owner.GetFromJsonAsync<ManagerDto>(managerRoute);
        Assert.Equal("Expired", inactive!.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.DeleteAsync($"{Departments}/{target.Id}")).StatusCode);

        (await owner.PostAsync(managerRoute + "/reactivate", null)).EnsureSuccessStatusCode();
        manager.WithToken(await manager.LoginAsync((input.email, password)));
        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync("/api/Auth/me")).StatusCode);
    }

    private async Task<HttpClient> SignedInAsync((string Email, string Password) account)
    {
        var client = factory.CreateClient();
        return client.WithToken(await client.LoginAsync(account));
    }

    public sealed class FacilityApiFactory : PetroVisionApiFactory
    {
        public ConcurrentQueue<EmailMessage> Messages { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(new CapturingEmailSender(Messages));
            });
        }
    }

    private sealed class CapturingEmailSender(ConcurrentQueue<EmailMessage> messages) : IEmailSender
    {
        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            messages.Enqueue(message);
            return Task.CompletedTask;
        }
    }
}
