using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaFotografo.Infra.Data.Migrations
{
    /// <inheritdoc />
    public partial class Candidaturas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EVE_CANDIDATURA_ABERTA",
                table: "EVENTOS",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EVE_CANDIDATURA_PRAZO",
                table: "EVENTOS",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "EVE_CANDIDATURA_SO_GRUPOS",
                table: "EVENTOS",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "EVE_CANDIDATURA_VAGAS",
                table: "EVENTOS",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "EVENTOCANDIDATURAS",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ECA_ASSINANTE_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ECA_EVENTO_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ECA_MEMBRO_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ECA_STATUS = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EVENTOCANDIDATURAS", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EVENTOCANDIDATURAS_ASSINANTES_ECA_ASSINANTE_ID",
                        column: x => x.ECA_ASSINANTE_ID,
                        principalTable: "ASSINANTES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EVENTOCANDIDATURAS_EVENTOS_ECA_EVENTO_ID",
                        column: x => x.ECA_EVENTO_ID,
                        principalTable: "EVENTOS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EVENTOCANDIDATURAS_MEMBROS_ECA_MEMBRO_ID",
                        column: x => x.ECA_MEMBRO_ID,
                        principalTable: "MEMBROS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "GRUPOS",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    GRU_ASSINANTE_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    GRU_NOME = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    GRU_ATIVO = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GRUPOS", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GRUPOS_ASSINANTES_GRU_ASSINANTE_ID",
                        column: x => x.GRU_ASSINANTE_ID,
                        principalTable: "ASSINANTES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "EVENTOXGRUPO",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    EXG_ASSINANTE_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    EXG_EVENTO_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    EXG_GRUPO_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EVENTOXGRUPO", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EVENTOXGRUPO_ASSINANTES_EXG_ASSINANTE_ID",
                        column: x => x.EXG_ASSINANTE_ID,
                        principalTable: "ASSINANTES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EVENTOXGRUPO_EVENTOS_EXG_EVENTO_ID",
                        column: x => x.EXG_EVENTO_ID,
                        principalTable: "EVENTOS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_EVENTOXGRUPO_GRUPOS_EXG_GRUPO_ID",
                        column: x => x.EXG_GRUPO_ID,
                        principalTable: "GRUPOS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "GRUPOXMEMBRO",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    GXM_ASSINANTE_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    GXM_GRUPO_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    GXM_MEMBRO_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GRUPOXMEMBRO", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GRUPOXMEMBRO_ASSINANTES_GXM_ASSINANTE_ID",
                        column: x => x.GXM_ASSINANTE_ID,
                        principalTable: "ASSINANTES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GRUPOXMEMBRO_GRUPOS_GXM_GRUPO_ID",
                        column: x => x.GXM_GRUPO_ID,
                        principalTable: "GRUPOS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GRUPOXMEMBRO_MEMBROS_GXM_MEMBRO_ID",
                        column: x => x.GXM_MEMBRO_ID,
                        principalTable: "MEMBROS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_EVENTOCANDIDATURAS_ECA_ASSINANTE_ID_ECA_STATUS",
                table: "EVENTOCANDIDATURAS",
                columns: new[] { "ECA_ASSINANTE_ID", "ECA_STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_EVENTOCANDIDATURAS_ECA_EVENTO_ID_ECA_MEMBRO_ID",
                table: "EVENTOCANDIDATURAS",
                columns: new[] { "ECA_EVENTO_ID", "ECA_MEMBRO_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EVENTOCANDIDATURAS_ECA_MEMBRO_ID",
                table: "EVENTOCANDIDATURAS",
                column: "ECA_MEMBRO_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EVENTOXGRUPO_EXG_ASSINANTE_ID",
                table: "EVENTOXGRUPO",
                column: "EXG_ASSINANTE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_EVENTOXGRUPO_EXG_EVENTO_ID_EXG_GRUPO_ID",
                table: "EVENTOXGRUPO",
                columns: new[] { "EXG_EVENTO_ID", "EXG_GRUPO_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EVENTOXGRUPO_EXG_GRUPO_ID",
                table: "EVENTOXGRUPO",
                column: "EXG_GRUPO_ID");

            migrationBuilder.CreateIndex(
                name: "IX_GRUPOS_GRU_ASSINANTE_ID_GRU_NOME",
                table: "GRUPOS",
                columns: new[] { "GRU_ASSINANTE_ID", "GRU_NOME" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GRUPOXMEMBRO_GXM_ASSINANTE_ID_GXM_MEMBRO_ID",
                table: "GRUPOXMEMBRO",
                columns: new[] { "GXM_ASSINANTE_ID", "GXM_MEMBRO_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_GRUPOXMEMBRO_GXM_GRUPO_ID_GXM_MEMBRO_ID",
                table: "GRUPOXMEMBRO",
                columns: new[] { "GXM_GRUPO_ID", "GXM_MEMBRO_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GRUPOXMEMBRO_GXM_MEMBRO_ID",
                table: "GRUPOXMEMBRO",
                column: "GXM_MEMBRO_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EVENTOCANDIDATURAS");

            migrationBuilder.DropTable(
                name: "EVENTOXGRUPO");

            migrationBuilder.DropTable(
                name: "GRUPOXMEMBRO");

            migrationBuilder.DropTable(
                name: "GRUPOS");

            migrationBuilder.DropColumn(
                name: "EVE_CANDIDATURA_ABERTA",
                table: "EVENTOS");

            migrationBuilder.DropColumn(
                name: "EVE_CANDIDATURA_PRAZO",
                table: "EVENTOS");

            migrationBuilder.DropColumn(
                name: "EVE_CANDIDATURA_SO_GRUPOS",
                table: "EVENTOS");

            migrationBuilder.DropColumn(
                name: "EVE_CANDIDATURA_VAGAS",
                table: "EVENTOS");
        }
    }
}
