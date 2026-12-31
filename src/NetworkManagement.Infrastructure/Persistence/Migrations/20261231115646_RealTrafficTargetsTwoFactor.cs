using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NetworkManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RealTrafficTargetsTwoFactor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Earlier versions could generate traffic. The platform shows only real traffic now.
            // Kind is read inside EXEC, because this migration also removes the column.
            migrationBuilder.Sql("""
                EXEC('
                SELECT Id INTO #generated FROM Collectors WHERE Kind = ''Simulator'';
                DELETE FROM Anomalies WHERE CollectorId IN (SELECT Id FROM #generated);
                DELETE FROM Flows WHERE CollectorId IN (SELECT Id FROM #generated);
                DELETE FROM DnsQueries WHERE CollectorId IN (SELECT Id FROM #generated);
                DELETE FROM Connections WHERE CollectorId IN (SELECT Id FROM #generated);
                DELETE FROM TrafficSnapshots WHERE CollectorId IN (SELECT Id FROM #generated);
                DELETE FROM CollectorInterface WHERE CollectorId IN (SELECT Id FROM #generated);
                DELETE FROM Collectors WHERE Id IN (SELECT Id FROM #generated);
                ')
                """);

            // These keys were stored without encryption. The API creates encrypted ones; everybody signs in again.
            migrationBuilder.Sql("DELETE FROM DataProtectionKeys");

            migrationBuilder.DropIndex(
                name: "IX_Flows_TimeUtc",
                table: "Flows");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Collectors");

            migrationBuilder.AddColumn<long>(
                name: "LastTwoFactorStep",
                table: "Users",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<string>(
                name: "RecoveryCodes",
                table: "Users",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<bool>(
                name: "TwoFactorEnabled",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "TwoFactorSecret",
                table: "Users",
                type: "varchar(500)",
                unicode: false,
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Advice",
                table: "SecurityTestResult",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Process",
                table: "Flows",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Process",
                table: "Connections",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ServerName",
                table: "Connections",
                type: "varchar(255)",
                unicode: false,
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SecurityTargets",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Host = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: false),
                    Ports = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    HttpUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    DownloadUrl = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Scope = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    VerificationToken = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    VerifiedUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: true),
                    CreatedBy = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SecurityTargets", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Flows_TimeUtc",
                table: "Flows",
                column: "TimeUtc")
                .Annotation("SqlServer:Include", new[] { "SourceIp", "DestinationIp", "SourcePort", "DestinationPort", "Protocol", "Packets", "Bytes", "IsOutbound", "SynCount", "Process" });

            migrationBuilder.CreateIndex(
                name: "IX_SecurityTargets_Name",
                table: "SecurityTargets",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SecurityTargets");

            migrationBuilder.DropIndex(
                name: "IX_Flows_TimeUtc",
                table: "Flows");

            migrationBuilder.DropColumn(
                name: "LastTwoFactorStep",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "RecoveryCodes",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TwoFactorEnabled",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TwoFactorSecret",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Advice",
                table: "SecurityTestResult");

            migrationBuilder.DropColumn(
                name: "Process",
                table: "Flows");

            migrationBuilder.DropColumn(
                name: "Process",
                table: "Connections");

            migrationBuilder.DropColumn(
                name: "ServerName",
                table: "Connections");

            migrationBuilder.AddColumn<string>(
                name: "Kind",
                table: "Collectors",
                type: "varchar(30)",
                unicode: false,
                maxLength: 30,
                nullable: false,
                defaultValue: "Capture");

            migrationBuilder.CreateIndex(
                name: "IX_Flows_TimeUtc",
                table: "Flows",
                column: "TimeUtc")
                .Annotation("SqlServer:Include", new[] { "SourceIp", "DestinationIp", "SourcePort", "DestinationPort", "Protocol", "Packets", "Bytes", "IsOutbound", "SynCount" });
        }
    }
}
