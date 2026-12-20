using Mistgate.Updater.Policy.Enums;

namespace Mistgate.Updater.Policy.Models;

/// <summary>The decision, whether the tables must be replaced, and why (logged as is).</summary>
public sealed record UpdatePlan(UpdateDecision Decision, bool Tables, string Reason);
