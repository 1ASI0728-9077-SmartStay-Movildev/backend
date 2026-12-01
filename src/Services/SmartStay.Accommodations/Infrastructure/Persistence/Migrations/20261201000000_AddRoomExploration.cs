using Microsoft.EntityFrameworkCore.Migrations;

namespace SmartStay.Accommodations.Infrastructure.Persistence.Migrations;

public partial class AddRoomExploration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("exploration", "rooms", type: "json", nullable: true);
        migrationBuilder.AddColumn<int>("exploration_revision", "rooms", type: "int", nullable: false, defaultValue: 0);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("exploration_revision", "rooms");
        migrationBuilder.DropColumn("exploration", "rooms");
    }
}
