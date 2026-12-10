using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BachpanSchool.Authorization;

/// <summary>
/// Only an authenticated ADMIN may add, update or delete records in the controller
/// this is placed on (attendance, marks, teacher payroll, student charges, teacher details).
/// Any logged-in user may still open the read-only pages.
///
/// A request counts as a change when it is not a GET/HEAD request, or when the action
/// name starts with Create, Edit, Delete, Mark, Generate, Pay, Add, Save, Update, Remove,
/// Bulk, Import or Upload (the forms that make changes).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public sealed class AdminOnlyWritesAttribute : Attribute, IAuthorizationFilter
{
    public const string AdminRole = "ADMIN";

    private static readonly string[] WritePrefixes =
    {
        "Create", "Edit", "Delete", "Mark", "Generate", "Pay", "Add", "Save",
        "Update", "Remove", "Bulk", "Import", "Upload"
    };

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        if (!IsWriteRequest(context)) return;

        if (!user.IsInRole(AdminRole))
        {
            context.Result = new RedirectToActionResult("AccessDenied", "Account", new { area = "" });
        }
    }

    private static bool IsWriteRequest(AuthorizationFilterContext context)
    {
        var method = context.HttpContext.Request.Method;
        if (!HttpMethods.IsGet(method) && !HttpMethods.IsHead(method)) return true;

        var action = (context.ActionDescriptor as ControllerActionDescriptor)?.ActionName ?? string.Empty;
        return WritePrefixes.Any(p => action.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }
}
