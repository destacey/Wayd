using Microsoft.AspNetCore.Mvc.ModelBinding;
using Wayd.Infrastructure.Middleware;
using System.Net;

namespace Wayd.Web.Api.Extensions;

public static class ProblemDetailsExtensions
{
    /// <summary>
    /// Builds the 422 body for a CSV import's per-row validation failures.
    /// </summary>
    /// <remarks>
    /// The import endpoints collect row failures into <c>ModelState</c> themselves, so the automatic
    /// model-state filter never shapes their response. This applies the same enrichment the rest of the API
    /// uses, so an import's 422 carries the <c>errors: { field: [message] }</c> dictionary like every other.
    /// Do not return the raw FluentValidation result: it serialises <c>errors</c> as an array of objects, which
    /// a ProblemDetails client flattens to <c>[object Object]</c>.
    /// </remarks>
    public static ValidationProblemDetails ForValidationErrors(ModelStateDictionary modelState, HttpContext context) =>
        ExceptionMiddleware.EnrichValidationProblemDetails(new ValidationProblemDetails(modelState), context);

    public static ProblemDetails ForBadRequest(string error, HttpContext context)
    {
        var problemDetails = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
            Title = "Bad Request",
            Status = (int)HttpStatusCode.BadRequest,
            Detail = error,
            Instance = $"{context.Request.Method} {context.Request.Path}",
            Extensions =
                {
                    ["requestId"] = context.TraceIdentifier,
                    ["traceId"] = ProblemTrace.Id(context)
                }
        };
        return problemDetails;
    }

    /// <summary>A 404 body that says why nothing was found, for when the reason is not simply an unknown id.</summary>
    public static ProblemDetails ForNotFound(string error, HttpContext context)
    {
        return new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.4",
            Title = "Not Found",
            Status = (int)HttpStatusCode.NotFound,
            Detail = error,
            Instance = $"{context.Request.Method} {context.Request.Path}",
            Extensions =
                {
                    ["requestId"] = context.TraceIdentifier,
                    ["traceId"] = ProblemTrace.Id(context)
                }
        };
    }

    public static ProblemDetails ForConflict(string error, HttpContext context)
    {
        var problemDetails = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
            Title = "Conflict",
            Status = (int)HttpStatusCode.Conflict,
            Detail = error,
            Instance = $"{context.Request.Method} {context.Request.Path}",
            Extensions =
                {
                    ["requestId"] = context.TraceIdentifier,
                    ["traceId"] = ProblemTrace.Id(context)
                }
        };
        return problemDetails;
    }

    public static ProblemDetails ForUnknownIdOrKeyType(HttpContext context)
    {
        return ForBadRequest("Unknown id or key type.", context);
    }

    /// <summary>
    /// A 400 body for a request whose <c>Id</c> does not match the route's <c>Id</c>.
    /// </summary>
    public static ProblemDetails ForRouteParamMismatch(HttpContext context)
    {
        return ForRouteParamMismatch("Id", "Id", context);
    }

    /// <summary>
    /// A 400 body for a request whose <paramref name="requestPropertyName"/> does not match the route's
    /// <paramref name="routeParamName"/>.
    /// </summary>
    public static ProblemDetails ForRouteParamMismatch(string routeParamName, string requestPropertyName, HttpContext context)
    {
        string capitalizedRouteParamName = char.ToUpper(routeParamName[0]) + routeParamName.Substring(1);
        return ForBadRequest($"The route {capitalizedRouteParamName} and request {requestPropertyName} do not match.", context);
    }

}
