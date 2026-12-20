namespace Mistgate.Admin.Security;

/// <summary>Names shared by the admin cookie authentication.</summary>
public static class AdminAuthentication
{
    public const string Scheme = "MistgateAdmin";
    public const string CookieName = "mistgate_admin";
    public const string StampClaim = "mistgate:stamp";

    /// <summary>Header carrying the local stop token (POST /admin/api/maintenance/stop from deploy scripts).</summary>
    public const string StopTokenHeader = "X-Mistgate-Stop-Token";

    public const string PathBase = "/admin";
    public const string ApiBase = "/admin/api";
    public const string StopPath = "/admin/api/maintenance/stop";
    public const string LoginPolicy = "admin.login";

    /// <summary>The stop path's own attempt budget: failed sign-ins never hold up a stop.</summary>
    public const string StopPolicy = "admin.stop";
}
