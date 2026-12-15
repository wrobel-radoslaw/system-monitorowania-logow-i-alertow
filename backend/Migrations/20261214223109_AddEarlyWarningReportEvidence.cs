using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class AddEarlyWarningReportEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "evidence_json",
                table: "early_warning_reports",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{}'::jsonb");

            migrationBuilder.Sql("""
                UPDATE early_warning_reports
                SET status = 'GENERATION_FAILED',
                    error_message = 'Evidence snapshot was unavailable when this report version was migrated.'
                WHERE status IN ('GENERATION_PENDING', 'GENERATING');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "evidence_json",
                table: "early_warning_reports");
        }
    }
}
