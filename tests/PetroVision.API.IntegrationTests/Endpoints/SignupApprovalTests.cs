using System.Net;
using System.Net.Http.Json;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.BLL.DTOs;
using PetroVision.DAL.Enums;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class SignupApprovalTests(PetroVisionApiFactory factory) : IClassFixture<PetroVisionApiFactory>
{
    private const string Requests = "/api/SignupRequests";
    private const string Departments = "/api/Departments";
    private const string Password = "AccessPass42!";

    [Fact]
    public async Task Signup_starts_unassigned_then_a_department_manager_can_approve_a_routed_agent()
    {
        using var applicant = factory.CreateClient();
        using var owner = await LoginAsync(DemoUsers.Owner);
        using var manager = await LoginAsync(DemoUsers.Manager);
        Assert.Equal(HttpStatusCode.Unauthorized, (await applicant.GetAsync(Departments)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.GetAsync(Departments)).StatusCode);

        var submission = await applicant.PostAsJsonAsync("/api/Auth/signup", new
        {
            fullName = "New Safety Applicant", employeeCode = "APP-42", email = "applicant42@example.com", password = Password,
            role = "Owner", departmentId = 1
        });
        submission.EnsureSuccessStatusCode();
        var pending = await owner.GetFromJsonAsync<List<SignupRequestItemDto>>(Requests, HttpClientExtensions.Json);
        var request = Assert.Single(pending!, item => item.EmployeeCode == "APP-42");
        Assert.Equal(UserRole.Unassigned, request.Role);
        Assert.Null(request.DepartmentId);
        var url = $"{Requests}/{request.UserId}";
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SignInAsync(applicant, "APP-42")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(url + "/approve", new { })).StatusCode);

        var units = await owner.GetFromJsonAsync<List<DepartmentDto>>(Departments);
        var unit1 = units!.Single(unit => unit.Name == "Unit 1");
        var unit2 = units!.Single(unit => unit.Name == "Unit 2");
        Assert.Equal(HttpStatusCode.Forbidden, (await manager.PostAsJsonAsync(url + "/route", new { departmentId = unit1.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(url + "/route", new { departmentId = unit2.Id })).StatusCode);
        (await owner.PostAsJsonAsync(url + "/route", new { departmentId = unit1.Id })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SignInAsync(applicant, "APP-42")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.PostAsJsonAsync(url + "/approve", new { role = "Manager", departmentId = unit1.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.PostAsJsonAsync(url + "/approve", new { role = "Agent", departmentId = unit2.Id })).StatusCode);
        (await manager.PostAsJsonAsync(url + "/approve", new { permissions = new[] { "ViewTeamLogs" } })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(url)).StatusCode);

        var login = await (await SignInAsync(applicant, "APP-42")).ReadAsync<LoginResponseDto>();
        Assert.Equal("Agent", login.User.Role);
        Assert.Equal(unit1.Id, login.User.DepartmentId);
        Assert.Equal(["ViewTeamLogs"], login.User.Permissions);
    }

    [Fact]
    public async Task Owner_can_create_a_facility_department_and_approve_its_manager()
    {
        using var applicant = factory.CreateClient();
        using var owner = await LoginAsync(DemoUsers.Owner);
        var created = await owner.PostAsJsonAsync(Departments, new { name = "  Process Safety  " });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var department = await created.ReadAsync<DepartmentDto>();
        Assert.Equal("Process Safety", department.Name);
        Assert.Equal(HttpStatusCode.Conflict, (await owner.PostAsJsonAsync(Departments, new { name = "process safety" })).StatusCode);

        (await applicant.PostAsJsonAsync("/api/Auth/signup", new
        {
            fullName = "Safety Manager Applicant", employeeCode = "APP-43", email = "applicant43@example.com", password = Password
        })).EnsureSuccessStatusCode();
        var requests = await owner.GetFromJsonAsync<List<SignupRequestItemDto>>(Requests, HttpClientExtensions.Json);
        var request = Assert.Single(requests!, item => item.EmployeeCode == "APP-43");
        var url = $"{Requests}/{request.UserId}/approve";
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PostAsJsonAsync(url, new { role = "Owner", departmentId = department.Id })).StatusCode);
        (await owner.PostAsJsonAsync(url, new { role = "Manager", departmentId = department.Id })).EnsureSuccessStatusCode();

        var login = await (await SignInAsync(applicant, "APP-43")).ReadAsync<LoginResponseDto>();
        Assert.Equal("Manager", login.User.Role);
        Assert.Equal(department.Id, login.User.DepartmentId);
    }

    private async Task<HttpClient> LoginAsync((string Email, string Password) account)
    {
        var client = factory.CreateClient();
        return client.WithToken(await client.LoginAsync(account));
    }

    private static Task<HttpResponseMessage> SignInAsync(HttpClient client, string identifier)
        => client.PostAsJsonAsync("/api/Auth/login", new { identifier, password = Password });
}
