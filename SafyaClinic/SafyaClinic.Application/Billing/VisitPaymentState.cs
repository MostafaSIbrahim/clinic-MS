using SafyaClinic.Domain.Enums;

namespace SafyaClinic.Application.Billing;

/// <summary>M6b: where a visit stands with payment, for the visit history printout.</summary>
public enum VisitPayment
{
    /// <summary>Collected money covers the price.</summary>
    Paid,
    /// <summary>Covered, with some or all of it written off (P6b).</summary>
    WrittenOff,
    /// <summary>The visit has started or finished and part of the price is still owed: what the payment dashboard lists as unpaid.</summary>
    BalanceDue,
    /// <summary>The visit hasn't started yet, so nothing is owed yet.</summary>
    NotDueYet,
    /// <summary>No price, or a price of 0.</summary>
    Free,
    /// <summary>Cancelled or a no-show, with nothing collected.</summary>
    NotCharged,
}

/// <summary>
/// M6b: the payment state of one visit, using the same rules as the rest of the app: the P6 coverage rule
/// (<see cref="Coverage"/>) and the payment dashboard's unpaid lists (a balance is owed once the visit is in
/// consultation or finished, and never for a cancelled or no-show visit).
/// </summary>
public static class VisitPaymentState
{
    public static VisitPayment Classify(string? statusName, PatientQueueStatus queue, decimal? price, decimal collected, decimal writtenOff)
    {
        var covered = collected + writtenOff;
        if (statusName is "Cancelled" or "NoShow")
            return covered <= 0m ? VisitPayment.NotCharged : writtenOff > 0m && collected <= 0m ? VisitPayment.WrittenOff : VisitPayment.Paid;
        if ((price ?? 0m) <= 0m)
            return collected > 0m ? VisitPayment.Paid : VisitPayment.Free;
        if (Coverage.IsCovered(price, covered))
            return writtenOff > 0m ? VisitPayment.WrittenOff : VisitPayment.Paid;
        return queue is PatientQueueStatus.Finished or PatientQueueStatus.InConsultation
            ? VisitPayment.BalanceDue
            : VisitPayment.NotDueYet;
    }
}
