using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SafyaClinic.Application.Common.Auditing;
using SafyaClinic.Application.Settings;
using SafyaClinic.Infrastructure.Data;
using SafyaClinic.Infrastructure.Repositories;
using Xunit;

namespace SafyaClinic.Tests.Application;

/// <summary>
/// M5d: the clinic profile. Until it is saved, printouts use the ClinicInfo setting; once saved, there is one row,
/// which later saves update. The English name, address and a phone are required.
/// </summary>
public class ClinicProfileTests
{
    private static SafyaDbContext NewContext() =>
        new(new DbContextOptionsBuilder<SafyaDbContext>().UseInMemoryDatabase($"profile-{Guid.NewGuid()}").Options);

    private static ClinicProfileService Service(SafyaDbContext db)
    {
        db.ChangeTracker.Clear();
        var defaults = Options.Create(new ClinicInfoOptions
        {
            Name = "Safya Clinic", Tagline = "Internal Medicine", Address = "123 Corniche St", Phone = "+20 2 1234 5678", Email = "info@safyaclinic.example",
        });
        return new ClinicProfileService(new UnitOfWork(db), NoAuditTrail.Instance, defaults);
    }

    private static ClinicProfileForm Valid() => new()
    {
        NameEn = "  Safya Polyclinic ", NameAr = "مجمع صفية الطبي", AddressEn = "14 Abbas El Akkad, Nasr City",
        AddressAr = "١٤ عباس العقاد، مدينة نصر", Phone = "+20 2 2401 0000", Email = "info@safya.clinic", LicenceLine = "Licence 12345",
    };

    [Fact]
    public async Task Before_saving_the_ClinicInfo_setting_is_used()
    {
        await using var db = NewContext();
        var p = await Service(db).GetAsync();

        Assert.False(p.IsSaved);
        Assert.Equal("Safya Clinic", p.NameEn);
        Assert.Equal("123 Corniche St", p.AddressEn);
        Assert.Null(p.NameAr);
    }

    [Fact]
    public async Task Saving_twice_keeps_one_profile_with_the_latest_details()
    {
        await using var db = NewContext();
        Assert.True((await Service(db).SaveAsync(Valid(), userId: 1)).IsSuccess);
        var second = Valid();
        second.Phone = "+20 2 2401 1111";
        second.SecondPhone = "0100 123 4567";
        Assert.True((await Service(db).SaveAsync(second, userId: 1)).IsSuccess);

        var row = await db.ClinicProfiles.AsNoTracking().SingleAsync();
        Assert.Equal("Safya Polyclinic", row.NameEn);   // trimmed
        Assert.Equal("+20 2 2401 1111", row.Phone);
        Assert.NotNull(row.UpdatedAt);

        var p = await Service(db).GetAsync();
        Assert.True(p.IsSaved);
        Assert.Equal("مجمع صفية الطبي", p.NameAr);
        Assert.Equal(new[] { "+20 2 2401 1111", "0100 123 4567" }, p.Phones);
    }

    [Theory]
    [InlineData(nameof(ClinicProfileForm.NameEn), "")]
    [InlineData(nameof(ClinicProfileForm.AddressEn), " ")]
    [InlineData(nameof(ClinicProfileForm.Phone), "")]
    [InlineData(nameof(ClinicProfileForm.Phone), "call us")]
    [InlineData(nameof(ClinicProfileForm.SecondPhone), "abc")]
    [InlineData(nameof(ClinicProfileForm.Email), "not-an-email")]
    [InlineData(nameof(ClinicProfileForm.WhatsAppNumber), "0100")]
    [InlineData(nameof(ClinicProfileForm.WhatsAppNumber), "whatsapp me")]
    [InlineData(nameof(ClinicProfileForm.InstagramAccount), "dr clinic!")]
    public async Task Invalid_forms_are_refused(string field, string value)
    {
        await using var db = NewContext();
        var form = Valid();
        typeof(ClinicProfileForm).GetProperty(field)!.SetValue(form, value);

        Assert.True(ClinicProfileService.Check(form).ContainsKey(field));
        Assert.False((await Service(db).SaveAsync(form, userId: 1)).IsSuccess);
        Assert.Empty(await db.ClinicProfiles.AsNoTracking().ToListAsync());
    }

    [Fact]
    public void The_Arabic_fields_email_and_licence_are_optional()
    {
        var form = new ClinicProfileForm { NameEn = "Safya", AddressEn = "Nasr City", Phone = "02 2401 0000" };
        Assert.Empty(ClinicProfileService.Check(form));
    }

    // H1: the home page's contact form sends to the WhatsApp number and the Instagram account.
    [Theory]
    [InlineData("01012345678", "201012345678")]
    [InlineData("0101 234 5678", "201012345678")]
    [InlineData("+20 101 234 5678", "201012345678")]
    [InlineData("00201012345678", "201012345678")]
    [InlineData("+44 7700 900123", "447700900123")]
    [InlineData("0100", null)]
    [InlineData("02 2401 0000", null)]
    [InlineData("", null)]
    public void The_WhatsApp_number_becomes_the_international_number(string typed, string? expected)
    {
        Assert.Equal(expected, ClinicContactLinks.WhatsAppDigits(typed));
    }

    [Theory]
    [InlineData("dr.clinic", "dr.clinic")]
    [InlineData(" @dr.clinic ", "dr.clinic")]
    [InlineData("https://www.instagram.com/dr.clinic?utm_source=qr", "dr.clinic")]
    [InlineData("instagram.com/dr.clinic/", "dr.clinic")]
    [InlineData("dr clinic!", null)]
    [InlineData("", null)]
    public void The_Instagram_account_is_read_from_a_name_or_a_link(string typed, string? expected)
    {
        Assert.Equal(expected, ClinicContactLinks.InstagramAccount(typed));
    }

    [Fact]
    public async Task Saving_the_WhatsApp_number_and_Instagram_account_gives_the_home_page_links()
    {
        await using var db = NewContext();
        var form = Valid();
        form.WhatsAppNumber = " 0101 234 5678 ";
        form.InstagramAccount = "https://www.instagram.com/dr.clinic?utm_source=qr";
        Assert.True((await Service(db).SaveAsync(form, userId: 1)).IsSuccess);

        var row = await db.ClinicProfiles.AsNoTracking().SingleAsync();
        Assert.Equal("0101 234 5678", row.WhatsAppNumber);   // kept as typed, trimmed
        Assert.Equal("dr.clinic", row.InstagramAccount);      // the account name only

        var p = await Service(db).GetAsync();
        Assert.Equal("https://wa.me/201012345678", p.WhatsAppLink);
        Assert.Equal("https://www.instagram.com/dr.clinic/", p.InstagramProfileUrl);
        Assert.Equal("https://ig.me/m/dr.clinic", p.InstagramMessageUrl);
    }

    [Fact]
    public async Task Without_a_WhatsApp_number_or_Instagram_account_there_are_no_links()
    {
        await using var db = NewContext();
        Assert.True((await Service(db).SaveAsync(Valid(), userId: 1)).IsSuccess);

        var p = await Service(db).GetAsync();
        Assert.Null(p.WhatsAppLink);
        Assert.Null(p.InstagramProfileUrl);
        Assert.Null(p.InstagramMessageUrl);
    }
}
