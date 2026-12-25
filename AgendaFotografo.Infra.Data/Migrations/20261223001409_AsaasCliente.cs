using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgendaFotografo.Infra.Data.Migrations
{
    /// <inheritdoc />
    public partial class AsaasCliente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ASS_ASAAS_AMBIENTE",
                table: "ASSINANTES",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ASS_ASAAS_CLIENTE",
                table: "ASSINANTES",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ASSINANTES_ASS_ASAAS_AMBIENTE_ASS_ASAAS_CLIENTE",
                table: "ASSINANTES",
                columns: new[] { "ASS_ASAAS_AMBIENTE", "ASS_ASAAS_CLIENTE" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ASSINANTES_ASS_ASAAS_AMBIENTE_ASS_ASAAS_CLIENTE",
                table: "ASSINANTES");

            migrationBuilder.DropColumn(
                name: "ASS_ASAAS_AMBIENTE",
                table: "ASSINANTES");

            migrationBuilder.DropColumn(
                name: "ASS_ASAAS_CLIENTE",
                table: "ASSINANTES");
        }
    }
}
