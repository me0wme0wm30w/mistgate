namespace Mistgate.Admin.Outcomes;

/// <summary>Why an admin action did not happen (the API maps it to an HTTP status).</summary>
public enum AdminFailure
{
    None,

    /// <summary>The input is not acceptable (400).</summary>
    Invalid,

    /// <summary>The thing acted on does not exist (404).</summary>
    NotFound,

    /// <summary>The action clashes with the current state (409).</summary>
    Conflict,

    /// <summary>Wrong credentials or token (401).</summary>
    Unauthorized,

    /// <summary>Not allowed for this admin (403).</summary>
    Forbidden,
}
