using Microsoft.EntityFrameworkCore;
using SafyaClinic.Application.DTOs.Nutrition;
using SafyaClinic.Application.Services;
using SafyaClinic.Domain.Entities.Nutrition;
using SafyaClinic.Domain.Enums;
using SafyaClinic.Infrastructure.Data;
using SafyaClinic.Infrastructure.Repositories;
using Xunit;

namespace SafyaClinic.Tests.Application;

/// <summary>
/// N1a: a package can be edited. Enrolled patients keep the price stored on their enrollment; an item already
/// given to or planned for a patient stays on its item and week and can't be removed, but its quantity can change.
/// </summary>
public class PackageEditTests
{
    private sealed record World(NutritionService Service, SafyaDbContext Db, int PackageId, int Week1Item, int Week2Item, int Injection, int Vitamin);

    private static async Task<World> WorldAsync()
    {
        var db = new SafyaDbContext(new DbContextOptionsBuilder<SafyaDbContext>()
            .UseInMemoryDatabase($"package-edit-{Guid.NewGuid()}").Options);
        var injection = new InjectionType { InjectionName = "B12", Unit = "ml" };
        var vitamin = new VitaminType { VitaminName = "D3", Unit = "caps" };
        db.AddRange(injection, vitamin);
        await db.SaveChangesAsync();

        var service = new NutritionService(new UnitOfWork(db));
        var created = await service.CreatePackageAsync(new CreateNutritionPackageDto
        {
            PackageName = "Monthly", BasePrice = 1000m, MaxDiscountPercent = 20m,
            Items =
            {
                new CreatePackageItemDto { InjectionId = injection.Id, WeekNumber = 1, Quantity = 1m, Unit = "ml" },
                new CreatePackageItemDto { VitaminId = vitamin.Id, WeekNumber = 2, Quantity = 2m, Unit = "caps" },
            },
        }, 1);
        Assert.True(created.IsSuccess, string.Join(" ", created.Errors));
        var items = await db.PackageItems.OrderBy(i => i.WeekNumber).ToListAsync();
        db.ChangeTracker.Clear();
        return new World(service, db, created.Data!.Id, items[0].Id, items[1].Id, injection.Id, vitamin.Id);
    }

    private static CreateNutritionPackageDto Form(World w, params CreatePackageItemDto[] items) => new()
    {
        PackageName = "Monthly plus", Description = "Four weeks", BasePrice = 1200m, MaxDiscountPercent = 10m,
        Items = items.ToList(),
    };

    private static CreatePackageItemDto Week1(World w, decimal quantity = 1m) =>
        new() { Id = w.Week1Item, InjectionId = w.Injection, WeekNumber = 1, Quantity = quantity, Unit = "ml" };

    private static CreatePackageItemDto Week2(World w) =>
        new() { Id = w.Week2Item, VitaminId = w.Vitamin, WeekNumber = 2, Quantity = 2m, Unit = "caps" };

    private static async Task GiveWeek1Async(World w)
    {
        w.Db.Add(new WeeklyAdministeredItem { FollowUpId = 1, PackageItemId = w.Week1Item, ActualQuantity = 1m, AdministeredBy = 1 });
        await w.Db.SaveChangesAsync();
        w.Db.ChangeTracker.Clear();
    }

    [Fact]
    public async Task The_details_and_items_change_when_no_one_has_been_given_anything()
    {
        var w = await WorldAsync();

        var result = await w.Service.UpdatePackageAsync(w.PackageId, Form(w,
            Week1(w, quantity: 1.5m),
            new CreatePackageItemDto { VitaminId = w.Vitamin, WeekNumber = 3, Quantity = 1m, Unit = "caps" }), 7);

        Assert.True(result.IsSuccess, string.Join(" ", result.Errors));
        var package = await w.Db.NutritionPackages.SingleAsync();
        Assert.Equal(("Monthly plus", "Four weeks", 1200m, 10m), (package.PackageName, package.Description, package.BasePrice, package.MaxDiscountPercent));
        var items = await w.Db.PackageItems.OrderBy(i => i.WeekNumber).ToListAsync();
        Assert.Equal(new[] { (1, 1.5m), (3, 1m) }, items.Select(i => (i.WeekNumber, i.Quantity)));   // week 2 removed, week 3 added
    }

    [Fact]
    public async Task An_item_given_to_a_patient_cant_be_removed_and_nothing_is_saved()
    {
        var w = await WorldAsync();
        await GiveWeek1Async(w);

        var result = await w.Service.UpdatePackageAsync(w.PackageId, Form(w, Week2(w)), 7);

        Assert.False(result.IsSuccess);
        Assert.Equal("Monthly", (await w.Db.NutritionPackages.SingleAsync()).PackageName);
        Assert.Equal(2, await w.Db.PackageItems.CountAsync());
    }

    [Theory]
    [InlineData(2, false)]   // moved to another week
    [InlineData(1, true)]    // changed to another item
    public async Task An_item_given_to_a_patient_stays_on_its_item_and_week(int week, bool otherItem)
    {
        var w = await WorldAsync();
        await GiveWeek1Async(w);
        var row = Week1(w);
        row.WeekNumber = week;
        if (otherItem) { row.InjectionId = null; row.VitaminId = w.Vitamin; }

        var result = await w.Service.UpdatePackageAsync(w.PackageId, Form(w, row, Week2(w)), 7);

        Assert.False(result.IsSuccess);
        var item = await w.Db.PackageItems.SingleAsync(i => i.Id == w.Week1Item);
        Assert.Equal((1, w.Injection), (item.WeekNumber, item.InjectionId));
    }

    [Fact]
    public async Task A_given_item_s_quantity_can_change_and_the_package_page_shows_it_locked()
    {
        var w = await WorldAsync();
        await GiveWeek1Async(w);

        var result = await w.Service.UpdatePackageAsync(w.PackageId, Form(w, Week1(w, quantity: 2m), Week2(w)), 7);

        Assert.True(result.IsSuccess, string.Join(" ", result.Errors));
        Assert.Equal(2m, (await w.Db.PackageItems.SingleAsync(i => i.Id == w.Week1Item)).Quantity);
        var page = (await w.Service.GetPackageByIdAsync(w.PackageId)).Data!;
        Assert.True(page.Items.Single(i => i.Id == w.Week1Item).IsLocked);
        Assert.False(page.Items.Single(i => i.Id == w.Week2Item).IsLocked);
    }

    [Fact]
    public async Task An_item_in_a_patient_s_plan_is_locked_too()
    {
        var w = await WorldAsync();
        w.Db.Add(new EnrollmentPlannedItem { EnrollmentId = 1, WeekNumber = 2, PackageItemId = w.Week2Item, Quantity = 2m });
        await w.Db.SaveChangesAsync();
        w.Db.ChangeTracker.Clear();

        var result = await w.Service.UpdatePackageAsync(w.PackageId, Form(w, Week1(w)), 7);

        Assert.False(result.IsSuccess);
        Assert.Equal(2, await w.Db.PackageItems.CountAsync());
    }

    [Fact]
    public async Task Enrolled_patients_keep_the_price_they_agreed()
    {
        var w = await WorldAsync();
        w.Db.Add(new PatientNutritionEnrollment
        {
            PatientId = 1, PackageId = w.PackageId, DoctorId = 1, BasePrice = 1000m, DiscountPercent = 10m,
            StartDate = DateTime.Today, EndDate = DateTime.Today.AddDays(28), Status = EnrollmentStatus.Active,
        });
        await w.Db.SaveChangesAsync();
        w.Db.ChangeTracker.Clear();

        Assert.True((await w.Service.UpdatePackageAsync(w.PackageId, Form(w, Week1(w), Week2(w)), 7)).IsSuccess);

        var enrollment = await w.Db.PatientNutritionEnrollments.SingleAsync();
        Assert.Equal((1000m, 900m), (enrollment.BasePrice, enrollment.FinalPrice));
        Assert.Equal(1, (await w.Service.GetPackageByIdAsync(w.PackageId)).Data!.EnrolledCount);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1000, 120)]
    public async Task An_invalid_price_or_discount_is_refused(decimal price, decimal discount)
    {
        var w = await WorldAsync();
        var form = Form(w, Week1(w), Week2(w));
        form.BasePrice = price;
        form.MaxDiscountPercent = discount;

        Assert.False((await w.Service.UpdatePackageAsync(w.PackageId, form, 7)).IsSuccess);
        Assert.Equal(1000m, (await w.Db.NutritionPackages.SingleAsync()).BasePrice);
    }

    [Fact]
    public async Task A_row_from_another_package_is_refused()
    {
        var w = await WorldAsync();
        var stranger = new CreatePackageItemDto { Id = 9999, InjectionId = w.Injection, WeekNumber = 1, Quantity = 1m };

        Assert.False((await w.Service.UpdatePackageAsync(w.PackageId, Form(w, stranger), 7)).IsSuccess);
        Assert.Equal(2, await w.Db.PackageItems.CountAsync());
    }
}
