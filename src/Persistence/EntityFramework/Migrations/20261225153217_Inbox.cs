using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MUnique.OpenMU.Persistence.EntityFramework.Migrations
{
    /// <inheritdoc />
    public partial class Inbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "InboxEntry",
                schema: "data",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AttachmentsId = table.Column<Guid>(type: "uuid", nullable: true),
                    CharacterId = table.Column<Guid>(type: "uuid", nullable: false),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    SenderName = table.Column<string>(type: "text", nullable: false),
                    Subject = table.Column<string>(type: "text", nullable: false),
                    Reference = table.Column<string>(type: "text", nullable: true),
                    LetterId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ClaimedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxEntry", x => x.Id);
                    table.ForeignKey(
                        name: "FK_InboxEntry_Character_CharacterId",
                        column: x => x.CharacterId,
                        principalSchema: "data",
                        principalTable: "Character",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_InboxEntry_ItemStorage_AttachmentsId",
                        column: x => x.AttachmentsId,
                        principalSchema: "data",
                        principalTable: "ItemStorage",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InboxEntry_AttachmentsId",
                schema: "data",
                table: "InboxEntry",
                column: "AttachmentsId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InboxEntry_CharacterId_Number",
                schema: "data",
                table: "InboxEntry",
                columns: new[] { "CharacterId", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_InboxEntry_Reference",
                schema: "data",
                table: "InboxEntry",
                column: "Reference",
                unique: true);

            // The foreign key runs from the entry to its storage, so a cascade can't delete the storage. It's deferred to the
            // end of the transaction, because the application may delete the storage itself after the entry.
            migrationBuilder.Sql("""
                CREATE FUNCTION data.delete_inbox_attachments() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    DELETE FROM data."ItemStorage" WHERE "Id" = OLD."AttachmentsId";
                    RETURN NULL;
                END $$;
                """);
            migrationBuilder.Sql("""
                CREATE CONSTRAINT TRIGGER "TR_InboxEntry_DeleteAttachments" AFTER DELETE ON data."InboxEntry"
                DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION data.delete_inbox_attachments();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InboxEntry",
                schema: "data");

            migrationBuilder.Sql("DROP FUNCTION data.delete_inbox_attachments();");
        }
    }
}
