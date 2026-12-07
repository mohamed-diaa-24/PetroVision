using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PetroVision.DAL.Context;

namespace PetroVision.DAL.Migrations;

[DbContext(typeof(PetroVisionDbContext))]
[Migration("20261207000417_RetireFloorPlanPermission")]
public sealed class RetireFloorPlanPermission : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("DELETE FROM [AgentPermissions] WHERE [Permission] = 2");

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Retired grants cannot safely be restored to accounts during a rollback.
    }
}
