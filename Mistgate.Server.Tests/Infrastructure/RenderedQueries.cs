using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>Finding the panel's buttons by their visible text in rendered components.</summary>
public static class RenderedQueries
{
    public static IElement Button<T>(this IRenderedComponent<T> rendered, string text)
        where T : IComponent =>
        Buttons(rendered, text).First();

    public static IReadOnlyList<IElement> Buttons<T>(this IRenderedComponent<T> rendered, string text)
        where T : IComponent =>
        rendered.FindAll("button").Where(button => button.TextContent.Trim().Contains(text, StringComparison.Ordinal)).ToList();

    public static IElement ButtonIn(this IElement container, string text) =>
        container.QuerySelectorAll("button").First(button => button.TextContent.Trim().Contains(text, StringComparison.Ordinal));
}
