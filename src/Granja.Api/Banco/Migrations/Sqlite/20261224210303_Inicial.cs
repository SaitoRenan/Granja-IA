using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Granja.Api.Banco.Migrations.Sqlite
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Galinheiros",
                columns: table => new
                {
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Bloco = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Linhagem = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    AvesAlojadas = table.Column<int>(type: "INTEGER", nullable: false),
                    Nascimento = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Entrada = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Ordem = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Galinheiros", x => x.Codigo);
                });

            migrationBuilder.CreateTable(
                name: "Simulacao",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    Semente = table.Column<int>(type: "INTEGER", nullable: false),
                    Inicio = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Galinheiros = table.Column<int>(type: "INTEGER", nullable: false),
                    ProblemasPorConta = table.Column<bool>(type: "INTEGER", nullable: false),
                    DiasPassados = table.Column<int>(type: "INTEGER", nullable: false),
                    Modelo = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Versao = table.Column<Guid>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Simulacao", x => x.Id);
                    table.CheckConstraint("CK_Simulacao_UmaLinha", "Id = 1");
                });

            migrationBuilder.CreateTable(
                name: "Usuarios",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Nome = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    Papel = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    SenhaHash = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Usuarios", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Alertas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Galinheiro = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    AbertoEm = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    FechadoEm = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Risco = table.Column<double>(type: "REAL", nullable: false),
                    Causa = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Texto = table.Column<string>(type: "TEXT", maxLength: 300, nullable: false),
                    DiasAbaixo = table.Column<int>(type: "INTEGER", nullable: false),
                    Confirmado = table.Column<bool>(type: "INTEGER", nullable: true),
                    CausaReal = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    Observacao = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                    RetornoDe = table.Column<string>(type: "TEXT", maxLength: 40, nullable: true),
                    RetornoEm = table.Column<DateTime>(type: "TEXT", nullable: true),
                    Aberto = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true, computedColumnSql: "CASE WHEN FechadoEm IS NULL THEN Galinheiro END", stored: true)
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
                });

            migrationBuilder.CreateTable(
                name: "Chamados",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Galinheiro = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Causa = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true),
                    Titulo = table.Column<string>(type: "TEXT", maxLength: 80, nullable: false),
                    Texto = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: false),
                    Urgencia = table.Column<int>(type: "INTEGER", nullable: false),
                    AbertoEm = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    AbertoPor = table.Column<string>(type: "TEXT", maxLength: 40, nullable: false),
                    ResolvidoEm = table.Column<DateOnly>(type: "TEXT", nullable: true),
                    Solucao = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true)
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
                });

            migrationBuilder.CreateTable(
                name: "Lancamentos",
                columns: table => new
                {
                    Galinheiro = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Dia = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Semana = table.Column<int>(type: "INTEGER", nullable: false),
                    AvesVivas = table.Column<int>(type: "INTEGER", nullable: false),
                    Ovos = table.Column<int>(type: "INTEGER", nullable: true),
                    Sujos = table.Column<int>(type: "INTEGER", nullable: true),
                    Mortas = table.Column<int>(type: "INTEGER", nullable: true),
                    RacaoKg = table.Column<double>(type: "REAL", nullable: true),
                    AguaL = table.Column<double>(type: "REAL", nullable: true),
                    Tmax = table.Column<double>(type: "REAL", nullable: true),
                    Tmin = table.Column<double>(type: "REAL", nullable: true),
                    Esperado = table.Column<double>(type: "REAL", nullable: true),
                    Risco = table.Column<double>(type: "REAL", nullable: true),
                    CausaProvavel = table.Column<string>(type: "TEXT", maxLength: 10, nullable: true)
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
                });

            migrationBuilder.CreateTable(
                name: "ProblemasCausados",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Galinheiro = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Causa = table.Column<string>(type: "TEXT", maxLength: 10, nullable: false),
                    Severidade = table.Column<double>(type: "REAL", nullable: false),
                    DepoisDeDias = table.Column<int>(type: "INTEGER", nullable: false),
                    Inicio = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    Fim = table.Column<DateOnly>(type: "TEXT", nullable: false)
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
                });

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
