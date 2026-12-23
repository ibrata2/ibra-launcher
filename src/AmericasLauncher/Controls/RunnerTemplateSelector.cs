// SPDX-License-Identifier: GPL-2.0-only
using System.Windows;
using System.Windows.Controls;

namespace AmericasLauncher.Controls;

/// <summary>Picks the runner card for a runner and the dashed "Add Custom Runner" card for the list's last entry.</summary>
public sealed class RunnerTemplateSelector : DataTemplateSelector
{
    // The final button is a list item, but never a selectable runner.
    public static object AddItem { get; } = new();
    public DataTemplate? RunnerTemplate { get; set; }
    public DataTemplate? AddTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object? item, DependencyObject container) =>
        ReferenceEquals(item, AddItem) ? AddTemplate : RunnerTemplate;
}
