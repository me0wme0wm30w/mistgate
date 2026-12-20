using System.Text.Json;
using System.Text.Json.Serialization;
using Mistgate.Config;

namespace Mistgate.Server.Http.Bootstrap;

/// <summary>
/// POST /version/check (the service URL of the bootstrap document). Mirrors the live response: flat under Data,
/// Code "200", region maps as JSON-encoded strings. IsWhiteList MUST be false: when true the client reads URLs from a
/// Data.ServerGroup object instead and, finding none, never starts patching ("patch error (2)").
/// </summary>
public sealed class VersionCheckEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/version/check", (ServerConfig cfg) => Api.Ok(Build(cfg)));
        app.MapGet("/debug/version-check", (ServerConfig cfg) => Api.Ok(Build(cfg)));
    }

    public static VersionCheckResponse Build(ServerConfig config)
    {
        var httpBase = config.HttpBase;
        var front = config.FrontAddress;

        var data = new VersionCheckData
        {
            FrontServerURL = front,
            FrontServerList = RegionMap(config.Regions, front),
            PaymentServerURL = $"{httpBase}/payment/",
            EventServerURL = $"{httpBase}/event/",
            AuthServerURL = $"{httpBase}/auth/",
            MaintenanceURL = $"{httpBase}/maintenance/index.html",
            ServiceURL = $"{httpBase}/web/terms",
            PrivacyURL = $"{httpBase}/web/privacy",
            OperationURL = $"{httpBase}/web/operation",
            SubscriptionURL = $"{httpBase}/web/subscription",
            CommunityURL = $"{httpBase}/web/community",
            CustomerURL = $"{httpBase}/web/customer",
            CSURL = $"{httpBase}/web/cs",
            ReportTyposURL = $"{httpBase}/web/typos",
            GameguideURL = $"{httpBase}/web/guide",
            HelpURL = $"{httpBase}/web/help",
            CouponURL = $"{httpBase}/coupon/check",
            OneStoreLogOutURL = $"{httpBase}/onestore/logout",
            PolicyURL = $"{httpBase}/web/policy/",
            CaliforniaPrivacyPolicyURL = $"{httpBase}/web/california",
            HotAndNewURL = $"{httpBase}/event/hotandnew/list",
            FrontBannerURL = $"{httpBase}/event/banner/front/list/12",
            ProfileURL = $"{httpBase}/image/upload/profile",
            ImgUploadURL = $"{httpBase}/imageupload",
            IOSConsumeURL = $"{httpBase}/payment/iosConsume",
            HumanAuthURL = $"{httpBase}/web/captcha/auth",
            PatchRootUrl = config.PatchRootUrl,
            PatchSubPath = config.PatchSubPath,
            ManageURL = $"{httpBase}/manage",
            WemixWebAuthURL = $"{httpBase}/wemix/webauth",
            WemixOAuthURL = $"{httpBase}/wemix/oauth",
            WemixRedirectURL = $"{httpBase}/wemix/oauth",
            SteamAuthURL = httpBase,
            IsGuestLoginAllowed = config.GuestLoginAllowed,
            MaintenanceList = RegionMap(config.StatusRegions, false),
            IsGameJoinList = RegionMap(config.StatusRegions, true),
        };

        return new VersionCheckResponse(Api.Success, "Success", data);
    }

    /// <summary>A JSON-encoded {region: value} map (live sends these maps as strings).</summary>
    private static string RegionMap<T>(IEnumerable<string> regions, T value)
    {
        var map = regions.Distinct().ToDictionary(region => region, _ => value);

        return JsonSerializer.Serialize(map, Api.Json);
    }

    public sealed record VersionCheckResponse(string Code, string Msg, VersionCheckData Data);

    public sealed record VersionCheckData
    {
        public string FrontServerURL { get; init; } = "";
        /// <summary>JSON text: {"ASIA1":"ip:port",...}</summary>
        public string FrontServerList { get; init; } = "{}";
        public string PaymentServerURL { get; init; } = "";
        public string EventServerURL { get; init; } = "";
        public string AuthServerURL { get; init; } = "";
        public string MaintenanceURL { get; init; } = "";
        public string ServiceURL { get; init; } = "";
        public string PrivacyURL { get; init; } = "";
        public string OperationURL { get; init; } = "";
        public string SubscriptionURL { get; init; } = "";
        public string CommunityURL { get; init; } = "";
        public string CustomerURL { get; init; } = "";
        public string CSURL { get; init; } = "";
        public string ReportTyposURL { get; init; } = "";
        public string GameguideURL { get; init; } = "";
        public string HelpURL { get; init; } = "";
        public string CouponURL { get; init; } = "";
        public string OneStoreLogOutURL { get; init; } = "";
        public string PolicyURL { get; init; } = "";
        public string CaliforniaPrivacyPolicyURL { get; init; } = "";
        public string HotAndNewURL { get; init; } = "";
        public string FrontBannerURL { get; init; } = "";
        public string ProfileURL { get; init; } = "";
        public string ImgUploadURL { get; init; } = "";
        public string IOSConsumeURL { get; init; } = "";
        public string HumanAuthURL { get; init; } = "";
        public string PatchRootUrl { get; init; } = "";
        public string PatchSubPath { get; init; } = "";
        public string ManageURL { get; init; } = "";
        public string StoreURL { get; init; } = "";
        public string WemixWebAuthURL { get; init; } = "";
        public string WemixOAuthURL { get; init; } = "";
        public string WemixRedirectURL { get; init; } = "";
        public string SteamAuthURL { get; init; } = "";
        public string AdUnitAndroid { get; init; } = "";
        public string AdUnitiOS { get; init; } = "";

        [JsonPropertyName("isGuestLoginAllowed")]
        public bool IsGuestLoginAllowed { get; init; }

        [JsonPropertyName("isLinkIdAllowed")]
        public bool IsLinkIdAllowed { get; init; }

        public bool IsLive { get; init; } = true;
        public bool IsGameJoin { get; init; } = true;

        // Misspelled on purpose: this is the live wire name.
        public bool IsMantenance { get; init; }

        public int UpdateStatus { get; init; }

        // Must stay false, see the class remarks.
        public bool IsWhiteList { get; init; }

        public string MaintenanceList { get; init; } = "{}";
        public string IsGameJoinList { get; init; } = "{}";
        public string CountryCode { get; init; } = "ZZ";
    }
}
