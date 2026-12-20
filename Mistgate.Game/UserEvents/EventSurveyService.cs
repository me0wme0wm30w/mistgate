using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.UserEvents;

/// <summary>Event surveys (EVENT_SURVEY): survey list state and the per-step answer rewards.</summary>
public sealed class EventSurveyService(GameTables data, RewardService rewards, ContentProgressService progress)
{
    private const int RewardSlotCount = 3;

    public IEnumerable<int> SurveyEvents =>
        data.Table("EVENT_SURVEY").Rows.Select(row => row.Int("EventContentsId")).Distinct();

    public async Task<_event_survey_info> SurveyViewAsync(long characterId, int eventId)
    {
        var survey = await progress.FindAsync(characterId, ContentKinds.Survey, eventId);

        return new _event_survey_info
        {
            EventId = eventId,
            ComplateEventStep = (int)(survey?.Value ?? 0),
            LastUpdateTime = survey?.Time ?? 0,
        };
    }

    public async Task<(int Result, RewardBag Bag)> SurveyRewardAsync(long characterId, int eventId, IReadOnlyCollection<int> answers)
    {
        var bag = new RewardBag();

        var survey = await progress.GetAsync(characterId, ContentKinds.Survey, eventId);
        var step = (int)survey.Value + 1;
        var row = data.Table("EVENT_SURVEY").Rows
            .FirstOrDefault(candidate => candidate.Int("EventContentsId") == eventId && candidate.Int("SurveyStep") == step);

        if (row is null)
        {
            return ((int)PacketError.UserEventNotSurveyList, bag);
        }

        if (answers.Count == 0)
        {
            return ((int)PacketError.UserEventInvalidSurveyAnswer, bag);
        }

        for (var slot = 1; slot <= RewardSlotCount; slot++)
        {
            await rewards.GrantAsync(
                characterId,
                row.Long($"SurveyRewardId{slot}"),
                row.Long($"SurveyRewardCount{slot}"),
                bag,
                row.Int($"SurveyRewardType{slot}"));
        }

        survey.Value = step;
        survey.Time = UnixTime.Now;
        survey.Data = ContentProgressService.Join(answers);
        ContentProgressService.Touch(survey);
        await rewards.SaveAsync();

        return (0, bag);
    }
}
