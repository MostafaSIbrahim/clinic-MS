using SafyaClinic.Application.DTOs.Common;
using SafyaClinic.Application.DTOs.Nutrition;

namespace SafyaClinic.Application.Interfaces.Services;

public interface INutritionService
{
    // Packages
    Task<ServiceResult<NutritionPackageDto>> CreatePackageAsync(CreateNutritionPackageDto request, int createdBy);
    Task<ServiceResult<NutritionPackageDto>> GetPackageByIdAsync(int packageId);
    Task<ServiceResult<IEnumerable<NutritionPackageDto>>> GetActivePackagesAsync();
    Task<ServiceResult> DeactivatePackageAsync(int packageId);
    Task<ServiceResult<NutritionPackageDto>> UpdatePackageAsync(int packageId, CreateNutritionPackageDto request, int updatedBy);   // N1a

    // Enrollments
    Task<ServiceResult<PatientEnrollmentDto>> EnrollPatientAsync(CreateEnrollmentDto request, int enrolledBy);
    Task<ServiceResult<PatientEnrollmentDto>> GetEnrollmentByIdAsync(int enrollmentId);
    Task<ServiceResult<IEnumerable<PatientEnrollmentDto>>> GetPatientEnrollmentsAsync(int patientId);
    Task<ServiceResult> UpdateEnrollmentStatusAsync(int enrollmentId, string status);

    // Weekly follow-ups
    Task<ServiceResult<WeeklyFollowUpDto>> RecordFollowUpAsync(int enrollmentId, RecordFollowUpDto request, int recordedBy);
    Task<ServiceResult<WeeklyFollowUpDto>> GetFollowUpByIdAsync(int followUpId);
    Task<ServiceResult<IEnumerable<WeeklyFollowUpDto>>> GetEnrollmentFollowUpsAsync(int enrollmentId);
    Task<ServiceResult> CompleteFollowUpAsync(int followUpId);
    Task<ServiceResult<WeeklyFollowUpDto>> UpdateFollowUpAsync(int followUpId, RecordFollowUpDto request, int updatedBy);
    Task<ServiceResult> DeleteFollowUpAsync(int followUpId);
    /// <summary>M4d: the follow-up form's lines: this week, the coming weeks' plan, and the item lists.</summary>
    Task<ServiceResult<FollowUpFormDto>> GetFollowUpFormAsync(int enrollmentId, int? followUpId, RecordFollowUpDto? posted = null);

    // ── Injection Type catalog (feature 5); editing is in the catalogue editor (M5a) ──
    Task<ServiceResult<IEnumerable<InjectionTypeDto>>> GetInjectionTypesAsync(bool includeInactive = false);

    // ── Vitamin Type catalog (feature 6); editing is in the catalogue editor (M5a) ──
    Task<ServiceResult<IEnumerable<VitaminTypeDto>>> GetVitaminTypesAsync(bool includeInactive = false);
}