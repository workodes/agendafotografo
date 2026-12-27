using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaFotografo.Infra.Data.Migrations
{
    /// <inheritdoc />
    public partial class Assinaturas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ASSINATURAS",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ASN_ASSINANTE_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ASN_PLANO_ID = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ASN_VALOR = table.Column<decimal>(type: "decimal(12,2)", nullable: false),
                    ASN_PRIMEIRA_COBRANCA = table.Column<DateOnly>(type: "date", nullable: false),
                    ASN_STATUS = table.Column<int>(type: "int", nullable: false),
                    ASN_AMBIENTE = table.Column<int>(type: "int", nullable: false),
                    ASN_CLIENTE = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ASN_CHECKOUT = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ASN_CHECKOUT_LINK = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ASN_CHECKOUT_VALIDADE = table.Column<DateTime>(type: "datetime", nullable: false),
                    ASN_CODIGO = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ASSINATURAS", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ASSINATURAS_ASSINANTES_ASN_ASSINANTE_ID",
                        column: x => x.ASN_ASSINANTE_ID,
                        principalTable: "ASSINANTES",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ASSINATURAS_PLANOS_ASN_PLANO_ID",
                        column: x => x.ASN_PLANO_ID,
                        principalTable: "PLANOS",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ASSINATURAS_ASN_AMBIENTE_ASN_CHECKOUT",
                table: "ASSINATURAS",
                columns: new[] { "ASN_AMBIENTE", "ASN_CHECKOUT" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ASSINATURAS_ASN_AMBIENTE_ASN_CODIGO",
                table: "ASSINATURAS",
                columns: new[] { "ASN_AMBIENTE", "ASN_CODIGO" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ASSINATURAS_ASN_ASSINANTE_ID_ASN_AMBIENTE_ASN_STATUS",
                table: "ASSINATURAS",
                columns: new[] { "ASN_ASSINANTE_ID", "ASN_AMBIENTE", "ASN_STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_ASSINATURAS_ASN_PLANO_ID",
                table: "ASSINATURAS",
                column: "ASN_PLANO_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ASSINATURAS");
        }
    }
}
