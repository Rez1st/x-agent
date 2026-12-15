using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XAgent.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ExtendAgentEventIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AgentEvents_AgentId_OccurredAt",
                table: "AgentEvents");

            migrationBuilder.CreateIndex(
                name: "IX_AgentEvents_AgentId_OccurredAt_Id",
                table: "AgentEvents",
                columns: new[] { "AgentId", "OccurredAt", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AgentEvents_AgentId_OccurredAt_Id",
                table: "AgentEvents");

            migrationBuilder.CreateIndex(
                name: "IX_AgentEvents_AgentId_OccurredAt",
                table: "AgentEvents",
                columns: new[] { "AgentId", "OccurredAt" });
        }
    }
}
