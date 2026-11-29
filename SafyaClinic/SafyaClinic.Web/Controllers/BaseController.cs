using Microsoft.AspNetCore.Mvc;
using SafyaClinic.Application.DTOs.Common;
using System.Security.Claims;
using SafyaClinic.Web.Services.Files;
using SafyaClinic.Web.Security;
using SafyaClinic.Domain.Enums;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Localization;
using SafyaClinic.Web.Localization;

namespace SafyaClinic.Web.Controllers
{
    public abstract class BaseController : Controller
    {
        // ── Identity ─────────────────────────────────────────────

        protected int CurrentUserId =>
            int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "0");

        // F4b: what a user may do is a permission from their groups.
        protected Task<bool> CanAsync(string permission) =>
            HttpContext.RequestServices.GetRequiredService<ICurrentPermissions>().HasAsync(permission);

        // F4c: clinicians see their own day on the dashboard (clinician type, not roles).
        protected bool IsClinician =>
            User.FindFirstValue(AuthClaims.ClinicianType) is { } type && type != nameof(ClinicianType.None);
        // ── Messages in the person's language (M7c) ─────────────

        /// <summary>The shared English/Arabic texts.</summary>
        protected IStringLocalizer<SharedResource> Texts =>
            HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();

        /// <summary>A message from a service, in the person's language (see <see cref="MessageTranslator"/>).</summary>
        protected string Translate(string message) => Texts.Translate(message);

        /// <summary>
        /// M7c: every form error (from a service, a check or a value that couldn't be read) is shown in the person's
        /// language. Toasts are translated where they're shown (_Toasts).
        /// </summary>
        public override void OnActionExecuted(ActionExecutedContext context)
        {
            base.OnActionExecuted(context);
            foreach (var entry in ModelState.Values)
            {
                if (entry.Errors.Count == 0) continue;
                var translated = entry.Errors
                    .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? e : new Microsoft.AspNetCore.Mvc.ModelBinding.ModelError(Translate(e.ErrorMessage)))
                    .ToList();
                entry.Errors.Clear();
                foreach (var e in translated) entry.Errors.Add(e);
            }
        }

        // ── TempData alerts (rendered in _Layout) ────────────────

        protected void Success(string message) =>
            TempData["Success"] = message;

        // P2c: bookings a calendar change would strand ("#41 Sat …"), so the page can link each to Move.
        protected void NoteStrandedBookings(IEnumerable<string> errors)
        {
            var ids = errors
                .SelectMany(e => System.Text.RegularExpressions.Regex.Matches(e, @"#(\d+) ").Select(m => m.Groups[1].Value))
                .Distinct()
                .ToList();
            if (ids.Count > 0) TempData["StrandedBookings"] = string.Join(",", ids);
        }

        protected void Error(string message) =>
            TempData["Error"] = message;

        protected void Warning(string message) =>
            TempData["Warning"] = message;
        // ── Attachments (S3) ────────────────────────────────────

        // Streams a stored attachment. Only PDF/JPG/PNG are shown inline;
        // anything else is downloaded. nosniff stops browsers guessing a type.
        protected IActionResult AttachmentResult(FileToServe? file, bool download)
        {
            if (file is null) return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return download || !file.Inline
                ? PhysicalFile(file.FullPath, file.ContentType, file.DownloadName)
                : PhysicalFile(file.FullPath, file.ContentType);
        }
        // ── ServiceResult → redirect helpers ────────────────────

        protected IActionResult RedirectWithSuccess(string message, string action,
            string? controller = null, object? routeValues = null)
        {
            Success(message);
            return controller is null
                ? RedirectToAction(action, routeValues)
                : RedirectToAction(action, controller, routeValues);
        }

        protected void ApplyErrors<T>(ServiceResult<T> result)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(string.Empty, e);
        }

        protected void ApplyErrors(ServiceResult result)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(string.Empty, e);
        }
    }
 }
