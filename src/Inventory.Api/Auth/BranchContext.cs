using Inventory.Data;
using Inventory.Entities.Contracts;
using Inventory.Services.Organization;

namespace Inventory.Api.Auth;

public static class BranchContext
{
    public const string Header = "X-Branch-Id";

    public static IApplicationBuilder UseBranchContext(this IApplicationBuilder app) => app.Use(async (http, next) =>
    {
        if (http.User.Identity?.IsAuthenticated == true)
        {
            var request = http.RequestServices.GetRequiredService<RequestContext>();
            var userId = http.User.GetUserId();
            int? requested = int.TryParse(http.Request.Headers[Header], out var id) ? id : null;
            var branches = await http.RequestServices.GetRequiredService<ICompanyService>()
                .ResolveAsync(userId, http.User.IsInAnyRole(AuthSetup.ManagementRoles), requested, http.RequestAborted);
            request.UserId = userId;
            request.BranchId = branches.ActiveBranchId;
            http.Items[nameof(MyBranchesResponse)] = branches;
        }
        await next(http);
    });

    public static MyBranchesResponse GetBranches(this HttpContext http) =>
        http.Items[nameof(MyBranchesResponse)] as MyBranchesResponse ?? new MyBranchesResponse(null, []);
}
