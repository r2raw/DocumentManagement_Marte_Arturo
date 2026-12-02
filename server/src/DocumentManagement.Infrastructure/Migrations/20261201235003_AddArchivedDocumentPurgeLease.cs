using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DocumentManagement.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddArchivedDocumentPurgeLease : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PurgeLeaseUntilUtc",
                table: "documents",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_documents_IsArchived_PurgeLeaseUntilUtc_UpdatedAtUtc_Id",
                table: "documents",
                columns: new[] { "IsArchived", "PurgeLeaseUntilUtc", "UpdatedAtUtc", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_documents_IsArchived_PurgeLeaseUntilUtc_UpdatedAtUtc_Id",
                table: "documents");

            migrationBuilder.DropColumn(
                name: "PurgeLeaseUntilUtc",
                table: "documents");
        }
    }
}
