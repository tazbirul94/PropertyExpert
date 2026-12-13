using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DamageAssessment.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "corporations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    api_key_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    webhook_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_corporations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "countries",
                columns: table => new
                {
                    code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    default_expert_threshold = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_countries", x => x.code);
                });

            migrationBuilder.CreateTable(
                name: "assessment_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    corporation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    external_order_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    country_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    estimated_damage_amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    damage_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    incident_date = table.Column<DateOnly>(type: "date", nullable: false),
                    is_emergency = table.Column<bool>(type: "boolean", nullable: false),
                    submitted_documents = table.Column<string[]>(type: "text[]", nullable: false),
                    documents = table.Column<string[]>(type: "text[]", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    route = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    routing_reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assessment_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_assessment_requests_corporations_corporation_id",
                        column: x => x.corporation_id,
                        principalTable: "corporations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "corporation_expert_damage_types",
                columns: table => new
                {
                    corporation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    damage_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_corporation_expert_damage_types", x => new { x.corporation_id, x.damage_type });
                    table.ForeignKey(
                        name: "FK_corporation_expert_damage_types_corporations_corporation_id",
                        column: x => x.corporation_id,
                        principalTable: "corporations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "corporation_countries",
                columns: table => new
                {
                    corporation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    country_code = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    expert_threshold_override = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_corporation_countries", x => new { x.corporation_id, x.country_code });
                    table.ForeignKey(
                        name: "FK_corporation_countries_corporations_corporation_id",
                        column: x => x.corporation_id,
                        principalTable: "corporations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_corporation_countries_countries_country_code",
                        column: x => x.country_code,
                        principalTable: "countries",
                        principalColumn: "code",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "assessment_request_history",
                columns: table => new
                {
                    version = table.Column<int>(type: "integer", nullable: false),
                    request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    trigger = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status_before = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    status_after = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    route_before = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    route_after = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assessment_request_history", x => new { x.request_id, x.version });
                    table.ForeignKey(
                        name: "FK_assessment_request_history_assessment_requests_request_id",
                        column: x => x.request_id,
                        principalTable: "assessment_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_assessment_requests_corporation_created",
                table: "assessment_requests",
                columns: new[] { "corporation_id", "created_at_utc", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ux_assessment_requests_corporation_external_order_id",
                table: "assessment_requests",
                columns: new[] { "corporation_id", "external_order_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_corporation_countries_country_code",
                table: "corporation_countries",
                column: "country_code");

            migrationBuilder.CreateIndex(
                name: "ux_corporations_api_key_hash",
                table: "corporations",
                column: "api_key_hash",
                unique: true);

            // ---- Hand-written part: history immutability (BL-76, BL-79a) and seed data (BL-05, BL-10..BL-15). ----

            // Audit history is append-only; the database refuses UPDATE and DELETE (row triggers do not fire on TRUNCATE).
            migrationBuilder.Sql("""
                CREATE FUNCTION assessment_request_history_is_append_only() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'assessment_request_history is append-only (% is not allowed)', TG_OP
                        USING ERRCODE = 'restrict_violation';
                END;
                $$;

                CREATE TRIGGER trg_assessment_request_history_append_only
                    BEFORE UPDATE OR DELETE ON assessment_request_history
                    FOR EACH ROW EXECUTE FUNCTION assessment_request_history_is_append_only();
                """);

            // Seed: plain rows, changeable with SQL without a deploy (BL-16). Development API keys (SHA-256 of
            // 'dev-key-corporation-a' / 'dev-key-corporation-b'); webhook URLs point at the compose echo receiver.
            migrationBuilder.Sql("""
                INSERT INTO countries (code, currency, default_expert_threshold) VALUES
                    ('DE', 'EUR', 10000), ('AU', 'AUD', 12000), ('US', 'USD', 15000);

                INSERT INTO corporations (id, name, api_key_hash, webhook_url) VALUES
                    ('a0000000-0000-0000-0000-00000000000a', 'A',
                     '20c4ba4766b0f5344de3721ccfba31aa1bbcc2a261b5aeec1d561cde12ffad20',
                     'http://webhook-receiver:8080/hooks/corporation-a'),
                    ('b0000000-0000-0000-0000-00000000000b', 'B',
                     '06b6bc85ead32bb0de028fcc4fa7c8666d9c6a3d71d4d90821b4c6d6a7795fd9',
                     'http://webhook-receiver:8080/hooks/corporation-b');

                INSERT INTO corporation_countries (corporation_id, country_code, expert_threshold_override) VALUES
                    ('a0000000-0000-0000-0000-00000000000a', 'DE', NULL),
                    ('a0000000-0000-0000-0000-00000000000a', 'AU', NULL),
                    ('a0000000-0000-0000-0000-00000000000a', 'US', NULL),
                    ('b0000000-0000-0000-0000-00000000000b', 'DE', 5000),
                    ('b0000000-0000-0000-0000-00000000000b', 'AU', NULL),
                    ('b0000000-0000-0000-0000-00000000000b', 'US', NULL);

                INSERT INTO corporation_expert_damage_types (corporation_id, damage_type) VALUES
                    ('a0000000-0000-0000-0000-00000000000a', 'Fire'),
                    ('b0000000-0000-0000-0000-00000000000b', 'Fire'),
                    ('b0000000-0000-0000-0000-00000000000b', 'Storm');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_assessment_request_history_append_only ON assessment_request_history;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS assessment_request_history_is_append_only();");

            migrationBuilder.DropTable(
                name: "assessment_request_history");

            migrationBuilder.DropTable(
                name: "corporation_countries");

            migrationBuilder.DropTable(
                name: "corporation_expert_damage_types");

            migrationBuilder.DropTable(
                name: "assessment_requests");

            migrationBuilder.DropTable(
                name: "countries");

            migrationBuilder.DropTable(
                name: "corporations");
        }
    }
}
