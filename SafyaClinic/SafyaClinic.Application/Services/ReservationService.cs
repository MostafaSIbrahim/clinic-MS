using Microsoft.EntityFrameworkCore;
using SafyaClinic.Application.Billing;
using SafyaClinic.Application.DTOs.Common;
using SafyaClinic.Application.DTOs.MedicalRecord;
using SafyaClinic.Application.DTOs.Reservation;
using SafyaClinic.Application.Interfaces.Services;
using SafyaClinic.Domain.Entities.MedicalRecord;
using SafyaClinic.Domain.Entities.Payment;
using SafyaClinic.Domain.Entities.Reservation;
using SafyaClinic.Domain.Enums;
using SafyaClinic.Domain.Interfaces.Repositories;
using SafyaClinic.Application.Common;
using SafyaClinic.Application.Security;
using SafyaClinic.Application.Scheduling;

namespace SafyaClinic.Application.Services;

public class ReservationService : IReservationService
{
    private readonly IUnitOfWork _uow;
    private readonly IPermissionStore _permissions;
    private readonly IClinicClock _clock;

    private readonly SafyaClinic.Application.Common.Auditing.IAuditTrail? _audit;

    public ReservationService(IUnitOfWork uow, IPermissionStore permissions, IClinicClock? clock = null,
        SafyaClinic.Application.Common.Auditing.IAuditTrail? audit = null)
    {
        _uow = uow;
        _permissions = permissions;
        _clock = clock ?? ClinicClock.Cairo;
        _audit = audit;
    }
    // ── S7 rule helpers (F4b: permissions) ───────────────────
    private Task<IReadOnlySet<string>> PermissionsAsync(int userId) =>
        _permissions.GetPermissionsAsync(userId);

    private async Task<string?> StatusChangeProblemAsync(int reservationId, int actingUserId, string targetStatus)
    {
        var current = await _uow.Reservations
            .Query()
            .Where(r => r.Id == reservationId)
            .Select(r => new { r.DoctorId, Status = r.Status.StatusName })
            .FirstOrDefaultAsync();

        if (current is null)
            return "Reservation not found.";

        return ReservationRules.CheckStatusChange(
            await PermissionsAsync(actingUserId), actingUserId, current.DoctorId, targetStatus, current.Status);
    }
    /// <summary>
    /// P9b: a Pending or Confirmed reservation that wasn't checked in within 24 hours of its appointment time
    /// (clinic time) becomes No show. Each change is audited without a user (the system). Returns how many changed.
    /// </summary>
    public async Task<int> MarkMissedAsNoShowAsync()
    {
        var now = _clock.Now;
        var noShow = await _uow.ReservationStatuses.Query()
            .Where(s => s.StatusName == "NoShow").Select(s => (int?)s.Id).FirstOrDefaultAsync();
        if (noShow is null) return 0;

        var lastDay = now.Date.AddDays(-1);   // an appointment today can't be 24 hours old yet
        var candidates = await _uow.Reservations.Query()
            .Where(r => (r.Status.StatusName == "Pending" || r.Status.StatusName == "Confirmed")
                        && r.QueueStatus == PatientQueueStatus.NotCheckedIn
                        && r.ReservationDate <= lastDay)
            .ToListAsync();
        var missed = candidates
            .Where(r => r.ReservationDate.Date + r.ReservationTime + NoShowAfter <= now)
            .ToList();
        if (missed.Count == 0) return 0;

        foreach (var r in missed)
        {
            r.StatusId = noShow.Value;
            r.UpdatedAt = DateTime.UtcNow;
            _uow.Reservations.Update(r);   // Query() doesn't track changes
            if (_audit is not null)
                await _audit.RecordAsync(SafyaClinic.Application.Common.Auditing.AuditActions.ReservationAutoNoShow, "Reservation", r.Id,
                    new { appointment = $"{r.ReservationDate:yyyy-MM-dd} {r.ReservationTime:hh\\:mm}", after = "24 hours, not checked in" });
        }
        await _uow.SaveChangesAsync();
        return missed.Count;
    }

    /// <summary>P9b: how long after the appointment time a reservation that never arrived becomes No show.</summary>
    public static readonly TimeSpan NoShowAfter = TimeSpan.FromHours(24);

    public async Task<ServiceResult<ReservationDto>> CreateReservationAsync(
        CreateReservationRequest request, int createdBy)
    {
        // P2: one booking at a time per doctor, so the time can't be taken twice.
        try
        {
            return await _uow.ExecuteDoctorBookingAsync(
                request.DoctorId,
                () => CreateReservationCoreAsync(request, createdBy),
                result => result.IsSuccess);
        }
        catch (TimeoutException)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Another booking for this doctor is being saved. Try again in a moment.");
        }
    }

    /// <summary>
    /// P2c: moves an upcoming, not-yet-checked-in booking to another time (and optionally another clinic) for
    /// the same doctor. Same checks as booking, under the doctor's lock; the move is audited with from and to.
    /// </summary>
    public async Task<ServiceResult> MoveReservationAsync(int reservationId, int clinicId, DateTime date, TimeSpan time, int actingUserId)
    {
        var r = await _uow.Reservations.Query()
            .Where(x => x.Id == reservationId)
            .Select(x => new { x.DoctorId, x.ClinicId, x.ReservationDate, x.ReservationTime, x.DurationMinutes, x.QueueStatus, Status = x.Status.StatusName })
            .FirstOrDefaultAsync();
        if (r is null)
            return ServiceResult.Failure("Reservation not found.");
        if (r.Status is "Completed" or "Cancelled" or "NoShow" || r.QueueStatus != PatientQueueStatus.NotCheckedIn)
            return ServiceResult.Failure("Only upcoming bookings that haven't been checked in can be moved.");
        if (r.ClinicId == clinicId && r.ReservationDate.Date == date.Date && r.ReservationTime == time)
            return ServiceResult.Failure("The booking is already at that time.");

        try
        {
            return await _uow.ExecuteDoctorBookingAsync(
                r.DoctorId,
                async () =>
                {
                    var problem = await BookingProblemAsync(r.DoctorId, clinicId, date.Date, time, r.DurationMinutes, excludeReservationId: reservationId);
                    if (problem is not null)
                        return ServiceResult.Failure(problem);

                    var entity = await _uow.Reservations.Query(asNoTracking: false).FirstAsync(x => x.Id == reservationId);
                    entity.ClinicId = clinicId;
                    entity.ReservationDate = date.Date;
                    entity.ReservationTime = time;
                    entity.UpdatedAt = DateTime.UtcNow;
                    if (_audit is not null)
                        await _audit.RecordAsync(SafyaClinic.Application.Common.Auditing.AuditActions.ReservationMoved, "Reservation", reservationId, new
                        {
                            fromClinicId = r.ClinicId, from = $"{r.ReservationDate:yyyy-MM-dd} {r.ReservationTime:hh\\:mm}",
                            toClinicId = clinicId, to = $"{date:yyyy-MM-dd} {time:hh\\:mm}",
                        }, actingUserId);
                    await _uow.SaveChangesAsync();
                    return ServiceResult.Success($"Booking moved to {date:dd MMM yyyy} {time:hh\\:mm}.");
                },
                result => result.IsSuccess);
        }
        catch (TimeoutException)
        {
            return ServiceResult.Failure("Another booking for this doctor is being saved. Try again in a moment.");
        }
    }

    /// <summary>P2: why this time can't be booked for the doctor in the clinic, or null.</summary>
    private async Task<string?> BookingProblemAsync(
        int doctorId, int clinicId, DateTime date, TimeSpan time, int minutes, int? excludeReservationId)
    {
        var inputs = await CalendarData.InputsAsync(_uow, doctorId, clinicId, date);
        var bookings = await CalendarData.BookingsAsync(_uow, date, doctorId, clinicId: null, toDate: date);
        return BookingRules.Problem(date, time, minutes, inputs, bookings, _clock.Now, excludeReservationId);
    }

    private async Task<ServiceResult<ReservationDto>> CreateReservationCoreAsync(
        CreateReservationRequest request, int createdBy)
    {
        var users = _uow.Users.Query();
        var clinics = _uow.Clinics.Query();

        var validation = await _uow.Patients
            .Query()
            .Where(p => p.Id == request.PatientId)
            .Select(_ => new
            {
                DoctorExists = users.Any(u => u.Id == request.DoctorId),
                ClinicExists = clinics.Any(c => c.Id == request.ClinicId)
            })
            .FirstOrDefaultAsync();

        if (validation is null)
            return ServiceResult<ReservationDto>.Failure("Patient not found.");

        if (!validation.DoctorExists)
            return ServiceResult<ReservationDto>.Failure("Doctor not found.");

        if (!validation.ClinicExists)
            return ServiceResult<ReservationDto>.Failure("Clinic not found.");
        if (!Enum.TryParse<TreatmentCategory>(request.Category, out var category))
            return ServiceResult<ReservationDto>.Failure("Invalid category. Use 'InternalMedicine' or 'Nutritional'.");

        var treatmentType = await _uow.TreatmentTypes
                .Query()
                .Where(t => t.Id == request.TreatmentTypeId)
                .Select(t => new
                {
                    t.DefaultCost
                })
                .FirstOrDefaultAsync();

        if (treatmentType is null)
            return ServiceResult<ReservationDto>.Failure("Treatment type not found.");

        // P2 (D7): not in the past, inside the doctor's hours, no double booking.
        var problem = await BookingProblemAsync(request.DoctorId, request.ClinicId,
            request.ReservationDate.Date, request.ReservationTime, request.DurationMinutes, excludeReservationId: null);
        if (problem is not null)
            return ServiceResult<ReservationDto>.Failure(problem);

        // The treatment type carries the price for this reservation; use the
        // caller-supplied amount only if they explicitly overrode it.
        var requestedAmount = ReservationRules.CanOverridePrice(await PermissionsAsync(createdBy))
    ? request.TotalAmount
    : null;   // D4: only an Admin may change the price
        var totalAmount = requestedAmount ?? treatmentType.DefaultCost;

        // Default status = Pending (ID 1)
        var reservation = new Reservation
        {
            PatientId = request.PatientId,
            DoctorId = request.DoctorId,
            ClinicId = request.ClinicId,
            TreatmentTypeId = request.TreatmentTypeId,
            StatusId = 1,
            Category = category,
            ReservationDate = request.ReservationDate,
            ReservationTime = request.ReservationTime,
            DurationMinutes = request.DurationMinutes,
            Reason = request.Reason?.Trim(),
            Notes = request.Notes?.Trim(),
            // A reservation whose treatment type genuinely costs nothing (e.g. a nutrition
            // "Follow-up" visit already covered by the enrollment package) has nothing left
            // to collect, so it's considered paid the moment it's created.
            IsPaid = Coverage.IsCovered(totalAmount, 0m),   // P6: nothing paid yet, so only a 0 price is covered
            TotalAmount = totalAmount,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = createdBy
        };

        await _uow.Reservations.AddAsync(reservation);
        await _uow.SaveChangesAsync();

        // A reservation with no charge (e.g. a nutrition "Follow-up" visit) still gets a
        // real $0 Payment record, exactly like any other visit — just for a zero amount.
        // Without this, "free" visits would leave no trace in payment reports/dashboards
        // at all, since those are built from Payment rows, not reservations.
        if (reservation.IsPaid && totalAmount.HasValue && totalAmount.Value == 0m)
            await RecordZeroCostPaymentAsync(reservation, createdBy);

        var dto = await GetReservationDtoByIdAsync(reservation.Id);

        if (dto is null)
            return ServiceResult<ReservationDto>.Failure(
                "Reservation created but could not be loaded.");

        return ServiceResult<ReservationDto>.Success(dto);
    }

    public async Task<ServiceResult<ReservationDto>> BookFollowUpAsync(
    int recordId,
    CreateReservationRequest request,
    int currentUserId,
    bool canManageAll)
    {
        if (recordId <= 0 || currentUserId <= 0)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Invalid medical record or user.");
        }

        try
        {
            return await _uow.ExecuteFollowUpBookingAsync(
                recordId,
                () => BookFollowUpCoreAsync(
                    recordId,
                    request,
                    currentUserId,
                    canManageAll),
                result => result.IsSuccess);
        }
        catch (TimeoutException)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Another request is booking this follow-up. " +
                "Refresh the follow-up list before trying again.");
        }
    }

    private async Task<ServiceResult<ReservationDto>> BookFollowUpCoreAsync(
        int recordId,
        CreateReservationRequest request,
        int currentUserId,
        bool canManageAll)
    {
        var record = await _uow.PatientRecords
            .Query()
            .Where(r =>
                r.Id == recordId &&
                (canManageAll || r.DoctorId == currentUserId))
            .Select(r => new
            {
                r.PatientId,
                r.DoctorId,
                r.FollowUpDate,
                r.FollowUpStatus,
                r.FollowUpReservationId
            })
            .FirstOrDefaultAsync();

        if (record is null)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Follow-up not found or you do not have access.");
        }

        if (!record.FollowUpDate.HasValue ||
            record.FollowUpStatus != PatientFollowUpStatus.Pending ||
            record.FollowUpReservationId.HasValue)
        {
            return ServiceResult<ReservationDto>.Failure(
                "This follow-up is no longer pending. Refresh the follow-up list.");
        }

        if (request.PatientId != record.PatientId ||
            request.DoctorId != record.DoctorId)
        {
            return ServiceResult<ReservationDto>.Failure(
                "The patient and doctor must match the follow-up record.");
        }

        if (request.ReservationDate.Date < _clock.Today)
        {
            return ServiceResult<ReservationDto>.Failure(
                "A follow-up reservation cannot be booked for a past date.");
        }

        var reservationResult = await CreateReservationAsync(
            request,
            currentUserId);

        if (!reservationResult.IsSuccess)
            return reservationResult;

        if (reservationResult.Data is null)
        {
            return ServiceResult<ReservationDto>.Failure(
                "The follow-up reservation could not be loaded.");
        }

        var reservation = reservationResult.Data;
        var updatedAtUtc = DateTime.UtcNow;

        var affectedRows = await _uow.PatientRecords
            .Query()
            .Where(r =>
                r.Id == recordId &&
                r.PatientId == record.PatientId &&
                r.DoctorId == record.DoctorId &&
                r.FollowUpDate == record.FollowUpDate &&
                r.FollowUpStatus == PatientFollowUpStatus.Pending &&
                r.FollowUpReservationId == null &&
                (canManageAll || r.DoctorId == currentUserId))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    r => r.FollowUpStatus,
                    PatientFollowUpStatus.Booked)
                .SetProperty(
                    r => r.FollowUpReservationId,
                    (int?)reservation.Id)
                .SetProperty(
                    r => r.FollowUpUpdatedAtUtc,
                    (DateTime?)updatedAtUtc)
                .SetProperty(
                    r => r.FollowUpUpdatedBy,
                    (int?)currentUserId)
                .SetProperty(
                    r => r.FollowUpDismissalReason,
                    (string?)null)
                .SetProperty(
                    r => r.UpdatedAt,
                    (DateTime?)updatedAtUtc));

        if (affectedRows == 0)
        {
            return ServiceResult<ReservationDto>.Failure(
                "The follow-up changed while booking. " +
                "No reservation was saved. Refresh the follow-up list.");
        }

        return reservationResult;
    }

    private async Task ReopenFollowUpAfterCancellationAsync(
    int reservationId,
    int currentUserId)
    {
        var updatedAtUtc = DateTime.UtcNow;

        await _uow.PatientRecords
            .Query()
            .Where(r =>
                r.FollowUpStatus == PatientFollowUpStatus.Booked &&
                r.FollowUpReservationId == reservationId &&
                r.FollowUpReservation != null &&
                r.FollowUpReservation.Status.StatusName == "Cancelled")
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    r => r.FollowUpStatus,
                    PatientFollowUpStatus.Pending)
                .SetProperty(
                    r => r.FollowUpReservationId,
                    (int?)null)
                .SetProperty(
                    r => r.FollowUpDismissalReason,
                    (string?)null)
                .SetProperty(
                    r => r.FollowUpUpdatedAtUtc,
                    (DateTime?)updatedAtUtc)
                .SetProperty(
                    r => r.FollowUpUpdatedBy,
                    (int?)currentUserId)
                .SetProperty(
                    r => r.UpdatedAt,
                    (DateTime?)updatedAtUtc));
    }
    public async Task<ServiceResult<ReservationDto>> GetReservationByIdAsync(int reservationId)
    {
        var reservation = await GetReservationDtoByIdAsync(reservationId);

        if (reservation is null)
            return ServiceResult<ReservationDto>.Failure("Reservation not found.");

        return ServiceResult<ReservationDto>.Success(reservation);
       
    }

    public async Task<ServiceResult<PagedResult<ReservationSummaryDto>>> GetReservationsAsync(
        ReservationFilterRequest filter, PaginationRequest pagination)
    {
        var query = _uow.Reservations.Query();

        if (filter.DoctorId.HasValue)
            query = query.Where(r => r.DoctorId == filter.DoctorId.Value);

        if (filter.PatientId.HasValue)
            query = query.Where(r => r.PatientId == filter.PatientId.Value);

        if (filter.ClinicId.HasValue)
            query = query.Where(r => r.ClinicId == filter.ClinicId.Value);

        if (filter.StatusId.HasValue)
            query = query.Where(r => r.StatusId == filter.StatusId.Value);

        if (!string.IsNullOrEmpty(filter.Category) &&
            Enum.TryParse<TreatmentCategory>(filter.Category, out var category))
        { 
            query = query.Where(r => r.Category == category); 
        }

        if (filter.DateFrom.HasValue)
            query = query.Where(r => r.ReservationDate >= filter.DateFrom.Value);

        if (filter.DateTo.HasValue)
            query = query.Where(r => r.ReservationDate <= filter.DateTo.Value);

        if (filter.IsPaid.HasValue)
            query = query.Where(r => r.IsPaid == filter.IsPaid.Value);

        var totalCount = await query.CountAsync();
        var summaries = await query
            .OrderByDescending(r=> r.ReservationDate)
            .ThenBy(r=> r.ReservationTime)
            .ThenBy(r => r.Id)
            .Skip((pagination.Page-1) * pagination.PageSize)
            .Take(pagination.PageSize)
            .Select(r => new ReservationSummaryDto
            {
                Id = r.Id,
                PatientId = r.PatientId,
                PatientName = r.Patient != null ? $"{r.Patient.FirstName} {r.Patient.LastName}" : "",
                DoctorName = r.Doctor != null ? r.Doctor.FullName : "",
                ClinicName = r.Clinic != null ? r.Clinic.Name : "",
                TreatmentTypeName = r.TreatmentType != null ? r.TreatmentType.TypeName : "",
                ReservationDate = r.ReservationDate,
                ReservationTime = r.ReservationTime,
                StatusName = r.Status != null ? r.Status.StatusName : "Unknown",
                StatusColor = r.Status != null ? r.Status.ColorCode : "#6c757d",
                Category = r.Category.ToString(),
                IsPaid = r.IsPaid,
                // M1a: the patient's Visits tab checks in and collects from this list.
                QueueStatus = r.QueueStatus,
                HasCollectibleBalance =
                (r.QueueStatus == PatientQueueStatus.InConsultation ||
                 r.QueueStatus == PatientQueueStatus.Finished) &&
                r.Status!.StatusName != "Cancelled" &&
                r.Status.StatusName != "NoShow" &&
                (r.TotalAmount ?? 0m) >
                    (r.Payments.AsQueryable()
                        .Where(Coverage.Covers)
                        .Sum(p => (decimal?)p.Amount) ?? 0m)
            }).ToListAsync();
        return ServiceResult<PagedResult<ReservationSummaryDto>>.Success(
            new PagedResult<ReservationSummaryDto>
            {
                Items = summaries,
                TotalCount = totalCount,
                Page = pagination.Page,
                PageSize = pagination.PageSize,
            });
    }

    public async Task<ServiceResult<IEnumerable<ReservationSummaryDto>>> GetTodayReservationsAsync(
        int? doctorId = null)
    {
        var today = _clock.Today;
        var query = _uow.Reservations.Query()
            .Where(r => r.ReservationDate == today);
        if (doctorId.HasValue)
            query = query.Where(r => r.DoctorId == doctorId.Value);

        var summaries = await query
            .OrderBy(r => r.ReservationTime)
            .ThenBy(r => r.Id)
            .Select(r => new ReservationSummaryDto
            {
                Id = r.Id,
                PatientId = r.PatientId,
                PatientName = r.Patient != null ? $"{r.Patient.FirstName} {r.Patient.LastName}" : "",
                DoctorName = r.Doctor != null ? r.Doctor.FullName : "",
                ClinicName = r.Clinic != null ? r.Clinic.Name : "",
                TreatmentTypeName = r.TreatmentType != null ? r.TreatmentType.TypeName : "",
                ReservationDate = r.ReservationDate,
                ReservationTime = r.ReservationTime,
                StatusName = r.Status != null ? r.Status.StatusName : "Unknown",
                StatusColor = r.Status != null ? r.Status.ColorCode : "#6c757d",
                Category = r.Category.ToString(),
                IsPaid = r.IsPaid,
                QueueStatus = r.QueueStatus,
                HasCollectibleBalance =
                (r.QueueStatus == PatientQueueStatus.InConsultation ||
                 r.QueueStatus == PatientQueueStatus.Finished) &&
                r.Status!.StatusName != "Cancelled" &&
                r.Status.StatusName != "NoShow" &&
                (r.TotalAmount ?? 0m) >
                    (r.Payments.AsQueryable()
                        .Where(Coverage.Covers)
                        .Sum(p => (decimal?)p.Amount) ?? 0m)
            }).ToListAsync();

        return ServiceResult<IEnumerable<ReservationSummaryDto>>.Success(summaries);
    }
    //----New Board Implementation for today reservation---//
    public async Task<ServiceResult<AppointmentBoardDto>> GetAppointmentBoardAsync(
    DateTime date,
    int? doctorId = null,
    int? clinicId = null)
    {
        var selectedDate = date.Date;

        if (selectedDate == DateTime.MaxValue.Date)
            return ServiceResult<AppointmentBoardDto>.Failure("Invalid appointment date.");

        if (doctorId.HasValue && doctorId.Value <= 0)
            return ServiceResult<AppointmentBoardDto>.Failure("Invalid doctor.");

        if (clinicId.HasValue && clinicId.Value <= 0)
            return ServiceResult<AppointmentBoardDto>.Failure("Invalid clinic.");

        var nextDate = selectedDate.AddDays(1);

        var query = _uow.Reservations
            .Query()
            .Where(r =>
                r.ReservationDate >= selectedDate &&
                r.ReservationDate < nextDate);

        if (doctorId.HasValue)
            query = query.Where(r => r.DoctorId == doctorId.Value);

        if (clinicId.HasValue)
            query = query.Where(r => r.ClinicId == clinicId.Value);

        var reservations = await query
            .OrderBy(r => r.ReservationTime)
            .ThenBy(r => r.Id)
            .Select(r => new ReservationSummaryDto
            {
                Id = r.Id,
                PatientId = r.PatientId,
                PatientName = r.Patient != null
                    ? r.Patient.FirstName + " " + r.Patient.LastName
                    : "",
                DoctorName = r.Doctor != null ? r.Doctor.FullName : "",
                ClinicName = r.Clinic != null ? r.Clinic.Name : "",
                TreatmentTypeName = r.TreatmentType != null
                    ? r.TreatmentType.TypeName
                    : "",
                ReservationDate = r.ReservationDate,
                ReservationTime = r.ReservationTime,
                StatusName = r.Status != null ? r.Status.StatusName : "Unknown",
                StatusColor = r.Status != null ? r.Status.ColorCode : "#6c757d",
                Category = r.Category.ToString(),
                IsPaid = r.IsPaid
            })
            .ToListAsync();

        return ServiceResult<AppointmentBoardDto>.Success(
            new AppointmentBoardDto
            {
                Date = selectedDate,
                DoctorId = doctorId,
                ClinicId = clinicId,
                Reservations = reservations
            });
    }
    //------------------------Queue Service Implementation----------------------------//
    public async Task<List<QueueDoctorOptionDto>> GetQueueDoctorOptionsAsync(
    int? clinicId = null)
    {
        var today = _clock.Today;
        var tomorrow = today.AddDays(1);

        var query = _uow.Reservations
            .Query()
            .Where(r =>
                r.ReservationDate >= today &&
                r.ReservationDate < tomorrow);

        if (clinicId.HasValue)
            query = query.Where(r => r.ClinicId == clinicId.Value);

        return await query
            .Select(r => new
            {
                r.DoctorId,
                DoctorName = r.Doctor.FullName
            })
            .Distinct()
            .OrderBy(r => r.DoctorName)
            .ThenBy(r => r.DoctorId)
            .Select(r => new QueueDoctorOptionDto
            {
                DoctorId = r.DoctorId,
                DoctorName = r.DoctorName
            })
            .ToListAsync();
    }
    /// <summary>
    /// Today's bookings that haven't been checked in yet. The queue lists them separately, so a doctor sees who
    /// is expected before the front desk checks them in.
    /// </summary>
    public async Task<List<DoctorQueueEntryDto>> GetExpectedArrivalsAsync(int? clinicId = null, int? doctorId = null)
    {
        var today = _clock.Today;
        var tomorrow = today.AddDays(1);

        var query = _uow.Reservations.Query()
            .Where(r =>
                r.ReservationDate >= today &&
                r.ReservationDate < tomorrow &&
                (r.Status.StatusName == "Pending" || r.Status.StatusName == "Confirmed") &&
                r.QueueStatus == PatientQueueStatus.NotCheckedIn);

        if (clinicId.HasValue)
            query = query.Where(r => r.ClinicId == clinicId.Value);
        if (doctorId.HasValue)
            query = query.Where(r => r.DoctorId == doctorId.Value);

        return await query
            .OrderBy(r => r.ReservationTime)
            .ThenBy(r => r.Doctor.FullName)
            .ThenBy(r => r.Id)
            .Select(r => new DoctorQueueEntryDto
            {
                ReservationId = r.Id,
                PatientId = r.PatientId,
                PatientName = r.Patient.FirstName + " " + r.Patient.LastName,
                DoctorId = r.DoctorId,
                DoctorName = r.Doctor.FullName,
                ClinicId = r.ClinicId,
                ClinicName = r.Clinic.Name,
                TreatmentTypeName = r.TreatmentType.TypeName,
                ReservationTime = r.ReservationTime,
                QueueStatus = r.QueueStatus,
            })
            .ToListAsync();
    }

    public async Task<ServiceResult<List<DoctorQueueEntryDto>>> GetDoctorQueueAsync(
      int? clinicId = null,
      int? doctorId = null)
    {
        if (clinicId.HasValue && clinicId.Value <= 0)
        {
            return ServiceResult<List<DoctorQueueEntryDto>>.Failure(
                "Invalid clinic.");
        }

        if (doctorId.HasValue && doctorId.Value <= 0)
        {
            return ServiceResult<List<DoctorQueueEntryDto>>.Failure(
                "Invalid doctor.");
        }

        var today = _clock.Today;
        var tomorrow = today.AddDays(1);

        var query = _uow.Reservations
            .Query()
            .Where(r =>
                r.ReservationDate >= today &&
                r.ReservationDate < tomorrow &&
                r.Status.StatusName == "Confirmed" &&
                (r.QueueStatus == PatientQueueStatus.Waiting ||
                 r.QueueStatus == PatientQueueStatus.InConsultation));

        if (clinicId.HasValue)
            query = query.Where(r => r.ClinicId == clinicId.Value);

        if (doctorId.HasValue)
            query = query.Where(r => r.DoctorId == doctorId.Value);

        var entries = await query
            .OrderBy(r => r.Doctor.FullName)
            .ThenBy(r => r.DoctorId)
            .ThenBy(r =>
                r.QueueStatus == PatientQueueStatus.InConsultation ? 0 : 1)
            .ThenBy(r => r.CheckedInAtUtc ?? DateTime.MaxValue)
            .ThenBy(r => r.ReservationTime)
            .ThenBy(r => r.Id)
            .Select(r => new DoctorQueueEntryDto
            {
                ReservationId = r.Id,
                PatientId = r.PatientId,
                PatientName = r.Patient.FirstName + " " + r.Patient.LastName,

                DoctorId = r.DoctorId,
                DoctorName = r.Doctor.FullName,

                ClinicId = r.ClinicId,
                ClinicName = r.Clinic.Name,

                TreatmentTypeName = r.TreatmentType.TypeName,
                ReservationTime = r.ReservationTime,

                QueueStatus = r.QueueStatus,
                CheckedInAtUtc = r.CheckedInAtUtc,
                ConsultationStartedAtUtc = r.ConsultationStartedAtUtc
            })
            .ToListAsync();

        return ServiceResult<List<DoctorQueueEntryDto>>.Success(entries);
    }
    public async Task<ServiceResult> CheckInAsync(int reservationId)
    {
        if (reservationId <= 0)
            return ServiceResult.Failure("Invalid reservation.");
        var confirmedStatusId = await _uow.ReservationStatuses
    .Query()
    .Where(s => s.StatusName == "Confirmed")
    .Select(s => (int?)s.Id)
    .FirstOrDefaultAsync();

        if (!confirmedStatusId.HasValue)
            return ServiceResult.Failure("Confirmed reservation status is not configured.");

        var today = _clock.Today;
        var tomorrow = today.AddDays(1);
        var checkedInAtUtc = DateTime.UtcNow;

        var affectedRows = await _uow.Reservations
            .Query()
            .Where(r =>
                r.Id == reservationId &&
                r.ReservationDate >= today &&
                r.ReservationDate < tomorrow &&
                (r.Status.StatusName == "Pending" ||
                 r.Status.StatusName == "Confirmed") &&
                r.QueueStatus == PatientQueueStatus.NotCheckedIn &&
                r.CheckedInAtUtc == null)
              .ExecuteUpdateAsync(setters => setters
                    .SetProperty(
                        r => r.StatusId,
                        confirmedStatusId.Value)
                    .SetProperty(
                        r => r.QueueStatus,
                        PatientQueueStatus.Waiting)
                    .SetProperty(
                        r => r.CheckedInAtUtc,
                        (DateTime?)checkedInAtUtc)
                    .SetProperty(
                        r => r.UpdatedAt,
                        (DateTime?)checkedInAtUtc));

        if (affectedRows == 0)
        {
            return ServiceResult.Failure(
                "Check-in was not applied. The reservation must be for today, " +
                "Pending or Confirmed, and not already checked in. " +
                "Refresh the page to see its current state.");
        }

        return ServiceResult.Success("Patient checked in successfully.");
    }
    public async Task<ServiceResult> StartConsultationAsync(
    int reservationId,
    int currentUserId,
    bool isAdmin)
    {
        if (reservationId <= 0 || currentUserId <= 0)
            return ServiceResult.Failure("Invalid reservation or user.");

        var startedAtUtc = DateTime.UtcNow;

        var affectedRows = await _uow.Reservations
            .Query()
            .Where(r =>
                r.Id == reservationId &&
                (isAdmin || r.DoctorId == currentUserId) &&
                (r.Status.StatusName == "Confirmed") &&
                r.QueueStatus == PatientQueueStatus.Waiting &&
                r.CheckedInAtUtc != null &&
                r.ConsultationStartedAtUtc == null &&
                r.QueueEndedAtUtc == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    r => r.QueueStatus,
                    PatientQueueStatus.InConsultation)
                .SetProperty(
                    r => r.ConsultationStartedAtUtc,
                    (DateTime?)startedAtUtc)
                .SetProperty(
                    r => r.UpdatedAt,
                    (DateTime?)startedAtUtc));

        if (affectedRows == 0)
        {
            return ServiceResult.Failure(
                "Consultation could not be started. The patient must be waiting " +
                "with an active reservation, and you must be the assigned doctor " +
                "or an administrator. Refresh the page.");
        }

        return ServiceResult.Success("Consultation started.");
    }
    public async Task<ServiceResult> UpdateReservationAsync(
    int reservationId, UpdateReservationRequest request, int updatedBy)
    {
        var r = await _uow.Reservations
                .Query()
                .FirstOrDefaultAsync(x => x.Id == reservationId);
        if (r is null) return ServiceResult.Failure("Reservation not found.");
        
        var isCompleted = await _uow.ReservationStatuses
                .Query()
                .AnyAsync(s => s.Id == r.StatusId && s.StatusName == "Completed");

        if (isCompleted)
            return ServiceResult.Failure("Completed reservations cannot be edited.");
        var treatmentType = await _uow.TreatmentTypes.GetByIdAsync(request.TreatmentTypeId);
        if (treatmentType is null) return ServiceResult.Failure("Treatment type not found.");

        // If the treatment type changed and the caller didn't explicitly supply a new
        // amount, re-derive the price from the new type instead of keeping the old one.
        var requestedAmount = ReservationRules.CanOverridePrice(await PermissionsAsync(updatedBy))
    ? request.TotalAmount
    : null;   // D4: only an Admin may change the price
        var totalAmount = requestedAmount
            ?? (request.TreatmentTypeId != r.TreatmentTypeId ? treatmentType.DefaultCost : r.TotalAmount);

        // P2 (D7): a new doctor, clinic, date, time or length must be a bookable time. An unchanged
        // reservation stays editable even if it was booked before calendars existed.
        var timeChanged = r.DoctorId != request.DoctorId || r.ClinicId != request.ClinicId
            || r.ReservationDate.Date != request.ReservationDate.Date || r.ReservationTime != request.ReservationTime
            || r.DurationMinutes != request.DurationMinutes;
        if (!timeChanged)
            return await ApplyReservationUpdateAsync(r, request, totalAmount);

        try
        {
            return await _uow.ExecuteDoctorBookingAsync(
                request.DoctorId,
                async () =>
                {
                    var problem = await BookingProblemAsync(request.DoctorId, request.ClinicId,
                        request.ReservationDate.Date, request.ReservationTime, request.DurationMinutes, excludeReservationId: r.Id);
                    return problem is not null
                        ? ServiceResult.Failure(problem)
                        : await ApplyReservationUpdateAsync(r, request, totalAmount);
                },
                result => result.IsSuccess);
        }
        catch (TimeoutException)
        {
            return ServiceResult.Failure("Another booking for this doctor is being saved. Try again in a moment.");
        }
    }

    private async Task<ServiceResult> ApplyReservationUpdateAsync(Reservation r, UpdateReservationRequest request, decimal? totalAmount)
    {
        var reservationId = r.Id;
        var updatedAtUtc = DateTime.UtcNow;
        var reason = request.Reason?.Trim();
        var notes = request.Notes?.Trim();

        // P6 (F12): "Covered" is recomputed from the payments for the new price. Before, a price
        // change kept the old value, so a visit could show Covered while a balance was due.
        var covered = await _uow.Payments.Query()
            .Where(p => p.ReservationId == reservationId)
            .Where(Coverage.Covers)
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;
        var isPaid = Coverage.IsCovered(totalAmount, covered);

        var affectedRows = await _uow.Reservations
            .Query()
            .Where(x =>
                x.Id == reservationId &&
                x.Status.StatusName != "Completed" &&
                x.StatusId == r.StatusId &&
                x.QueueStatus == r.QueueStatus &&
                x.UpdatedAt == r.UpdatedAt)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.DoctorId, request.DoctorId)
                .SetProperty(x => x.ClinicId, request.ClinicId)
                .SetProperty(x => x.TreatmentTypeId, request.TreatmentTypeId)
                .SetProperty(x => x.ReservationDate, request.ReservationDate)
                .SetProperty(x => x.ReservationTime, request.ReservationTime)
                .SetProperty(x => x.DurationMinutes, request.DurationMinutes)
                .SetProperty(x => x.Reason, reason)
                .SetProperty(x => x.Notes, notes)
                .SetProperty(x => x.TotalAmount, totalAmount)
                .SetProperty(x => x.IsPaid, isPaid)
                .SetProperty(x => x.UpdatedAt, (DateTime?)updatedAtUtc));

        if (affectedRows == 0)
        {
            return ServiceResult.Failure(
                "The reservation changed while saving or has been completed. " +
                "Reload the reservation before editing again.");
        }

        // Keep the snapshot's clinic current for the zero-cost payment below.
        r.ClinicId = request.ClinicId;

        // Same rationale as CreateReservationAsync: if this update is what made the
        // reservation free (e.g. the treatment type was changed to the nutrition
        // "Follow-up" type), record the $0 payment now so it shows up in reports too.
        // Guarded so switching back and forth doesn't create duplicate $0 rows.
        if (totalAmount.HasValue && totalAmount.Value == 0m)
        {
            var alreadyRecorded = await _uow.Payments
                .Query()
                .Where(p => p.ReservationId == r.Id && p.Status == PaymentStatusEnum.Active)
                .AnyAsync();
            if (!alreadyRecorded)
                await RecordZeroCostPaymentAsync(r, r.CreatedBy);
        }

        return ServiceResult.Success("Reservation updated.");
    }

    /// <summary>
    /// Records a $0 Payment for a reservation whose treatment type carries no charge, so
    /// the visit is genuinely visible everywhere payments are reported (dashboards,
    /// patient payment summary, etc.) instead of silently existing only as a reservation.
    /// </summary>
    private async Task RecordZeroCostPaymentAsync(Reservation reservation, int collectedBy)
    {
        var patientSourceId = await _uow.Patients
            .Query()
            .Where(p => p.Id == reservation.PatientId)
            .Select(p => p.PatientSourceId)
            .FirstOrDefaultAsync();

        var zeroPayment = new Payment
        {
            PatientId = reservation.PatientId,
            ReservationId = reservation.Id,
            ClinicId = reservation.ClinicId,
            PatientSourceId = patientSourceId,
            CollectedBy = collectedBy > 0 ? collectedBy : 1,
            Amount = 0m,
            OriginalAmount = 0m,
            PaymentMethod = PaymentMethodEnum.Cash,
            PaymentDate = DateTime.UtcNow,
            Notes = "Auto-recorded: this treatment type carries no charge.",
            CreatedAt = DateTime.UtcNow,
            SourceDeductionAmount = 0m,
            ClinicNetAmount = 0m,
            Status = PaymentStatusEnum.Active
        };
        await _uow.Payments.AddAsync(zeroPayment);
        await _uow.SaveChangesAsync();
    }

    public async Task<ServiceResult<ReservationDto>> UpdateStatusAsync(
    int reservationId,
    int statusId,
    int currentUserId)
    {
        if (reservationId <= 0 || currentUserId <= 0)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Invalid reservation or user.");
        }

        var targetStatus = await _uow.ReservationStatuses
            .Query()
            .Where(s => s.Id == statusId)
            .Select(s => s.StatusName)
            .FirstOrDefaultAsync();
        if (targetStatus is null)
            return ServiceResult<ReservationDto>.Failure("Invalid status.");

        var problem = await StatusChangeProblemAsync(reservationId, currentUserId, targetStatus);
        if (problem is not null)
            return ServiceResult<ReservationDto>.Failure(problem);

        try
        {
            return await _uow.ExecuteReservationStatusAsync(
                reservationId,
                () => UpdateStatusCoreAsync(
                    reservationId,
                    statusId,
                    currentUserId),
                result => result.IsSuccess);
        }
        catch (TimeoutException)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Another request is updating this reservation. Refresh and try again.");
        }
    }
    private async Task<ServiceResult<ReservationDto>> UpdateStatusCoreAsync(
        int reservationId,
        int statusId,
        int currentUserId)
    {
        var targetStatus = await _uow.ReservationStatuses
            .Query()
            .Where(s => s.Id == statusId)
            .Select(s => s.StatusName)
            .FirstOrDefaultAsync();

        if (targetStatus is null)
            return ServiceResult<ReservationDto>.Failure("Invalid status.");

        var isCompleted = targetStatus == "Completed";
        var isCancelledOrNoShow =
            targetStatus == "Cancelled" || targetStatus == "NoShow";

        var closesQueue = isCompleted || isCancelledOrNoShow;
        var isPending = targetStatus == "Pending";
        var isActiveStatus = isPending || targetStatus == "Confirmed";
        var updatedAtUtc = DateTime.UtcNow;

        var affectedRows = await _uow.Reservations
            .Query()
            .Where(r =>
                        r.Id == reservationId &&
                        r.Status.StatusName != "Completed" &&
                        (!isCompleted ||
                         (r.Status.StatusName == "Confirmed" &&
                          r.QueueStatus == PatientQueueStatus.InConsultation &&
                          r.ConsultationStartedAtUtc != null &&
                          r.QueueEndedAtUtc == null)) &&
                        (!isPending ||
                         (r.QueueStatus != PatientQueueStatus.Waiting &&
                          r.QueueStatus != PatientQueueStatus.InConsultation)) &&
                        (!isActiveStatus ||
                         (r.QueueStatus != PatientQueueStatus.Finished &&
                          r.QueueStatus != PatientQueueStatus.Left)))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    r => r.StatusId,
                    statusId)
                .SetProperty(
                    r => r.QueueEndedAtUtc,
                    r => closesQueue &&
                         (r.QueueStatus == PatientQueueStatus.Waiting ||
                          r.QueueStatus == PatientQueueStatus.InConsultation)
                        ? r.QueueEndedAtUtc ?? (DateTime?)updatedAtUtc
                        : r.QueueEndedAtUtc)
                .SetProperty(
                    r => r.QueueStatus,
                    r => closesQueue &&
                         (r.QueueStatus == PatientQueueStatus.Waiting ||
                          r.QueueStatus == PatientQueueStatus.InConsultation)
                        ? (isCompleted
                            ? PatientQueueStatus.Finished
                            : PatientQueueStatus.Left)
                        : r.QueueStatus)
                .SetProperty(
                    r => r.UpdatedAt,
                    (DateTime?)updatedAtUtc));

        if (affectedRows == 0)
        {
            return ServiceResult<ReservationDto>.Failure(
                isCompleted
                    ? "Completion was not applied. The reservation must be Confirmed " +
                      "and its queue must be In Consultation with a recorded start " +
                      "time and no end time."
                    : "Status was not changed. The reservation may be missing or completed, " +
                      "or the requested status conflicts with its queue state. " +
                      "Refresh the page.");
        }

        if (targetStatus == "Cancelled")
        {
            await ReopenFollowUpAfterCancellationAsync(
                reservationId,
                currentUserId);
        }
        var reservation = await GetReservationDtoByIdAsync(reservationId);

        if (reservation is null)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Status changed, but the reservation could not be reloaded.");
        }

        return ServiceResult<ReservationDto>.Success(reservation);
    }

   
    public async Task<ServiceResult> CancelReservationAsync(
    int reservationId,
    int currentUserId,
    string? reason = null)
    {
        if (reservationId <= 0 || currentUserId <= 0)
            return ServiceResult.Failure("Invalid reservation or user.");

        var problem = await StatusChangeProblemAsync(reservationId, currentUserId, "Cancelled");
        if (problem is not null)
            return ServiceResult.Failure(problem);

        try
        {
            return await _uow.ExecuteReservationStatusAsync(
                reservationId,
                () => CancelReservationCoreAsync(
                    reservationId,
                    currentUserId,
                    reason),
                result => result.IsSuccess);
        }
        catch (TimeoutException)
        {
            return ServiceResult.Failure(
                "Another request is updating this reservation. Refresh and try again.");
        }
    }
    private async Task<ServiceResult> CancelReservationCoreAsync(
        int reservationId,
        int currentUserId,
        string? reason)
    {
        var cancelledStatusId = await _uow.ReservationStatuses
            .Query()
            .Where(s => s.StatusName == "Cancelled")
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();

        if (!cancelledStatusId.HasValue)
            return ServiceResult.Failure(
                "The Cancelled reservation status is not configured.");

        var updatedAtUtc = DateTime.UtcNow;
        var cancellationNote = string.IsNullOrWhiteSpace(reason)
            ? null
            : $" | Cancelled: {reason.Trim()}";

        var affectedRows = await _uow.Reservations
            .Query()
            .Where(r =>
                r.Id == reservationId &&
                r.Status.StatusName != "Completed" &&
                r.Status.StatusName != "Cancelled" &&
                r.QueueStatus != PatientQueueStatus.Finished)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(
                    r => r.StatusId,
                    cancelledStatusId.Value)
                .SetProperty(
                    r => r.QueueEndedAtUtc,
                    r => r.QueueStatus == PatientQueueStatus.Waiting ||
                         r.QueueStatus == PatientQueueStatus.InConsultation
                        ? r.QueueEndedAtUtc ?? (DateTime?)updatedAtUtc
                        : r.QueueEndedAtUtc)
                .SetProperty(
                    r => r.QueueStatus,
                    r => r.QueueStatus == PatientQueueStatus.Waiting ||
                         r.QueueStatus == PatientQueueStatus.InConsultation
                        ? PatientQueueStatus.Left
                        : r.QueueStatus)
                .SetProperty(
                    r => r.Notes,
                    r => cancellationNote == null
                        ? r.Notes
                        : (r.Notes ?? string.Empty) + cancellationNote)
                .SetProperty(
                    r => r.UpdatedAt,
                    (DateTime?)updatedAtUtc));

        if (affectedRows == 0)
        {
            return ServiceResult.Failure(
                "Cancellation was not applied. The reservation may be missing, " +
                "already cancelled, completed, or its queue may be finished. " +
                "Refresh the page.");
        }

        await ReopenFollowUpAfterCancellationAsync(
                reservationId,
                currentUserId);
        return ServiceResult.Success("Reservation cancelled.");
    }

    public async Task<ServiceResult<IEnumerable<TreatmentTypeDto>>> GetTreatmentTypesAsync(
    string? category = null)
    {
        var query = _uow.TreatmentTypes
            .Query()
            .Where(t => t.IsActive);

        if (!string.IsNullOrWhiteSpace(category) &&
            Enum.TryParse<TreatmentCategory>(category, out var cat))
        {
            query = query.Where(t => t.Category == cat);
        }

        var types = await query
            .Select(t => new TreatmentTypeDto
            {
                Id = t.Id,
                Category = t.Category.ToString(),
                TypeName = t.TypeName,
                Description = t.Description,
                DefaultCost = t.DefaultCost,
                DurationMinutes = t.DurationMinutes,
                IsActive = t.IsActive
            })
            .ToListAsync();

        return ServiceResult<IEnumerable<TreatmentTypeDto>>.Success(types);
    }
    //----Consultation Service Implementation----//
    public async Task<ServiceResult<ConsultationContextDto>>
    GetConsultationContextAsync(
        int reservationId,
        int currentUserId,
        bool isAdmin)
    {
        if (reservationId <= 0 || currentUserId <= 0)
        {
            return ServiceResult<ConsultationContextDto>.Failure(
                "Invalid reservation or user.");
        }

        var reservation = await _uow.Reservations
            .Query()
            .Where(r =>
                r.Id == reservationId &&
                (isAdmin || r.DoctorId == currentUserId))
            .Select(r => new
            {
                r.Id,
                r.PatientId,
                r.DoctorId,
                r.Category,
                r.QueueStatus,
                StatusName = r.Status.StatusName,
                PatientRecordId = r.MedicalRecordId   // P5c: the record this visit is documented in
            })
            .FirstOrDefaultAsync();

        if (reservation is null)
        {
            return ServiceResult<ConsultationContextDto>.Failure(
                "Reservation not found or you are not its assigned doctor.");
        }

        if (reservation.StatusName != "Confirmed" ||
            reservation.QueueStatus != PatientQueueStatus.InConsultation)
        {
            return ServiceResult<ConsultationContextDto>.Failure(
                "The reservation must be in consultation before opening this workspace.");
        }

        return ServiceResult<ConsultationContextDto>.Success(
            new ConsultationContextDto
            {
                ReservationId = reservation.Id,
                PatientId = reservation.PatientId,
                DoctorId = reservation.DoctorId,
                Category = reservation.Category.ToString(),
                PatientRecordId = reservation.PatientRecordId
            });
    }
    public async Task<int?> GetVisitInConsultationAsync(int recordId) =>
        await _uow.Reservations.Query()
            .Where(r => r.MedicalRecordId == recordId &&
                        r.Status.StatusName == "Confirmed" &&
                        r.QueueStatus == PatientQueueStatus.InConsultation)
            .OrderByDescending(r => r.ConsultationStartedAtUtc)
            .Select(r => (int?)r.Id)
            .FirstOrDefaultAsync();

    public async Task<ServiceResult<ReservationDto>> CompleteConsultationAsync(
    int recordId,
    int currentUserId,
    bool isAdmin,
    int? visitId = null)
    {
        if (recordId <= 0 || currentUserId <= 0)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Invalid record or user.");
        }

        // P5c: a record can document several visits; complete the one given, or the one in consultation.
        var reservationId = visitId ?? await GetVisitInConsultationAsync(recordId);

        if (!reservationId.HasValue)
        {
            return ServiceResult<ReservationDto>.Failure(
                "No visit in consultation is documented in this record.");
        }

        var completedStatusId = await _uow.ReservationStatuses
            .Query()
            .Where(s => s.StatusName == "Completed")
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();

        if (!completedStatusId.HasValue)
        {
            return ServiceResult<ReservationDto>.Failure(
                "The Completed reservation status is not configured.");
        }

        var completedAtUtc = DateTime.UtcNow;

        var affectedRows = await _uow.Reservations
            .Query()
            .Where(r =>
                r.Id == reservationId.Value &&
                (isAdmin || r.DoctorId == currentUserId) &&
                r.Status.StatusName == "Confirmed" &&
                r.QueueStatus == PatientQueueStatus.InConsultation &&
                r.ConsultationStartedAtUtc != null &&
                r.QueueEndedAtUtc == null &&
                // P5c: the visit must be documented in this record of the same patient. The record may
                // have been opened by another doctor (continued records); the visit's doctor is checked above.
                r.MedicalRecordId == recordId &&
                r.MedicalRecord!.PatientId == r.PatientId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(r => r.StatusId, completedStatusId.Value)
                .SetProperty(
                    r => r.QueueStatus,
                    PatientQueueStatus.Finished)
                .SetProperty(
                    r => r.QueueEndedAtUtc,
                    (DateTime?)completedAtUtc)
                .SetProperty(
                    r => r.UpdatedAt,
                    (DateTime?)completedAtUtc));

        if (affectedRows == 0)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Consultation was not completed. You must be the assigned " +
                "doctor or an administrator, and the reservation must still " +
                "be in consultation with its matching medical record. " +
                "Refresh the page.");
        }

        var reservation = await GetReservationDtoByIdAsync(
            reservationId.Value);

        if (reservation is null)
        {
            return ServiceResult<ReservationDto>.Failure(
                "Consultation was completed, but the reservation could not be reloaded.");
        }

        return ServiceResult<ReservationDto>.Success(reservation);
    }
    // ── Mappers ──────────────────────────────────────────────
    private async Task<ReservationDto?> GetReservationDtoByIdAsync(int reservationId)
    {
        return await _uow.Reservations.Query()
            .Where(r => r.Id == reservationId)
            .Select(r => new ReservationDto
            {
                Id = r.Id,
                StatusId = r.StatusId,
                PatientId = r.PatientId,
                PatientName = r.Patient != null
                    ? $"{r.Patient.FirstName} {r.Patient.LastName}"
                    : "",

                DoctorId = r.DoctorId,
                DoctorName = r.Doctor != null
                    ? r.Doctor.FullName
                    : "",

                ClinicId = r.ClinicId,
                ClinicName = r.Clinic != null
                    ? r.Clinic.Name
                    : "",

                TreatmentTypeId = r.TreatmentTypeId,
                TreatmentTypeName = r.TreatmentType != null
                    ? r.TreatmentType.TypeName
                    : "",

                StatusName = r.Status != null
                    ? r.Status.StatusName
                    : "",

                StatusColor = r.Status != null
                    ? r.Status.ColorCode
                    : "#6c757d",

                Category = r.Category.ToString(),

                ReservationDate = r.ReservationDate,
                ReservationTime = r.ReservationTime,
                DurationMinutes = r.DurationMinutes,

                Reason = r.Reason,
                Notes = r.Notes,

                IsPaid = r.IsPaid,
                TotalAmount = r.TotalAmount,

                CreatedAt = r.CreatedAt,
                QueueStatus = r.QueueStatus,
                CheckedInAtUtc = r.CheckedInAtUtc,
                ConsultationStartedAtUtc = r.ConsultationStartedAtUtc
            })
            .FirstOrDefaultAsync();
    }
    // M6b: the visit history printout. Each visit with its collected and written-off amounts, classified by the
    // same rules as the Payments tab and the payment dashboard (VisitPaymentState). Dates are clinic dates.
    public async Task<ServiceResult<VisitHistoryDto>> GetVisitHistoryAsync(int patientId, DateTime? from = null, DateTime? to = null)
    {
        if (from.HasValue && to.HasValue && from.Value.Date > to.Value.Date)
            return ServiceResult<VisitHistoryDto>.Failure("The start date must be on or before the end date.");

        var query = _uow.Reservations.Query().Where(r => r.PatientId == patientId);
        if (from.HasValue) query = query.Where(r => r.ReservationDate >= from.Value.Date);
        if (to.HasValue) query = query.Where(r => r.ReservationDate < to.Value.Date.AddDays(1));

        var visits = await query
            .OrderByDescending(r => r.ReservationDate)
            .ThenByDescending(r => r.ReservationTime)
            .ThenByDescending(r => r.Id)
            .Select(r => new
            {
                r.Id,
                r.ReservationDate,
                r.ReservationTime,
                TreatmentTypeName = r.TreatmentType != null ? r.TreatmentType.TypeName : "",
                ClinicName = r.Clinic != null ? r.Clinic.Name : "",
                DoctorName = r.Doctor != null ? r.Doctor.FullName : "",
                StatusName = r.Status != null ? r.Status.StatusName : "",
                r.QueueStatus,
                r.TotalAmount,
                Collected = r.Payments.Where(p => p.Status == PaymentStatusEnum.Active).Sum(p => (decimal?)p.Amount) ?? 0m,
                WrittenOff = r.Payments.Where(p => p.Status == PaymentStatusEnum.WrittenOff).Sum(p => (decimal?)p.Amount) ?? 0m,
            })
            .ToListAsync();

        var rows = visits.Select(v =>
        {
            var state = VisitPaymentState.Classify(v.StatusName, v.QueueStatus, v.TotalAmount, v.Collected, v.WrittenOff);
            return new VisitHistoryRowDto
            {
                ReservationId = v.Id,
                ReservationDate = v.ReservationDate,
                ReservationTime = v.ReservationTime,
                TreatmentTypeName = v.TreatmentTypeName,
                ClinicName = v.ClinicName,
                DoctorName = v.DoctorName,
                StatusName = v.StatusName,
                QueueStatus = v.QueueStatus,
                Price = v.TotalAmount,
                Collected = v.Collected,
                WrittenOff = v.WrittenOff,
                Payment = state,
                Due = state == VisitPayment.BalanceDue ? Coverage.Due(v.TotalAmount, v.Collected + v.WrittenOff) : 0m,
            };
        }).ToList();

        return ServiceResult<VisitHistoryDto>.Success(new VisitHistoryDto
        {
            PatientId = patientId,
            From = from?.Date,
            To = to?.Date,
            Rows = rows,
            TotalCharged = rows.Where(r => r.StatusName is not ("Cancelled" or "NoShow")).Sum(r => r.Price ?? 0m),
            TotalCollected = rows.Sum(r => r.Collected),
            TotalWrittenOff = rows.Sum(r => r.WrittenOff),
            TotalDue = rows.Sum(r => r.Due),
        });
    }
}
