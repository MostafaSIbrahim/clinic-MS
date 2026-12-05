using Microsoft.EntityFrameworkCore;
using SafyaClinic.Application.DTOs.Nutrition;
using SafyaClinic.Application.Services;
using SafyaClinic.Domain.Entities.Nutrition;
using SafyaClinic.Domain.Entities.Patient;
using SafyaClinic.Domain.Enums;
using SafyaClinic.Domain.Identity;
using SafyaClinic.Infrastructure.Data;
using SafyaClinic.Infrastructure.Repositories;
using Xunit;

namespace SafyaClinic.Tests.Application;

/// <summary>
/// M4d: items outside the package (catalogue injections or vitamins, or a typed drug) can be given, and each
/// week's form starts with that week's items ticked. N1b: the coming weeks are no longer planned on the form;
/// saving a week saves no plan, and a plan saved earlier (M4d) is still used for its week. The package never changes.
/// </summary>
public class PlanAndExtraItemsTests
{
    private sealed record World(SafyaDbContext Db, int Enrollment, int Week1Item, int Week2Item, int Injection, int Vitamin, int Doctor, int Package);

    private static async Task<World> WorldAsync()
    {
        var db = new SafyaDbContext(new DbContextOptionsBuilder<SafyaDbContext>()
            .UseInMemoryDatabase($"plan-{Guid.NewGuid()}").Options);
        var doctor = new User { FullName = "Dr Salma", PhoneNumber = "0402", PasswordHash = "x", ClinicianType = ClinicianType.Doctor };
        var patient = new Patient { FirstName = "Mona", LastName = "Adel" };
        var package = new NutritionPackage { PackageName = "Monthly", BasePrice = 1000m };
        var injection = new InjectionType { InjectionName = "Lipo C", Unit = "ml" };
        var vitamin = new VitaminType { VitaminName = "Zinc", Unit = "tab" };
        db.AddRange(doctor, patient, package, injection, vitamin);
        await db.SaveChangesAsync();
        var week1 = new PackageItem { PackageId = package.Id, WeekNumber = 1, Quantity = 1m, Unit = "ml", InjectionId = injection.Id };
        var week2 = new PackageItem { PackageId = package.Id, WeekNumber = 2, Quantity = 2m, Unit = "tab", VitaminId = vitamin.Id };
        var enrollment = new PatientNutritionEnrollment
        {
            PatientId = patient.Id, PackageId = package.Id, DoctorId = doctor.Id, BasePrice = 1000m, Status = EnrollmentStatus.Active,
            StartDate = new DateTime(2026, 11, 1), EndDate = new DateTime(2026, 11, 29),
        };
        db.AddRange(week1, week2, enrollment);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return new World(db, enrollment.Id, week1.Id, week2.Id, injection.Id, vitamin.Id, doctor.Id, package.Id);
    }

    private static NutritionService Service(World w)
    {
        w.Db.ChangeTracker.Clear();
        return new NutritionService(new UnitOfWork(w.Db));
    }

    private static RecordFollowUpDto Form() => new() { FollowUpDate = new DateTime(2026, 11, 8), WeightKg = 80m };

    [Fact]
    public async Task The_form_starts_from_the_package_with_this_weeks_items_ticked()
    {
        var w = await WorldAsync();

        var form = (await Service(w).GetFollowUpFormAsync(w.Enrollment, null)).Data!;

        Assert.Equal(1, form.Week);
        var thisWeek = Assert.Single(form.Lines, l => l.Given);
        Assert.Equal(w.Week1Item, thisWeek.PackageItemId);
        Assert.Contains(form.Lines, l => l.PackageItemId == w.Week2Item && !l.Given && l.OtherWeek);
    }

    [Fact]
    public async Task Items_outside_the_package_are_recorded_and_the_next_week_starts_from_the_package()
    {
        var w = await WorldAsync();
        var week1 = Form();
        week1.AdministeredItems.Add(new RecordAdministeredItemDto { Given = true, PackageItemId = w.Week1Item, ActualQuantity = 1m });
        week1.AdministeredItems.Add(new RecordAdministeredItemDto { Given = true, CustomName = " Metformin 500 ", ActualQuantity = 1m, Unit = "tab" });

        var recorded = await Service(w).RecordFollowUpAsync(w.Enrollment, week1, w.Doctor);
        Assert.True(recorded.IsSuccess, string.Join(" ", recorded.Errors));

        var given = await w.Db.WeeklyAdministeredItems.AsNoTracking().OrderBy(a => a.Id).ToListAsync();
        Assert.Equal(2, given.Count);
        Assert.Equal("Metformin 500", given[1].CustomName);
        Assert.Null(given[1].PackageItemId);
        var shown = (await Service(w).GetFollowUpByIdAsync(recorded.Data!.Id)).Data!;
        Assert.Contains(shown.AdministeredItems, a => a.ItemName == "Metformin 500" && a.OutsidePackage);

        Assert.Empty(await w.Db.EnrollmentPlannedItems.ToListAsync());   // N1b: no plan is saved

        var form = (await Service(w).GetFollowUpFormAsync(w.Enrollment, null)).Data!;
        Assert.Equal(2, form.Week);
        var ticked = Assert.Single(form.Lines, l => l.Given);
        Assert.Equal((w.Week2Item, 2m), (ticked.PackageItemId, ticked.Quantity));   // the package's week 2

        var packageItems = await w.Db.PackageItems.AsNoTracking().Where(p => p.PackageId == w.Package).ToListAsync();
        Assert.Equal(2, packageItems.Count);                            // the package never changes
    }

    [Fact]
    public async Task A_plan_saved_before_N1b_is_still_used_for_its_week_and_kept()
    {
        var w = await WorldAsync();
        w.Db.Add(new EnrollmentPlannedItem { EnrollmentId = w.Enrollment, WeekNumber = 1, InjectionId = w.Injection, Quantity = 3m });
        await w.Db.SaveChangesAsync();

        var form = (await Service(w).GetFollowUpFormAsync(w.Enrollment, null)).Data!;
        var ticked = Assert.Single(form.Lines, l => l.Given);
        Assert.Equal((w.Injection, 3m, true), (ticked.InjectionId, ticked.Quantity, ticked.OutsidePackage));

        var week1 = Form();
        week1.AdministeredItems.Add(new RecordAdministeredItemDto { Given = true, InjectionId = w.Injection, ActualQuantity = 3m });
        var id = (await Service(w).RecordFollowUpAsync(w.Enrollment, week1, w.Doctor)).Data!.Id;
        Assert.True((await Service(w).UpdateFollowUpAsync(id, Form(), w.Doctor)).IsSuccess);

        Assert.Single(await w.Db.EnrollmentPlannedItems.ToListAsync());   // saving and editing leave it as it was
    }

    public static TheoryData<RecordAdministeredItemDto> BadItems => new()
    {
        new RecordAdministeredItemDto { Given = true, ActualQuantity = 1m },                                          // names nothing
        new RecordAdministeredItemDto { Given = true, InjectionId = 1, VitaminId = 1, ActualQuantity = 1m },          // names two
        new RecordAdministeredItemDto { Given = true, CustomName = "Iron", ActualQuantity = 0m },                     // no quantity
        new RecordAdministeredItemDto { Given = true, InjectionId = 999, ActualQuantity = 1m },                       // unknown injection
        new RecordAdministeredItemDto { Given = true, CustomName = new string('x', 201), ActualQuantity = 1m },       // name too long
    };

    [Theory]
    [MemberData(nameof(BadItems))]
    public async Task An_invalid_given_item_is_refused_and_nothing_is_saved(RecordAdministeredItemDto bad)
    {
        var w = await WorldAsync();
        var form = Form();
        form.AdministeredItems.Add(bad);

        var result = await Service(w).RecordFollowUpAsync(w.Enrollment, form, w.Doctor);

        Assert.False(result.IsSuccess);
        Assert.Empty(await w.Db.WeeklyFollowUps.ToListAsync());
    }

    [Fact]
    public async Task A_given_item_outside_the_package_must_name_exactly_one_item()
    {
        var w = await WorldAsync();
        var form = Form();
        form.AdministeredItems.Add(new RecordAdministeredItemDto { Given = true, InjectionId = w.Injection, CustomName = "Also this", ActualQuantity = 1m });

        Assert.False((await Service(w).RecordFollowUpAsync(w.Enrollment, form, w.Doctor)).IsSuccess);
    }

    [Fact]
    public async Task Unticked_lines_are_not_recorded_as_given()
    {
        var w = await WorldAsync();
        var form = Form();
        form.AdministeredItems.Add(new RecordAdministeredItemDto { Given = false, PackageItemId = w.Week1Item, ActualQuantity = 1m });

        Assert.True((await Service(w).RecordFollowUpAsync(w.Enrollment, form, w.Doctor)).IsSuccess);
        Assert.Empty(await w.Db.WeeklyAdministeredItems.ToListAsync());
    }
}
