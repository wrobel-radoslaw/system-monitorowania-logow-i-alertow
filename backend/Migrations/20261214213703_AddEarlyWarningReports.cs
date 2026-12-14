using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace backend.Migrations
{
    /// <inheritdoc />
    public partial class AddEarlyWarningReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "early_warning_episodes",
                columns: table => new
                {
                    episode_id = table.Column<string>(type: "text", nullable: false),
                    machine_id = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    baseline_warn_average = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    threshold = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false),
                    current_warn_count = table.Column<int>(type: "integer", nullable: false),
                    window_seconds = table.Column<int>(type: "integer", nullable: false),
                    baseline_window_count = table.Column<int>(type: "integer", nullable: false),
                    required_consecutive_windows = table.Column<int>(type: "integer", nullable: false),
                    rule_version = table.Column<string>(type: "text", nullable: false),
                    warning_reason = table.Column<string>(type: "text", nullable: false),
                    source_event_ids = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_early_warning_episodes", x => x.episode_id);
                });

            migrationBuilder.CreateTable(
                name: "early_warning_reports",
                columns: table => new
                {
                    report_id = table.Column<string>(type: "text", nullable: false),
                    episode_id = table.Column<string>(type: "text", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    summary = table.Column<string>(type: "text", nullable: true),
                    hypotheses = table.Column<string>(type: "jsonb", nullable: false),
                    recommended_checks = table.Column<string>(type: "jsonb", nullable: false),
                    data_limitations = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    error_message = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_early_warning_reports", x => x.report_id);
                    table.ForeignKey(
                        name: "FK_early_warning_reports_early_warning_episodes_episode_id",
                        column: x => x.episode_id,
                        principalTable: "early_warning_episodes",
                        principalColumn: "episode_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_early_warning_episodes_machine_status",
                table: "early_warning_episodes",
                columns: new[] { "machine_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_early_warning_reports_episode_version",
                table: "early_warning_reports",
                columns: new[] { "episode_id", "version" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "early_warning_reports");

            migrationBuilder.DropTable(
                name: "early_warning_episodes");
        }
    }
}
