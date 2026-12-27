using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaFotografo.Infra.Data.Migrations
{
    /// <inheritdoc />
    public partial class AsaasEventos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "ASN_PAGO_ATE",
                table: "ASSINATURAS",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ASN_PROXIMA_CONFERENCIA",
                table: "ASSINATURAS",
                type: "datetime",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ASAASEVENTOS",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    AEV_CODIGO = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AEV_TIPO = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AEV_CLIENTE = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AEV_DATA = table.Column<DateTime>(type: "datetime", nullable: true),
                    AEV_PROCESSADO_EM = table.Column<DateTime>(type: "datetime", nullable: true),
                    AEV_TENTATIVAS = table.Column<int>(type: "int", nullable: false),
                    AEV_PROXIMA_TENTATIVA = table.Column<DateTime>(type: "datetime", nullable: true),
                    AEV_ERRO = table.Column<string>(type: "varchar(60)", maxLength: 60, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ASAASEVENTOS", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ASSINATURAS_ASN_STATUS_ASN_PROXIMA_CONFERENCIA",
                table: "ASSINATURAS",
                columns: new[] { "ASN_STATUS", "ASN_PROXIMA_CONFERENCIA" });

            migrationBuilder.CreateIndex(
                name: "IX_ASAASEVENTOS_AEV_CODIGO",
                table: "ASAASEVENTOS",
                column: "AEV_CODIGO",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ASAASEVENTOS_AEV_PROCESSADO_EM_AEV_PROXIMA_TENTATIVA",
                table: "ASAASEVENTOS",
                columns: new[] { "AEV_PROCESSADO_EM", "AEV_PROXIMA_TENTATIVA" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ASAASEVENTOS");

            migrationBuilder.DropIndex(
                name: "IX_ASSINATURAS_ASN_STATUS_ASN_PROXIMA_CONFERENCIA",
                table: "ASSINATURAS");

            migrationBuilder.DropColumn(
                name: "ASN_PAGO_ATE",
                table: "ASSINATURAS");

            migrationBuilder.DropColumn(
                name: "ASN_PROXIMA_CONFERENCIA",
                table: "ASSINATURAS");
        }
    }
}
