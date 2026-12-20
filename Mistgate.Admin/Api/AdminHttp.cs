using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Security;

namespace Mistgate.Admin.Api;

/// <summary>Shared answers of the admin API: an outcome as 200 + value or a problem document with its status.</summary>
public static class AdminHttp
{
    public static IResult From<T>(AdminOutcome<T> outcome)
    {
        if (outcome.Succeeded)
        {
            return Results.Ok(outcome.Value);
        }

        var status = outcome.Failure switch
        {
            AdminFailure.NotFound => StatusCodes.Status404NotFound,
            AdminFailure.Conflict => StatusCodes.Status409Conflict,
            AdminFailure.Unauthorized => StatusCodes.Status401Unauthorized,
            AdminFailure.Forbidden => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest,
        };

        return Results.Problem(detail: outcome.Error, statusCode: status);
    }

    public static IResult NotFound(string what) => Results.Problem(detail: what, statusCode: StatusCodes.Status404NotFound);

    public static string Actor(ClaimsPrincipal user) => AdminPrincipal.ActorOf(user);
}
