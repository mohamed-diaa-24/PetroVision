using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using PetroVision.DAL.Context;

namespace PetroVision.DAL.Migrations;

[DbContext(typeof(PetroVisionDbContext))]
[Migration("20261207000000_ClassifySmokeIncidents")]
public sealed class ClassifySmokeIncidents : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Alert type 4 is Smoke. Incident type 4 is Other, so Smoke incidents use 5.
        migrationBuilder.Sql("""
            UPDATE i SET i.[Type] = 5
            FROM [Incidents] AS i
            INNER JOIN [Alerts] AS a ON i.[SourceAlertId] = a.[Id]
            WHERE i.[Type] = 3 AND a.[Type] = 4;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE [Incidents]
            SET [Type] = CASE WHEN [SourceAlertId] IS NULL THEN 4 ELSE 3 END
            WHERE [Type] = 5;
            """);
    }
}
