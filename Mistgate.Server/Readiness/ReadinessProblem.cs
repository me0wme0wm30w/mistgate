namespace Mistgate.Server.Readiness;

/// <summary>One item of the startup checklist: what is wrong and a short hint how to fix it.</summary>
public sealed record ReadinessProblem(ReadinessLevel Level, string Problem, string Fix);
