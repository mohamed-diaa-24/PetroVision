using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PetroVision.DAL.Migrations
{
    /// <summary>
    /// Mute becomes time-limited with a reason: IsMuted (bit) -> MutedUntil + MuteReason.
    /// A camera muted before this migration stays muted for one more hour, then the mute ends by itself.
    /// </summary>
    public partial class TimeLimitedCameraMute : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "MutedUntil",
                table: "Cameras",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MuteReason",
                table: "Cameras",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE [Cameras] SET [MutedUntil] = DATEADD(HOUR, 1, SYSUTCDATETIME()), " +
                "[MuteReason] = N'Muted before mutes had an end time' WHERE [IsMuted] = 1");

            migrationBuilder.DropColumn(
                name: "IsMuted",
                table: "Cameras");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsMuted",
                table: "Cameras",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("UPDATE [Cameras] SET [IsMuted] = 1 WHERE [MutedUntil] > SYSUTCDATETIME()");

            migrationBuilder.DropColumn(
                name: "MutedUntil",
                table: "Cameras");

            migrationBuilder.DropColumn(
                name: "MuteReason",
                table: "Cameras");
        }
    }
}
