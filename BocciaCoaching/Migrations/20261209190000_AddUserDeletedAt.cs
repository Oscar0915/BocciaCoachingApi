using BocciaCoaching.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BocciaCoaching.Migrations
{
    /// <summary>
    /// ES: Agrega User.DeletedAt (cuentas eliminadas desde el back office).
    /// Es idempotente: si la columna ya existe (la crea también el mantenimiento al iniciar, o se
    /// agregó a mano) no hace nada, así que se puede aplicar sin romper la base de producción.
    /// </summary>
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20261209190000_AddUserDeletedAt")]
    public partial class AddUserDeletedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Procedimiento temporal: MySQL no tiene "ADD COLUMN IF NOT EXISTS" y las variables de
            // usuario (@x) requieren "Allow User Variables" en la cadena de conexión.
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS `__bc_add_user_deletedat`;");
            migrationBuilder.Sql("""
                CREATE PROCEDURE `__bc_add_user_deletedat`()
                BEGIN
                    IF NOT EXISTS (
                        SELECT 1 FROM information_schema.COLUMNS
                        WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'User' AND COLUMN_NAME = 'DeletedAt'
                    ) THEN
                        ALTER TABLE `User` ADD COLUMN `DeletedAt` datetime(6) NULL;
                    END IF;
                END
                """);
            migrationBuilder.Sql("CALL `__bc_add_user_deletedat`();");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS `__bc_add_user_deletedat`;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "DeletedAt", table: "User");
        }
    }
}
