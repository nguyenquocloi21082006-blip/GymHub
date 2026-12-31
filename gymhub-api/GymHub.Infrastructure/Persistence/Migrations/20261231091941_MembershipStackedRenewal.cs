using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GymHub.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MembershipStackedRenewal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:booking_status", "Booked,Cancelled,CheckedIn,NoShow,Waitlisted")
                .Annotation("Npgsql:Enum:membership_status", "Active,Expired,Extended,PendingPayment")
                .Annotation("Npgsql:Enum:user_role", "Admin,Member,Trainer")
                .OldAnnotation("Npgsql:Enum:booking_status", "Booked,Cancelled,CheckedIn,NoShow,Waitlisted")
                .OldAnnotation("Npgsql:Enum:membership_status", "Active,Expired,PendingPayment")
                .OldAnnotation("Npgsql:Enum:user_role", "Admin,Member,Trainer");

            migrationBuilder.AddColumn<Guid>(
                name: "extended_into_membership_id",
                table: "memberships",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "idx_memberships_extended_into",
                table: "memberships",
                column: "extended_into_membership_id");

            migrationBuilder.AddForeignKey(
                name: "FK_memberships_memberships_extended_into_membership_id",
                table: "memberships",
                column: "extended_into_membership_id",
                principalTable: "memberships",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_memberships_memberships_extended_into_membership_id",
                table: "memberships");

            migrationBuilder.DropIndex(
                name: "idx_memberships_extended_into",
                table: "memberships");

            migrationBuilder.DropColumn(
                name: "extended_into_membership_id",
                table: "memberships");

            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:Enum:booking_status", "Booked,Cancelled,CheckedIn,NoShow,Waitlisted")
                .Annotation("Npgsql:Enum:membership_status", "Active,Expired,PendingPayment")
                .Annotation("Npgsql:Enum:user_role", "Admin,Member,Trainer")
                .OldAnnotation("Npgsql:Enum:booking_status", "Booked,Cancelled,CheckedIn,NoShow,Waitlisted")
                .OldAnnotation("Npgsql:Enum:membership_status", "Active,Expired,Extended,PendingPayment")
                .OldAnnotation("Npgsql:Enum:user_role", "Admin,Member,Trainer");
        }
    }
}
