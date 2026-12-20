namespace Mistgate.Game.Bosses;

/// <summary>
/// How a boss appearance is announced (EVENT_TIMELINE AlarmMessage = 1): <see cref="Range"/> 1 = the boss's world,
/// 2 = every world; title / message string ids (AlarmWidget_Message1 / 2) and, with AlarmWidget set, an extra widget
/// line (AlarmWidget_Message3; 0 = none).
/// </summary>
public sealed record BossAlarm(int Range, int TitleStringId, int MessageStringId, int WidgetStringId)
{
    public const int WorldRange = 1;
    public const int EveryWorldRange = 2;
}
