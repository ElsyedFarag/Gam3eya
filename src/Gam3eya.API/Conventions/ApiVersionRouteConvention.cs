using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace Gam3eya.API.Conventions;

/// <summary>
/// Inserts "v1/" right after "api/" in every controller- and action-level
/// route template - "api/users" becomes "api/v1/users", and an absolute
/// action-level override like
/// <c>[HttpGet("~/api/groups/{groupId:guid}/installments")]</c> (see
/// InstallmentsController, PaymentsController, PayoutsController) becomes
/// <c>~/api/v1/groups/{groupId:guid}/installments</c>.
///
/// A hand-rolled convention rather than the Asp.Versioning package:
/// this project only ever needs one thing from "API versioning" - a
/// stable version segment in the URL so a future v2 doesn't have to
/// break v1 callers - not content negotiation, header-based versioning,
/// or multiple versions live at once. A whole extra dependency (plus its
/// own Swagger integration package to keep /swagger grouping correctly)
/// isn't worth it for that, and this file is genuinely simpler to read
/// than the attribute-per-controller setup the package would need across
/// 19 controllers.
///
/// IMPORTANT - this is a breaking route change for every existing
/// caller. Two things outside this codebase need updating after
/// deploying it, both already done in this change:
///   - the frontend's VITE_API_BASE_URL (now ends in /v1 - see
///     src/lib/api.ts's default and .env.example)
///   - Paymob's dashboard "Notification URL" / "Redirection URL" for
///     this integration, which point at this API's own webhook endpoint
///     and must be updated to the new /api/v1/... path (see SECRETS.md)
/// </summary>
public class ApiVersionRouteConvention : IApplicationModelConvention
{
    private const string Marker = "api/";

    public void Apply(ApplicationModel application)
    {
        foreach (var controller in application.Controllers)
        {
            foreach (var selector in controller.Selectors)
            {
                Rewrite(selector.AttributeRouteModel);
            }

            foreach (var action in controller.Actions)
            {
                foreach (var selector in action.Selectors)
                {
                    Rewrite(selector.AttributeRouteModel);
                }
            }
        }
    }

    private static void Rewrite(AttributeRouteModel? routeModel)
    {
        if (routeModel?.Template is not { } template)
        {
            // Action selectors with no route template of their own
            // (e.g. a plain [HttpGet] relative to the controller route)
            // are combined with the controller's already-rewritten
            // template at request-routing time - nothing to do here.
            return;
        }

        var index = template.IndexOf(Marker, StringComparison.Ordinal);

        if (index < 0)
        {
            if (template.Equals("api", StringComparison.Ordinal))
            {
                routeModel.Template = "api/v1";
            }

            return;
        }

        routeModel.Template = template.Insert(index + Marker.Length, "v1/");
    }
}
