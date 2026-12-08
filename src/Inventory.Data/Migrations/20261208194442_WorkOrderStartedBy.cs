using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory.Data.Migrations
{
    public partial class WorkOrderStartedBy : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "StartedAt",
                table: "WorkOrders",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StartedById",
                table: "WorkOrders",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorkOrders_StartedById",
                table: "WorkOrders",
                column: "StartedById");

            migrationBuilder.AddForeignKey(
                name: "FK_WorkOrders_AspNetUsers_StartedById",
                table: "WorkOrders",
                column: "StartedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                UPDATE [w] SET [StartedById] = [a].[UserId], [StartedAt] = [a].[OccurredAt]
                FROM [WorkOrders] AS [w]
                CROSS APPLY (SELECT TOP 1 [UserId], [OccurredAt] FROM [AuditEntries]
                    WHERE [EntityType] = N'WorkOrder' AND [EntityId] = CAST([w].[Id] AS nvarchar(50)) AND [Summary] = N'Abierta a En curso'
                    ORDER BY [OccurredAt] DESC) AS [a]
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_WorkOrders_AspNetUsers_StartedById",
                table: "WorkOrders");

            migrationBuilder.DropIndex(
                name: "IX_WorkOrders_StartedById",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "StartedAt",
                table: "WorkOrders");

            migrationBuilder.DropColumn(
                name: "StartedById",
                table: "WorkOrders");
        }
    }
}
