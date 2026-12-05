using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SafyaClinic.Infrastructure.Data;

#nullable disable

namespace SafyaClinic.Infrastructure.Migrations
{
    /// <summary>
    /// N1a (data only, no schema change). The built-in "Doctors" group can see the nutrition screens and create,
    /// edit and deactivate packages. The start-up seeder only adds permissions that are new to the catalogue, so
    /// existing databases get the grants here; nothing is removed, and a grant already there is skipped. On an
    /// empty database the group doesn't exist yet and this changes nothing; the seeder creates it with the full set.
    /// The codes are written out so this migration never changes later.
    /// Hand-written: the model is unchanged, so there's no target-model snapshot.
    /// </summary>
    [DbContext(typeof(SafyaDbContext))]
    [Migration("20261205180000_DoctorsManageNutritionPackages")]
    public partial class DoctorsManageNutritionPackages : Migration
    {
        private const string Codes = "(N'Nutrition.View'), (N'Nutrition.ManagePackages')";

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "INSERT INTO [GroupPermissions] ([GroupId], [PermissionCode]) " +
                "SELECT g.[Id], c.[Code] FROM [PermissionGroups] g " +
                $"CROSS JOIN (VALUES {Codes}) AS c([Code]) " +
                "WHERE g.[SystemKey] = N'Doctor' " +
                "AND EXISTS (SELECT 1 FROM [Permissions] p WHERE p.[Code] = c.[Code]) " +
                "AND NOT EXISTS (SELECT 1 FROM [GroupPermissions] gp WHERE gp.[GroupId] = g.[Id] AND gp.[PermissionCode] = c.[Code]);");

            migrationBuilder.Sql(
                "UPDATE [PermissionGroups] SET [Description] = N'Consultations, medical records, lab requests, nutrition packages and their own payment report' " +
                "WHERE [SystemKey] = N'Doctor' AND [Description] = N'Consultations, medical records, lab requests and their own payment report';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "DELETE gp FROM [GroupPermissions] gp JOIN [PermissionGroups] g ON g.[Id] = gp.[GroupId] " +
                "WHERE g.[SystemKey] = N'Doctor' AND gp.[PermissionCode] IN (N'Nutrition.View', N'Nutrition.ManagePackages');");

            migrationBuilder.Sql(
                "UPDATE [PermissionGroups] SET [Description] = N'Consultations, medical records, lab requests and their own payment report' " +
                "WHERE [SystemKey] = N'Doctor' AND [Description] = N'Consultations, medical records, lab requests, nutrition packages and their own payment report';");
        }
    }
}
