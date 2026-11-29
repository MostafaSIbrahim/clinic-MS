using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using SafyaClinic.Application.Billing;
using SafyaClinic.Application.Services;
using SafyaClinic.Domain.Enums;
using SafyaClinic.Infrastructure.Data;
using SafyaClinic.Infrastructure.Repositories;
using SafyaClinic.Infrastructure.Security;
using Xunit;

namespace SafyaClinic.Tests.Application;

/// <summary>
/// M6b: the visit history printout. Each visit's payment state follows the P6 coverage rule and the payment
/// dashboard's unpaid lists, so a visit shows "balance due" on the printout exactly when the dashboard lists it
/// as unpaid, with the same amount.
/// </summary>
public class VisitHistoryTests
{
    [Theory]
    [InlineData("Completed", PatientQueueStatus.Finished, 800, 800, 0, VisitPayment.Paid)]
    [InlineData("Completed", PatientQueueStatus.Finished, 800, 400, 400, VisitPayment.WrittenOff)]
    [InlineData("Completed", PatientQueueStatus.Finished, 800, 0, 800, VisitPayment.WrittenOff)]
    [InlineData("Completed", PatientQueueStatus.Finished, 800, 400, 0, VisitPayment.BalanceDue)]
    [InlineData("Confirmed", PatientQueueStatus.InConsultation, 800, 0, 0, VisitPayment.BalanceDue)]
    [InlineData("Confirmed", PatientQueueStatus.Waiting, 800, 0, 0, VisitPayment.NotDueYet)]
    [InlineData("Pending", PatientQueueStatus.NotCheckedIn, 800, 200, 0, VisitPayment.NotDueYet)]
    [InlineData("Completed", PatientQueueStatus.Finished, 0, 0, 0, VisitPayment.Free)]
    [InlineData("Completed", PatientQueueStatus.Finished, null, 0, 0, VisitPayment.Free)]
    [InlineData("Cancelled", PatientQueueStatus.NotCheckedIn, 800, 0, 0, VisitPayment.NotCharged)]
    [InlineData("NoShow", PatientQueueStatus.NotCheckedIn, 800, 0, 0, VisitPayment.NotCharged)]
    [InlineData("Cancelled", PatientQueueStatus.NotCheckedIn, 800, 300, 0, VisitPayment.Paid)]
    public void Each_visit_gets_one_payment_state(string status, PatientQueueStatus queue, int? price, int collected, int writtenOff, VisitPayment expected) =>
        Assert.Equal(expected, VisitPaymentState.Classify(status, queue, (decimal?)price, (decimal)collected, (decimal)writtenOff));

    private static async Task<SafyaDbContext> WorldAsync()
    {
        var db = new SafyaDbContext(new DbContextOptionsBuilder<SafyaDbContext>()
            .UseInMemoryDatabase($"visit-history-{Guid.NewGuid()}").Options);
        await DbSeeder.SeedAsync(db, new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [DbSeeder.AdminPasswordSettingKey] = "History-Test-Password-1" })
            .Build());
        await DashboardTestData.SeedAsync(db, reservations: 400);
        return db;
    }

    private static ReservationService Reservations(SafyaDbContext db)
    {
        db.ChangeTracker.Clear();
        return new ReservationService(new UnitOfWork(db), new PermissionStore(db));
    }

    [Fact]
    public async Task Balance_due_matches_the_payment_dashboard_for_every_patient()
    {
        await using var db = await WorldAsync();
        db.ChangeTracker.Clear();
        var dashboard = (await new PaymentService(new UnitOfWork(db)).GetPaymentDashboardAsync(unpaidOnly: true)).Data!;
        var unpaid = dashboard.UnpaidCompletedReservations.Concat(dashboard.UnpaidPendingReservations)
            .ToDictionary(r => r.ReservationId, r => r.Balance);

        var fromHistory = new Dictionary<int, decimal>();
        foreach (var patientId in await db.Patients.Select(p => p.Id).ToListAsync())
        {
            var history = (await Reservations(db).GetVisitHistoryAsync(patientId)).Data!;
            foreach (var row in history.Rows.Where(r => r.Payment == VisitPayment.BalanceDue))
                fromHistory[row.ReservationId] = row.Due;
            Assert.Equal(history.Rows.Sum(r => r.Due), history.TotalDue);
        }

        Assert.NotEmpty(unpaid);
        Assert.Equal(unpaid.OrderBy(p => p.Key), fromHistory.OrderBy(p => p.Key));
    }

    [Fact]
    public async Task The_date_range_keeps_visits_on_both_end_dates_and_lists_newest_first()
    {
        await using var db = await WorldAsync();
        var patientId = await db.Reservations.GroupBy(r => r.PatientId).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstAsync();
        var all = (await Reservations(db).GetVisitHistoryAsync(patientId)).Data!.Rows;
        var from = all[^1].ReservationDate.Date;
        var to = all[0].ReservationDate.Date;

        var ranged = (await Reservations(db).GetVisitHistoryAsync(patientId, from, to)).Data!.Rows;
        Assert.Equal(all.Select(r => r.ReservationId), ranged.Select(r => r.ReservationId));
        Assert.True(ranged.Zip(ranged.Skip(1)).All(p => p.First.ReservationDate >= p.Second.ReservationDate));

        var oneDay = (await Reservations(db).GetVisitHistoryAsync(patientId, to, to)).Data!.Rows;
        Assert.All(oneDay, r => Assert.Equal(to, r.ReservationDate.Date));
        Assert.NotEmpty(oneDay);
    }

    [Fact]
    public async Task A_start_after_the_end_is_refused()
    {
        await using var db = await WorldAsync();
        var result = await Reservations(db).GetVisitHistoryAsync(1, new DateTime(2026, 2, 1), new DateTime(2026, 1, 1));
        Assert.False(result.IsSuccess);
    }
}
