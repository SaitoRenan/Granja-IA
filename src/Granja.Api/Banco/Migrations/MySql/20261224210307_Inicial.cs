using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Granja.Api.Banco.Migrations.MySql
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Galinheiros",
                columns: table => new
                {
                    Codigo = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Bloco = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Linhagem = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AvesAlojadas = table.Column<int>(type: "int", nullable: false),
                    Nascimento = table.Column<DateOnly>(type: "date", nullable: false),
                    Entrada = table.Column<DateOnly>(type: "date", nullable: false),
                    Ordem = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Galinheiros", x => x.Codigo);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Simulacao",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Semente = table.Column<int>(type: "int", nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Galinheiros = table.Column<int>(type: "int", nullable: false),
                    ProblemasPorConta = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    DiasPassados = table.Column<int>(type: "int", nullable: false),
                    Modelo = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Versao = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Simulacao", x => x.Id);
                    table.CheckConstraint("CK_Simulacao_UmaLinha", "Id = 1");
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Usuarios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Nome = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Papel = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SenhaHash = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Alertas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Galinheiro = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AbertoEm = table.Column<DateOnly>(type: "date", nullable: false),
                    FechadoEm = table.Column<DateOnly>(type: "date", nullable: true),
                    Risco = table.Column<double>(type: "double", nullable: false),
                    Causa = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Texto = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DiasAbaixo = table.Column<int>(type: "int", nullable: false),
                    Confirmado = table.Column<bool>(type: "tinyint(1)", nullable: true),
                    CausaReal = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Observacao = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RetornoDe = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RetornoEm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Aberto = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true, computedColumnSql: "CASE WHEN FechadoEm IS NULL THEN Galinheiro END", stored: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Alertas", x => x.Id);
                    table.CheckConstraint("CK_Alertas_Risco", "Risco BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "FK_Alertas_Galinheiros_Galinheiro",
                        column: x => x.Galinheiro,
                        principalTable: "Galinheiros",
                        principalColumn: "Codigo",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Chamados",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Galinheiro = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Causa = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Titulo = table.Column<string>(type: "varchar(80)", maxLength: 80, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Texto = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Urgencia = table.Column<int>(type: "int", nullable: false),
                    AbertoEm = table.Column<DateOnly>(type: "date", nullable: false),
                    AbertoPor = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ResolvidoEm = table.Column<DateOnly>(type: "date", nullable: true),
                    Solucao = table.Column<string>(type: "varchar(1000)", maxLength: 1000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Chamados", x => x.Id);
                    table.CheckConstraint("CK_Chamados_Urgencia", "Urgencia BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_Chamados_Galinheiros_Galinheiro",
                        column: x => x.Galinheiro,
                        principalTable: "Galinheiros",
                        principalColumn: "Codigo",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "Lancamentos",
                columns: table => new
                {
                    Galinheiro = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Dia = table.Column<DateOnly>(type: "date", nullable: false),
                    Semana = table.Column<int>(type: "int", nullable: false),
                    AvesVivas = table.Column<int>(type: "int", nullable: false),
                    Ovos = table.Column<int>(type: "int", nullable: true),
                    Sujos = table.Column<int>(type: "int", nullable: true),
                    Mortas = table.Column<int>(type: "int", nullable: true),
                    RacaoKg = table.Column<double>(type: "double", nullable: true),
                    AguaL = table.Column<double>(type: "double", nullable: true),
                    Tmax = table.Column<double>(type: "double", nullable: true),
                    Tmin = table.Column<double>(type: "double", nullable: true),
                    Esperado = table.Column<double>(type: "double", nullable: true),
                    Risco = table.Column<double>(type: "double", nullable: true),
                    CausaProvavel = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lancamentos", x => new { x.Galinheiro, x.Dia });
                    table.ForeignKey(
                        name: "FK_Lancamentos_Galinheiros_Galinheiro",
                        column: x => x.Galinheiro,
                        principalTable: "Galinheiros",
                        principalColumn: "Codigo",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ProblemasCausados",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Galinheiro = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Causa = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Severidade = table.Column<double>(type: "double", nullable: false),
                    DepoisDeDias = table.Column<int>(type: "int", nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fim = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProblemasCausados", x => x.Id);
                    table.CheckConstraint("CK_ProblemasCausados_Severidade", "Severidade BETWEEN 0 AND 1");
                    table.ForeignKey(
                        name: "FK_ProblemasCausados_Galinheiros_Galinheiro",
                        column: x => x.Galinheiro,
                        principalTable: "Galinheiros",
                        principalColumn: "Codigo",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Alertas_Aberto",
                table: "Alertas",
                column: "Aberto",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Alertas_Galinheiro",
                table: "Alertas",
                column: "Galinheiro");

            migrationBuilder.CreateIndex(
                name: "IX_Chamados_Galinheiro",
                table: "Chamados",
                column: "Galinheiro");

            migrationBuilder.CreateIndex(
                name: "IX_Lancamentos_Dia",
                table: "Lancamentos",
                column: "Dia");

            migrationBuilder.CreateIndex(
                name: "IX_ProblemasCausados_Galinheiro",
                table: "ProblemasCausados",
                column: "Galinheiro");

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_Nome",
                table: "Usuarios",
                column: "Nome",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Alertas");

            migrationBuilder.DropTable(
                name: "Chamados");

            migrationBuilder.DropTable(
                name: "Lancamentos");

            migrationBuilder.DropTable(
                name: "ProblemasCausados");

            migrationBuilder.DropTable(
                name: "Simulacao");

            migrationBuilder.DropTable(
                name: "Usuarios");

            migrationBuilder.DropTable(
                name: "Galinheiros");
        }
    }
}
