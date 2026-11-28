using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Trocado.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ConfirmExistingUsers : Migration
    {
        /// <inheritdoc />
        // Migration só de DADOS: quem se cadastrou ANTES da verificação de e-mail existir não
        // recebeu link nenhum. Sem isto, essas contas ficariam trancadas para sempre no login.
        protected override void Up(MigrationBuilder migrationBuilder)
            => migrationBuilder.Sql("UPDATE users SET email_confirmed = TRUE WHERE email_confirmed = FALSE;");

        // Não há como saber quem foi confirmado por esta migration e quem confirmou pelo link
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
