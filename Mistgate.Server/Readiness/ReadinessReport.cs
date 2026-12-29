namespace Mistgate.Server.Readiness;

/// <summary>Writes the startup checklist (<see cref="ReadinessCheck"/>) as one block: a headline, then each problem and its fix.</summary>
public static class ReadinessReport
{
    /// <summary>Ready = nothing keeps the server from starting or clients from connecting (notices allowed).</summary>
    public static bool IsReady(IReadOnlyList<ReadinessProblem> problems)
    {
        return problems.All(problem => problem.Level == ReadinessLevel.Notice);
    }

    public static bool CanStart(IReadOnlyList<ReadinessProblem> problems)
    {
        return problems.All(problem => problem.Level != ReadinessLevel.Fatal);
    }

    /// <summary>The checklist as text lines, most serious first.</summary>
    public static IReadOnlyList<string> Lines(IReadOnlyList<ReadinessProblem> problems)
    {
        var lines = new List<string> { Headline(problems) };

        foreach (var problem in problems.OrderBy(problem => problem.Level))
        {
            lines.Add($"  [{problem.Level.ToString().ToLowerInvariant()}] {problem.Problem}");
            lines.Add($"      fix: {problem.Fix}");
        }

        return lines;
    }

    /// <summary>Logs the checklist as one entry: a warning when the server is not ready, else information.</summary>
    public static void Log(IReadOnlyList<ReadinessProblem> problems, ILogger log)
    {
        var text = string.Join(Environment.NewLine, Lines(problems));

        if (IsReady(problems))
        {
            log.LogInformation("{Checklist}", text);
        }
        else
        {
            log.LogWarning("{Checklist}", text);
        }
    }

    private static string Headline(IReadOnlyList<ReadinessProblem> problems)
    {
        if (problems.Count == 0)
        {
            return "readiness: ready, nothing missing";
        }

        var state = IsReady(problems) ? "ready" : CanStart(problems) ? "NOT READY for clients" : "CANNOT START";

        return $"readiness: {state}, {problems.Count} item(s) to look at (docs/setup.md, \"Troubleshooting\")";
    }
}
