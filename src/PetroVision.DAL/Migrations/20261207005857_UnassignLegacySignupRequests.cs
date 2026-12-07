using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PetroVision.DAL.Context;

namespace PetroVision.DAL.Migrations;

[DbContext(typeof(PetroVisionDbContext))]
[Migration("20261207005857_UnassignLegacySignupRequests")]
public sealed class UnassignLegacySignupRequests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Legacy pending roles and departments were selected by applicants.
        migrationBuilder.Sql("""
            UPDATE [Users]
            SET [Role] = 4, [DepartmentId] = NULL
            WHERE [Status] = 1 AND [Role] IN (1, 2);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // An applicant-selected assignment cannot be recovered from a reviewed request.
    }
}
