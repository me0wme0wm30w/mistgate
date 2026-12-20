namespace Mistgate.Game.Items.Transcendence;

/// <summary>
/// One item a great failure may leave behind (ITEM_TRANSCENDENCE_DEFINE TranceFailItemIDn): granted with probability
/// <see cref="Rate"/> / 100000, <see cref="Min"/> to <see cref="Max"/> of them.
/// </summary>
public sealed record TranscendenceFailReward(int ItemId, int Rate, int Min, int Max);
