using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mistgate.Server.Http.Misc;

/// <summary>
/// Event server (EventServerURL / FrontBannerURL / HotAndNewURL). Empty lists until events are authored.
/// </summary>
public sealed class EventEndpoints : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.Map("/event/banner/front/list/{store}", () => Api.Ok(new BannerListResponse(Api.Success, [])));
        app.Map("/event/event/list", () => Api.Ok(new EventListResponse(Api.Success, [])));
        app.Map("/event/list", () => Api.Ok(new EventListResponse(Api.Success, [])));
        app.Map("/event/hotandnew/list", () => Api.Ok(new HotAndNewListResponse(Api.Success, [])));
    }

    public sealed record Banner(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("url")] string Url,
        [property: JsonPropertyName("link")] string Link);

    public sealed record BannerListResponse(string Code, IReadOnlyList<Banner> FrontBannerList);

    public sealed record GameEvent(
        int EventId,
        string StartTime,
        string CloseTime,
        string UiButtonText,
        string UiInPresetUrl,
        string WebEventUrl);

    public sealed record EventListResponse(string Code, IReadOnlyList<GameEvent> EventList);

    public sealed record HotAndNewListResponse(string Code, IReadOnlyList<JsonElement> HotAndNewList);
}
