// SPDX-License-Identifier: GPL-2.0-only
using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace AmericasLauncher.Services;

/// <summary>
/// Launcher language. The interface text is written in English in XAML and in code; this class
/// swaps it for the translation on screen: <see cref="T"/> translates one string, and <see cref="ApplyAll"/> walks every open
/// window and translates the text it finds (it keeps the English original, so switching back restores it). While a translation is
/// on, a timer repeats the walk so text that code sets later is translated too. Logs and release notes stay in English.
/// </summary>
public static partial class Localizer
{
    public const string English = "en";
    public const string Thai = "th";
    public const string Russian = "ru";
    public const string Ukrainian = "uk";
    public const string Romanian = "ro";
    public const string Spanish = "es";
    public const string Italian = "it";
    public const string French = "fr";
    public const string Turkish = "tr";
    public const string Polish = "pl";
    public const string Portuguese = "pt";
    public const string Persian = "fa";
    public const string Arabic = "ar";
    public const string SimplifiedChinese = "zh-Hans";
    public const string TraditionalChinese = "zh-Hant";
    public const string Catalan = "ca";
    public const string Galician = "gl";
    public const string German = "de";
    public const string Dutch = "nl";
    public const string SimplifiedChineseRegion = "zh-CN";

    /// <summary>True while a language other than English is on.</summary>
    public static bool Translating => Language != English;

    public static bool RightToLeft => Language is Persian or Arabic;

    /// <summary>The language tag of the window while a right-to-left language is on (shaping, line breaking and fonts).</summary>
    private static string RightToLeftTag => Language == Arabic ? "ar" : "fa-IR";

    public static string Language { get; private set; } = English;

    // ---------------------------------------------------------------- translation

    private static readonly Dictionary<string, string> Exact = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<(Regex Pattern, string Target, int Specificity)> Patterns = new();
    private static readonly ConcurrentDictionary<string, string> Cache = new();
    private static readonly Regex Placeholder = new(@"\{(n?)(\d)\}", RegexOptions.CultureInvariant);
    private static string _loadedFor = "";

    // The translation table of the selected language, read again when the language changes.
    private static void Load()
    {
        if (_loadedFor == Language) return;
        _loadedFor = Language;
        Exact.Clear();
        Patterns.Clear();
        Cache.Clear();
        var data = Language switch
        {
            Spanish => EsData,
            Thai => ThData,
            Ukrainian => UkData,
            Romanian => RoData,
            Italian => ItData,
            French => FrData,
            Turkish => TrData,
            Polish => PlData,
            Portuguese => PtData,
            Persian => FaData,
            Arabic => ArData,
            SimplifiedChinese => ZhData,
            TraditionalChinese => ZhHantData,
            Catalan => CaData,
            Galician => GlData,
            German => DeData,
            Dutch => NlData,
            _ => RuData
        };
        foreach (var raw in data.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            var at = line.IndexOf(" ||| ", StringComparison.Ordinal);
            if (at < 0) continue;
            Add(line[..at], line[(at + 5)..]);
        }
        // A shorter pattern such as "Installed: {0}" must not swallow a longer
        // message that also includes an update, a version, or a warning.
        if (Language is Persian or Arabic or Thai or Ukrainian or Romanian or TraditionalChinese or Catalan or Galician)
            Patterns.Sort((left, right) => right.Specificity.CompareTo(left.Specificity));
    }

    private static void Add(string english, string translation)
    {
        if (!Placeholder.IsMatch(english))
        {
            Exact[english] = translation;
            return;
        }
        var sb = new StringBuilder("^");
        var pos = 0;
        foreach (Match m in Placeholder.Matches(english))
        {
            sb.Append(Regex.Escape(english[pos..m.Index]));
            sb.Append(m.Groups[1].Length > 0 ? $"(?<g{m.Groups[2].Value}>\\d+)" : $"(?<g{m.Groups[2].Value}>.+?)");
            pos = m.Index + m.Length;
        }
        sb.Append(Regex.Escape(english[pos..])).Append('$');
        Patterns.Add((new Regex(sb.ToString(), RegexOptions.Singleline | RegexOptions.CultureInvariant), translation,
            Placeholder.Replace(english, "").Length));
    }

    /// <summary>The text in the current language (the text itself when it has no translation or the language is English).</summary>
    public static string T(string text)
    {
        if (!Translating || string.IsNullOrEmpty(text)) return text;
        Load();
        if (Cache.Count > 4000) Cache.Clear();
        return Cache.GetOrAdd(text, Translate);
    }

    private static string Translate(string s)
    {
        if (Exact.TryGetValue(s, out var exact)) return MatchCase(s, exact);

        // The same text with spaces around it.
        var trimmed = s.Trim();
        if (trimmed.Length > 0 && trimmed.Length != s.Length)
        {
            var inner = Translate(trimmed);
            if (inner != trimmed)
            {
                var start = s.Length - s.TrimStart().Length;
                return s[..start] + inner + s[(start + trimmed.Length)..];
            }
        }

        foreach (var (pattern, target, _) in Patterns)
        {
            var m = pattern.Match(s);
            if (!m.Success) continue;
            return Placeholder.Replace(target, p =>
            {
                var g = m.Groups["g" + p.Groups[2].Value];
                if (!g.Success) return p.Value;
                var value = Translate(g.Value);
                // Keep paths, version numbers and other inserted values in their own
                // bidirectional context when they appear in right-to-left sentences.
                return RightToLeft ? "\u2068" + value + "\u2069" : value;
            });
        }

        // A text of several lines: each line on its own.
        if (s.Contains('\n'))
        {
            var lines = s.Split('\n');
            var changed = false;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var cr = line.EndsWith('\r');
                var core = cr ? line[..^1] : line;
                if (core.Length == 0) continue;
                var t = Translate(core);
                if (t == core) continue;
                lines[i] = cr ? t + "\r" : t;
                changed = true;
            }
            if (changed) return string.Join("\n", lines);
        }
        return s;
    }

    // Text that was all capitals in English (a label shown in capitals) stays in capitals.
    private static string MatchCase(string source, string translation)
    {
        var hasLetter = false;
        foreach (var c in source)
        {
            if (char.IsLower(c)) return translation;
            if (char.IsUpper(c)) hasLetter = true;
        }
        return hasLetter ? translation.ToUpperInvariant() : translation;
    }

    // ---------------------------------------------------------------- the screen

    private sealed class Slot { public string? Original; public string? Shown; }
    private sealed class Entry { public readonly Slot[] Slots = { new(), new(), new(), new(), new() }; }

    private static readonly ConditionalWeakTable<object, Entry> Entries = new();
    private static DispatcherTimer? _timer;

    /// <summary>Sets the language and updates every open window. Translations use a timer for text set later.</summary>
    public static void SetLanguage(string language)
    {
        Language = language switch
        {
            Russian => Russian,
            Ukrainian or "uk-UA" => Ukrainian,
            Romanian or "ro-RO" => Romanian,
            Spanish => Spanish,
            Thai => Thai,
            Italian => Italian,
            French => French,
            Turkish => Turkish,
            Polish => Polish,
            Portuguese => Portuguese,
            Persian => Persian,
            Arabic => Arabic,
            SimplifiedChinese or SimplifiedChineseRegion => SimplifiedChinese,
            TraditionalChinese or "zh-TW" or "zh-HK" or "zh-MO" => TraditionalChinese,
            Catalan => Catalan,
            Galician => Galician,
            German => German,
            Dutch => Dutch,
            _ => English
        };
        Cache.Clear();
        ApplyAll();
        if (Translating)
        {
            _timer ??= new DispatcherTimer(DispatcherPriority.Background, Application.Current.Dispatcher) { Interval = TimeSpan.FromMilliseconds(300) };
            _timer.Tick -= OnTick;
            _timer.Tick += OnTick;
            _timer.Start();
            if (!_activationHooked)
            {
                Application.Current.Activated += OnActivated;
                _activationHooked = true;
            }
        }
        else
        {
            _timer?.Stop();
        }
    }

    /// <summary>One pass in this many while no launcher window is in front (about 2 s at 300 ms).</summary>
    private const int IdleEvery = 7;
    private static int _idleTicks;
    private static bool _activationHooked;

    // A pass walks the logical and visual trees of every open window. One every 300 ms cost 10-14 % of a CPU core
    // with the launcher idle and Spanish on (measured on v2.5.1 and v2.5.2), also while a game runs in front of it.
    // With no launcher window in front, one pass in IdleEvery is enough. A minimized or hidden launcher shows no
    // text, so it is skipped. Activating a window translates it at once (OnActivated).
    private static void OnTick(object? sender, EventArgs e)
    {
        if (!AnyWindowShown(out var active)) return;
        if (!active && ++_idleTicks % IdleEvery != 0) return;
        ApplyAll();
    }

    private static void OnActivated(object? sender, EventArgs e)
    {
        if (Translating) ApplyAll();
    }

    /// <summary>Whether any launcher window is on screen (visible, not minimized); <paramref name="active"/> if one is in front.</summary>
    private static bool AnyWindowShown(out bool active)
    {
        active = false;
        if (Application.Current == null) return false;
        var shown = false;
        foreach (Window window in Application.Current.Windows)
        {
            if (!window.IsVisible || window.WindowState == WindowState.Minimized) continue;
            shown = true;
            if (window.IsActive)
            {
                active = true;
                break;
            }
        }
        return shown;
    }

    public static void ApplyAll()
    {
        if (Application.Current == null) return;
        foreach (Window window in Application.Current.Windows)
            Apply(window);
    }

    /// <summary>Translates (or, in English, restores) the text under <paramref name="root"/>.</summary>
    public static void Apply(DependencyObject root)
    {
        if (root is Window window)
        {
            var direction = RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            if (window.FlowDirection != direction) window.SetCurrentValue(FrameworkElement.FlowDirectionProperty, direction);
            if (RightToLeft)
                window.SetCurrentValue(FrameworkElement.LanguageProperty, System.Windows.Markup.XmlLanguage.GetLanguage(RightToLeftTag));
            else if (window.Language.IetfLanguageTag is "fa-IR" or "ar")
                window.ClearValue(FrameworkElement.LanguageProperty);
            // Arabic keeps Western digits: otherwise dates, versions and sizes mix two kinds of digits.
            if (Language == Arabic)
                window.SetCurrentValue(NumberSubstitution.SubstitutionProperty, NumberSubstitutionMethod.European);
            else if (NumberSubstitution.GetSubstitution(window) == NumberSubstitutionMethod.European)
                window.ClearValue(NumberSubstitution.SubstitutionProperty);
        }
        try { Walk(root, new HashSet<DependencyObject>()); }
        catch { /* the interface must never break over a translation */ }
    }

    private static void Walk(DependencyObject d, HashSet<DependencyObject> seen)
    {
        if (!seen.Add(d)) return;
        // These are third-party output and the original release notes, not launcher UI.
        if (d is AmericasLauncher.Controls.AnsiLogBox or AmericasLauncher.Controls.PathChip || d is FrameworkElement { Name: "ReleaseNotesPanel" }) return;
        // Script prompts can match UI labels such as "Install". Leave the runner's instructions intact.
        if (d is TextBlock { Tag: "ConsolePrompt" }) return;
        // Product names that a lower-case entry would otherwise respell (matching ignores case).
        if (d is TextBlock { Tag: "ProperName" }) return;
        // One control that can't be translated must not stop the walk: the controls after it would keep the old language.
        try { Handle(d); }
        catch { /* the interface must never break over a translation */ }
        // The children are copied first: setting a Run's text changes the inline collection being enumerated, which
        // threw and ended the walk there. Switching back to English runs one pass only, so later pages kept the old language.
        foreach (var child in LogicalTreeHelper.GetChildren(d).Cast<object>().ToArray())
            if (child is DependencyObject c) Walk(c, seen);
        if (d is Visual or System.Windows.Media.Media3D.Visual3D)
        {
            var n = VisualTreeHelper.GetChildrenCount(d);
            for (var i = 0; i < n; i++) Walk(VisualTreeHelper.GetChild(d, i), seen);
        }
    }

    private static void Handle(DependencyObject d)
    {
        // Text set by code or binding is set with SetCurrentValue, so a binding stays in place.
        if (d is TextBlock tb && (tb.ReadLocalValue(TextBlock.TextProperty) != DependencyProperty.UnsetValue || FromTemplate(tb) || Language == Thai || Entries.TryGetValue(tb, out _)))
        {
            var t = Next(tb, 0, tb.Text);
            if (t != null) tb.SetCurrentValue(TextBlock.TextProperty, t);
        }
        else if (d is Run run)
        {
            var t = Next(run, 0, run.Text);
            if (t != null) run.SetCurrentValue(Run.TextProperty, t);
        }

        // Drop-down entries are translated too. The closed box keeps a copy of the selected entry, so it is
        // refreshed after a change; otherwise it would keep showing the item's old English text.
        if (d is ComboBox combo)
        {
            var changed = false;
            foreach (var item in combo.Items)
            {
                if (item is not ComboBoxItem ci || ci.Content is not string itemText) continue;
                var itemTranslation = Next(ci, 1, itemText);
                if (itemTranslation == null) continue;
                ci.SetCurrentValue(ContentControl.ContentProperty, itemTranslation);
                changed = true;
            }
            if (changed) RefreshSelectionBox(combo);
        }
        else if (d is ContentControl cc && cc.Content is string content)
        {
            var t = Next(cc, 1, content);
            if (t != null) cc.SetCurrentValue(ContentControl.ContentProperty, t);
        }
        if (d is HeaderedContentControl hc && hc.Header is string header)
        {
            var t = Next(hc, 3, header);
            if (t != null) hc.SetCurrentValue(HeaderedContentControl.HeaderProperty, t);
        }
        if (d is Window w && !string.IsNullOrEmpty(w.Title))
        {
            var t = Next(w, 4, w.Title);
            if (t != null) w.SetCurrentValue(Window.TitleProperty, t);
        }
        if (d is FrameworkElement fe && fe.ToolTip is string tip)
        {
            var t = Next(fe, 2, tip);
            if (t != null) fe.SetCurrentValue(FrameworkElement.ToolTipProperty, t);
        }
    }

    /// <summary>
    /// Text written in a DataTemplate or ControlTemplate, such as the labels and bound values of the Port Status cards.
    /// WPF stores it on the template, not on the TextBlock, so ReadLocalValue reports it as unset.
    /// </summary>
    private static bool FromTemplate(TextBlock tb) =>
        DependencyPropertyHelper.GetValueSource(tb, TextBlock.TextProperty).BaseValueSource
            is BaseValueSource.ParentTemplate or BaseValueSource.ParentTemplateTrigger;

    private static readonly MethodInfo? UpdateSelectionBoxItem =
        typeof(ComboBox).GetMethod("UpdateSelectionBoxItem", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>Makes the closed box show the translated copy of the selected entry.</summary>
    private static void RefreshSelectionBox(ComboBox combo)
    {
        try
        {
            if (UpdateSelectionBoxItem != null) UpdateSelectionBoxItem.Invoke(combo, null);
            else combo.Items.Refresh();
        }
        catch { /* the interface must never break over a translation */ }
    }

    private static Dictionary<string, string>? _toEnglish;

    // Every translated text of the translation tables, mapped to its English original (exact entries only).
    private static string ToEnglish(string text)
    {
        if (_toEnglish == null)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var data in new[] { RuData, UkData, RoData, EsData, FrData, TrData, PlData, PtData, ZhData, ItData, FaData, ArData, ThData, ZhHantData, CaData, GlData, DeData, NlData })
                foreach (var raw in data.Split('\n'))
                {
                    var line = raw.TrimEnd('\r');
                    if (line.Length == 0 || line[0] == '#') continue;
                    var at = line.IndexOf(" ||| ", StringComparison.Ordinal);
                    if (at < 0) continue;
                    var english = line[..at].Trim();
                    var translated = line[(at + 5)..].Trim();
                    if (english.Length == 0 || translated.Length == 0 || Placeholder.IsMatch(english)) continue;
                    map.TryAdd(translated, english);
                }
            _toEnglish = map;
        }
        var core = text.Trim();
        if (core.Length == 0 || !_toEnglish.TryGetValue(core, out var original)) return text;
        var lead = text.Length - text.TrimStart().Length;
        var trail = text.Length - text.TrimEnd().Length;
        return text[..lead] + original + text[(text.Length - trail)..];
    }

    /// <summary>
    /// The text to show for one property, or null when it already shows it. A property is remembered by its English original;
    /// text that code changed since the last pass is a new original.
    /// </summary>
    private static string? Next(object owner, int slot, string? current)
    {
        if (string.IsNullOrEmpty(current)) return null;
        // Back in English: any text still in another language's translation goes back to its English original.
        // This does not depend on what was remembered for the control, so nothing is left in the old language.
        if (!Translating)
        {
            // The remembered English original also restores text with placeholders, which the exact map cannot reverse.
            if (Entries.TryGetValue(owner, out var back) && back.Slots[slot].Original is { } original)
                return original == current ? null : original;
            var english = ToEnglish(current);
            // A word that is the same in English and its translation (Gamma) is not a change: keep a label's own letter case.
            return string.Equals(english, current, StringComparison.OrdinalIgnoreCase) ? null : english;
        }
        if (!Entries.TryGetValue(owner, out var entry))
        {
            if (!Translating) return null;
            if (T(current) == current) return null;
            entry = Entries.GetOrCreateValue(owner);
        }
        var s = entry.Slots[slot];
        if (s.Shown == null || current != s.Shown) s.Original = current;
        var target = Translating ? T(s.Original!) : s.Original!;
        s.Shown = target;
        return target == current ? null : target;
    }
}

/// <summary>A message box in the launcher's theme, with the text and title in the launcher language.</summary>
public static class LocBox
{
    public static MessageBoxResult Show(string text, string caption, MessageBoxButton button, MessageBoxImage icon) =>
        Localizer.RightToLeft
            ? PersianMessageBox.Show(null, Localizer.T(text), Localizer.T(caption), button, icon)
            : ThemedMessageBox.Show(null, Localizer.T(text), Localizer.T(caption), button, icon);

    public static MessageBoxResult Show(Window owner, string text, string caption, MessageBoxButton button, MessageBoxImage icon) =>
        Localizer.RightToLeft
            ? PersianMessageBox.Show(owner, Localizer.T(text), Localizer.T(caption), button, icon)
            : ThemedMessageBox.Show(owner, Localizer.T(text), Localizer.T(caption), button, icon);
}
