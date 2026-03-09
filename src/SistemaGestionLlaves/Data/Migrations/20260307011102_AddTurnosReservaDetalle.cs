using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaGestionLlaves.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddTurnosReservaDetalle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Turno",
                columns: table => new
                {
                    id_turno = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nombre = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    hora_inicio = table.Column<TimeOnly>(type: "time", nullable: false),
                    hora_fin = table.Column<TimeOnly>(type: "time", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    es_jornada_completa = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    estado = table.Column<string>(type: "character varying(1)", maxLength: 1, nullable: false, defaultValue: "A")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Turno", x => x.id_turno);
                });

            migrationBuilder.CreateTable(
                name: "ReservaTurno",
                columns: table => new
                {
                    id_reserva_turno = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    id_reserva = table.Column<int>(type: "integer", nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    id_turno = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReservaTurno", x => x.id_reserva_turno);
                    table.ForeignKey(
                        name: "FK_ReservaTurno_Reserva_id_reserva",
                        column: x => x.id_reserva,
                        principalTable: "Reserva",
                        principalColumn: "id_reserva",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ReservaTurno_Turno_id_turno",
                        column: x => x.id_turno,
                        principalTable: "Turno",
                        principalColumn: "id_turno",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReservaTurno_FechaTurno",
                table: "ReservaTurno",
                columns: new[] { "fecha", "id_turno" });

            migrationBuilder.CreateIndex(
                name: "IX_ReservaTurno_id_turno",
                table: "ReservaTurno",
                column: "id_turno");

            migrationBuilder.CreateIndex(
                name: "UQ_ReservaTurno_ReservaFechaTurno",
                table: "ReservaTurno",
                columns: new[] { "id_reserva", "fecha", "id_turno" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Turno_Estado",
                table: "Turno",
                column: "estado");

            migrationBuilder.CreateIndex(
                name: "UQ_Turno_Nombre",
                table: "Turno",
                column: "nombre",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReservaTurno");

            migrationBuilder.DropTable(
                name: "Turno");
        }
    }
}
