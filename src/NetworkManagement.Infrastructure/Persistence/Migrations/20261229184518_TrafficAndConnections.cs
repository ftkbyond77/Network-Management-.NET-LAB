using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NetworkManagement.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TrafficAndConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Collectors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Kind = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    MachineName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    LastSeenUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    IsRunning = table.Column<bool>(type: "bit", nullable: false),
                    RunningInterface = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    PacketsDropped = table.Column<long>(type: "bigint", nullable: false),
                    ShouldRun = table.Column<bool>(type: "bit", nullable: false),
                    WantedInterface = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Filter = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Collectors", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CollectorInterface",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CollectorId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Addresses = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    IsUp = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CollectorInterface", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CollectorInterface_Collectors_CollectorId",
                        column: x => x.CollectorId,
                        principalTable: "Collectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Connections",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CollectorId = table.Column<int>(type: "int", nullable: false),
                    Key = table.Column<string>(type: "varchar(120)", unicode: false, maxLength: 120, nullable: false),
                    Protocol = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    ClientIp = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: false),
                    ClientPort = table.Column<int>(type: "int", nullable: false),
                    ServerIp = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: false),
                    ServerPort = table.Column<int>(type: "int", nullable: false),
                    State = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    FirstSeenUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    LastSeenUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    BytesToServer = table.Column<long>(type: "bigint", nullable: false),
                    BytesToClient = table.Column<long>(type: "bigint", nullable: false),
                    Packets = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Connections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Connections_Collectors_CollectorId",
                        column: x => x.CollectorId,
                        principalTable: "Collectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DnsQueries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CollectorId = table.Column<int>(type: "int", nullable: false),
                    TimeUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    Name = table.Column<string>(type: "varchar(255)", unicode: false, maxLength: 255, nullable: false),
                    Count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DnsQueries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DnsQueries_Collectors_CollectorId",
                        column: x => x.CollectorId,
                        principalTable: "Collectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Flows",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CollectorId = table.Column<int>(type: "int", nullable: false),
                    InterfaceName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TimeUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    SourceIp = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: false),
                    DestinationIp = table.Column<string>(type: "varchar(45)", unicode: false, maxLength: 45, nullable: false),
                    SourcePort = table.Column<int>(type: "int", nullable: false),
                    DestinationPort = table.Column<int>(type: "int", nullable: false),
                    Protocol = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    IsOutbound = table.Column<bool>(type: "bit", nullable: false),
                    Packets = table.Column<long>(type: "bigint", nullable: false),
                    Bytes = table.Column<long>(type: "bigint", nullable: false),
                    SynCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Flows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Flows_Collectors_CollectorId",
                        column: x => x.CollectorId,
                        principalTable: "Collectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TrafficSnapshots",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    BatchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CollectorId = table.Column<int>(type: "int", nullable: false),
                    InterfaceName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TimeUtc = table.Column<DateTime>(type: "datetime2(3)", precision: 3, nullable: false),
                    DurationMs = table.Column<double>(type: "float", nullable: false),
                    BytesIn = table.Column<long>(type: "bigint", nullable: false),
                    BytesOut = table.Column<long>(type: "bigint", nullable: false),
                    PacketsIn = table.Column<long>(type: "bigint", nullable: false),
                    PacketsOut = table.Column<long>(type: "bigint", nullable: false),
                    PacketsDropped = table.Column<long>(type: "bigint", nullable: false),
                    TcpBytes = table.Column<long>(type: "bigint", nullable: false),
                    UdpBytes = table.Column<long>(type: "bigint", nullable: false),
                    IcmpBytes = table.Column<long>(type: "bigint", nullable: false),
                    OtherBytes = table.Column<long>(type: "bigint", nullable: false),
                    TcpPackets = table.Column<long>(type: "bigint", nullable: false),
                    UdpPackets = table.Column<long>(type: "bigint", nullable: false),
                    IcmpPackets = table.Column<long>(type: "bigint", nullable: false),
                    OtherPackets = table.Column<long>(type: "bigint", nullable: false),
                    SizeUpTo127 = table.Column<long>(type: "bigint", nullable: false),
                    SizeUpTo511 = table.Column<long>(type: "bigint", nullable: false),
                    SizeUpTo1023 = table.Column<long>(type: "bigint", nullable: false),
                    SizeLarger = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TrafficSnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TrafficSnapshots_Collectors_CollectorId",
                        column: x => x.CollectorId,
                        principalTable: "Collectors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CollectorInterface_CollectorId",
                table: "CollectorInterface",
                column: "CollectorId");

            migrationBuilder.CreateIndex(
                name: "IX_Collectors_Name",
                table: "Collectors",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Connections_CollectorId_Key",
                table: "Connections",
                columns: new[] { "CollectorId", "Key" });

            migrationBuilder.CreateIndex(
                name: "IX_Connections_FirstSeenUtc",
                table: "Connections",
                column: "FirstSeenUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Connections_LastSeenUtc",
                table: "Connections",
                column: "LastSeenUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Connections_State_LastSeenUtc",
                table: "Connections",
                columns: new[] { "State", "LastSeenUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DnsQueries_CollectorId",
                table: "DnsQueries",
                column: "CollectorId");

            migrationBuilder.CreateIndex(
                name: "IX_DnsQueries_TimeUtc",
                table: "DnsQueries",
                column: "TimeUtc")
                .Annotation("SqlServer:Include", new[] { "Name", "Count" });

            migrationBuilder.CreateIndex(
                name: "IX_Flows_CollectorId",
                table: "Flows",
                column: "CollectorId");

            migrationBuilder.CreateIndex(
                name: "IX_Flows_TimeUtc",
                table: "Flows",
                column: "TimeUtc")
                .Annotation("SqlServer:Include", new[] { "SourceIp", "DestinationIp", "SourcePort", "DestinationPort", "Protocol", "Packets", "Bytes", "IsOutbound", "SynCount" });

            migrationBuilder.CreateIndex(
                name: "IX_TrafficSnapshots_BatchId",
                table: "TrafficSnapshots",
                column: "BatchId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrafficSnapshots_CollectorId",
                table: "TrafficSnapshots",
                column: "CollectorId");

            migrationBuilder.CreateIndex(
                name: "IX_TrafficSnapshots_TimeUtc",
                table: "TrafficSnapshots",
                column: "TimeUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CollectorInterface");

            migrationBuilder.DropTable(
                name: "Connections");

            migrationBuilder.DropTable(
                name: "DnsQueries");

            migrationBuilder.DropTable(
                name: "Flows");

            migrationBuilder.DropTable(
                name: "TrafficSnapshots");

            migrationBuilder.DropTable(
                name: "Collectors");
        }
    }
}
