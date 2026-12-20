namespace Mistgate.Game.PlayerKill;

/// <summary>A round safe area of a stage: centre (UE X, Y) and radius in cm.</summary>
public sealed record SafeArea(int StageId, float X, float Y, float Radius)
{
    public bool Covers(float x, float y)
    {
        var dx = x - X;
        var dy = y - Y;

        return dx * dx + dy * dy <= Radius * Radius;
    }
}
