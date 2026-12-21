using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pot.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveOtpRefPasswordHashColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_OneTimePassword_Reason_Username_RefCode",
                table: "OneTimePassword");

            migrationBuilder.DropColumn(
                name: "OtpCode",
                table: "OneTimePassword");

            migrationBuilder.DropColumn(
                name: "RefCode",
                table: "OneTimePassword");

            migrationBuilder.DropColumn(
                name: "TempPasswordHash",
                table: "OneTimePassword");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "OtpCode",
                table: "OneTimePassword",
                type: "character varying(6)",
                maxLength: 6,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RefCode",
                table: "OneTimePassword",
                type: "character varying(6)",
                maxLength: 6,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TempPasswordHash",
                table: "OneTimePassword",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OneTimePassword_Reason_Username_RefCode",
                table: "OneTimePassword",
                columns: new[] { "Reason", "Username", "RefCode" });
        }
    }
}
