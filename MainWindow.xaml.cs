using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Highlighting;
using ICSharpCode.AvalonEdit.Highlighting.Xshd;
using Markdig;
using Microsoft.Win32;
using OmegaWild.Completion;
using OmegaWild.Models;

namespace OmegaWild;

public partial class MainWindow : Window
{
    private readonly MarkdownPipeline _pipeline;
    private readonly DispatcherTimer _renderTimer;
    private readonly UserThemeSettings _settings;

    private CompletionWindow? _completionWindow;
    private DarkThemePreset _activePreset;
    private bool _webViewReady;
    private bool _isDirty;
    private string? _currentFilePath;

    private static readonly HashSet<string> VoidHtmlTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "img", "br", "hr", "input", "meta", "link", "source", "area", "col", "embed", "param", "track", "wbr"
    };

    private static readonly Regex OpenTagRegex = new(
        @"<([a-zA-Z][a-zA-Z0-9]*)(?:\s+[^<>]*)?>$",
        RegexOptions.Compiled);

    private static readonly Dictionary<string, string> AutoPairChars = new()
    {
        ["("] = ")",
        ["\""] = "\"",
        ["{"] = "}"
    };

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public MainWindow()
    {
        InitializeComponent();

        _settings = UserThemeSettings.Load();
        _activePreset = UserThemeSettings.GetPreset(_settings.DarkPresetId);

        _pipeline = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .Build();

        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        _renderTimer.Tick += async (_, _) =>
        {
            _renderTimer.Stop();
            await RenderPreviewAsync();
        };

        ConfigureEditor();
        Loaded += MainWindow_Loaded;
    }

    private void ConfigureEditor()
    {
        LoadMarkdownSyntaxHighlighting();

        MarkdownEditor.Options.HighlightCurrentLine = true;
        MarkdownEditor.Options.ConvertTabsToSpaces = true;
        MarkdownEditor.Options.IndentationSize = 2;
        MarkdownEditor.Options.EnableHyperlinks = false;

        MarkdownEditor.TextArea.TextEntered += TextArea_TextEntered;
        MarkdownEditor.TextArea.Caret.PositionChanged += Caret_PositionChanged;
        MarkdownEditor.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(MarkdownEditor_ScrollChanged));
    }

    private void LoadMarkdownSyntaxHighlighting()
    {
        try
        {
            using Stream? stream = Assembly.GetExecutingAssembly()
                .GetManifestResourceStream("OmegaWild.Syntax.MarkdownDark.xshd");
            if (stream is null) return;

            using var reader = new XmlTextReader(stream);
            MarkdownEditor.SyntaxHighlighting = HighlightingLoader.Load(reader, HighlightingManager.Instance);
        }
        catch
        {
            // Keep plain editor highlighting if resource fails to load
        }
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        EnableDarkTitleBar();

        ScrollSyncCheck.IsChecked = _settings.ScrollSyncEnabled;
        RtlPreviewCheck.IsChecked = _settings.RtlPreviewEnabled;

        ApplyTheme(_activePreset, _settings.AccentHex, saveSettings: false);

        MarkdownEditor.Text = GetStarterTemplate();
        _isDirty = false;
        UpdateWindowTitle();

        try
        {
            var bgColor = (Color)ColorConverter.ConvertFromString(_activePreset.BackgroundHex);
            PreviewWebView.DefaultBackgroundColor = System.Drawing.Color.FromArgb(bgColor.A, bgColor.R, bgColor.G, bgColor.B);

            await PreviewWebView.EnsureCoreWebView2Async();

            PreviewWebView.CoreWebView2.NavigationStarting += (_, args) =>
            {
                if (args.Uri.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                    args.Uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    args.Cancel = true;
                    Process.Start(new ProcessStartInfo(args.Uri) { UseShellExecute = true });
                }
            };

            PreviewWebView.NavigationCompleted += async (_, _) =>
            {
                _webViewReady = true;
                await SyncThemeToWebViewAsync();
                await RenderPreviewAsync();
            };

            PreviewWebView.NavigateToString(BuildGitHubHtmlShell());
        }
        catch (Exception ex)
        {
            StatusText.Text = $"WebView2 initialization failed: {ex.Message}";
        }
    }

    private void EnableDarkTitleBar()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int darkMode = 1;
            DwmSetWindowAttribute(hwnd, 20, ref darkMode, sizeof(int));
        }
        catch
        {
            // Older Windows builds ignore this attribute safely
        }
    }

    // =========================================================================
    //  Tag Auto-Completion & VS Code-Style IntelliSense
    // =========================================================================
    private void TextArea_TextEntered(object sender, TextCompositionEventArgs e)
    {
        if (e.Text == ">")
        {
            _completionWindow?.Close();
            TryAutoCloseHtmlTag();
            return;
        }

        if (e.Text == "<")
        {
            ShowCompletion(ReadmeCompletionData.GetHtmlSuggestions(), startOffsetBack: 1);
            return;
        }

        if (e.Text == "[")
        {
            ShowCompletion(ReadmeCompletionData.GetBracketSuggestions(), startOffsetBack: 1);
            return;
        }

        if (e.Text == "!")
        {
            ShowCompletion(ReadmeCompletionData.GetBangSuggestions(), startOffsetBack: 1);
            return;
        }

        if (e.Text == "#" && IsAtLineStart())
        {
            ShowCompletion(ReadmeCompletionData.GetHeadingSuggestions(), startOffsetBack: 1);
            return;
        }

        if (e.Text == "`" && IsTripleBacktick())
        {
            ShowCompletion(ReadmeCompletionData.GetCodeBlockSuggestions(), startOffsetBack: 3);
            return;
        }

        if (AutoPairChars.TryGetValue(e.Text, out string? closingChar))
        {
            int offset = MarkdownEditor.CaretOffset;
            MarkdownEditor.Document.Insert(offset, closingChar);
            MarkdownEditor.CaretOffset = offset;
        }
    }

    private bool IsAtLineStart()
    {
        int offset = MarkdownEditor.CaretOffset;
        var line = MarkdownEditor.Document.GetLineByOffset(offset);
        string prefix = MarkdownEditor.Document.GetText(line.Offset, offset - line.Offset);
        return prefix == "#";
    }

    private bool IsTripleBacktick()
    {
        int offset = MarkdownEditor.CaretOffset;
        return offset >= 3 && MarkdownEditor.Document.GetText(offset - 3, 3) == "```";
    }

    private void TryAutoCloseHtmlTag()
    {
        int caret = MarkdownEditor.CaretOffset;
        var line = MarkdownEditor.Document.GetLineByOffset(caret);
        string textBeforeCaret = MarkdownEditor.Document.GetText(line.Offset, caret - line.Offset);

        if (textBeforeCaret.EndsWith("/>", StringComparison.Ordinal))
            return;

        var match = OpenTagRegex.Match(textBeforeCaret);
        if (!match.Success)
            return;

        string tagName = match.Groups[1].Value;
        if (VoidHtmlTags.Contains(tagName))
            return;

        string closingTag = $"</{tagName}>";
        MarkdownEditor.Document.Insert(caret, closingTag);
        MarkdownEditor.CaretOffset = caret;
    }

    private void ShowCompletion(IEnumerable<ReadmeCompletionData> items, int startOffsetBack = 0)
    {
        _completionWindow?.Close();
        _completionWindow = new CompletionWindow(MarkdownEditor.TextArea)
        {
            Width = 310,
            MaxHeight = 250,
            Background = (Brush)Resources["SurfaceBrush"],
            BorderBrush = (Brush)Resources["AccentBrush"],
            BorderThickness = new Thickness(1)
        };

        if (startOffsetBack > 0)
        {
            _completionWindow.StartOffset = Math.Max(0, MarkdownEditor.CaretOffset - startOffsetBack);
        }

        var listBox = _completionWindow.CompletionList.ListBox;
        listBox.Background = (Brush)Resources["SurfaceBrush"];
        listBox.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E6EDF3"));
        listBox.BorderThickness = new Thickness(0);
        listBox.Padding = new Thickness(2);

        var data = _completionWindow.CompletionList.CompletionData;
        foreach (var item in items)
            data.Add(item);

        _completionWindow.Closed += (_, _) => _completionWindow = null;
        _completionWindow.Show();
    }

    // =========================================================================
    //  Live Preview & Synchronized Scrolling
    // =========================================================================
    private void MarkdownEditor_TextChanged(object sender, EventArgs e)
    {
        _isDirty = true;
        UpdateWindowTitle();
        UpdateStats();

        _renderTimer.Stop();
        _renderTimer.Start();
    }

    private void Caret_PositionChanged(object? sender, EventArgs e)
    {
        var loc = MarkdownEditor.TextArea.Caret.Location;
        CaretText.Text = $"Ln {loc.Line}, Col {loc.Column}";
    }

    private void UpdateStats()
    {
        string text = MarkdownEditor.Text;
        int wordCount = string.IsNullOrWhiteSpace(text)
            ? 0
            : Regex.Matches(text, @"\S+").Count;
        StatsText.Text = $"Lines: {MarkdownEditor.LineCount} | Words: {wordCount} | Chars: {text.Length}";
    }

    private async void MarkdownEditor_ScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (!_webViewReady || ScrollSyncCheck.IsChecked != true || e.ExtentHeight <= e.ViewportHeight)
            return;

        double maxScroll = e.ExtentHeight - e.ViewportHeight;
        if (maxScroll <= 0) return;

        double ratio = Math.Clamp(e.VerticalOffset / maxScroll, 0.0, 1.0);
        try
        {
            await PreviewWebView.ExecuteScriptAsync($"syncScroll({ratio.ToString(System.Globalization.CultureInfo.InvariantCulture)});");
        }
        catch
        {
            // Ignore transient script calls during shutdown
        }
    }

    private async Task RenderPreviewAsync()
    {
        if (!_webViewReady) return;

        string htmlBody = Markdown.ToHtml(MarkdownEditor.Text, _pipeline);
        string jsonHtml = JsonSerializer.Serialize(htmlBody);
        await PreviewWebView.ExecuteScriptAsync($"updateMarkdown({jsonHtml});");
    }

    // =========================================================================
    //  Dark Base Theme & Custom User Accent Management
    // =========================================================================
    private async void ApplyTheme(DarkThemePreset preset, string accentHex, bool saveSettings = true)
    {
        try
        {
            if (!accentHex.StartsWith('#'))
                accentHex = "#" + accentHex;

            var accentColor = (Color)ColorConverter.ConvertFromString(accentHex);
            var bgColor = (Color)ColorConverter.ConvertFromString(preset.BackgroundHex);
            var surfaceColor = (Color)ColorConverter.ConvertFromString(preset.SurfaceHex);
            var headerColor = (Color)ColorConverter.ConvertFromString(preset.HeaderHex);
            var borderColor = (Color)ColorConverter.ConvertFromString(preset.BorderHex);

            _activePreset = preset;
            _settings.DarkPresetId = preset.Id;
            _settings.AccentHex = accentHex.ToUpperInvariant();

            Resources["BgBrush"] = new SolidColorBrush(bgColor);
            Resources["SurfaceBrush"] = new SolidColorBrush(surfaceColor);
            Resources["HeaderBrush"] = new SolidColorBrush(headerColor);
            Resources["BorderBrushDark"] = new SolidColorBrush(borderColor);
            Resources["AccentBrush"] = new SolidColorBrush(accentColor);

            // Tint current line highlight and selection softly with the active accent color
            MarkdownEditor.TextArea.TextView.CurrentLineBackground = new SolidColorBrush(
                Color.FromArgb(24, accentColor.R, accentColor.G, accentColor.B));
            MarkdownEditor.TextArea.TextView.CurrentLineBorder = new Pen(
                new SolidColorBrush(Color.FromArgb(65, accentColor.R, accentColor.G, accentColor.B)), 1);
            MarkdownEditor.TextArea.SelectionBrush = new SolidColorBrush(
                Color.FromArgb(75, accentColor.R, accentColor.G, accentColor.B));
            MarkdownEditor.TextArea.SelectionForeground = null;

            CustomHexBox.Text = _settings.AccentHex;

            if (PreviewWebView.CoreWebView2 != null)
            {
                PreviewWebView.DefaultBackgroundColor = System.Drawing.Color.FromArgb(bgColor.A, bgColor.R, bgColor.G, bgColor.B);
            }

            if (saveSettings)
                _settings.Save();

            if (_webViewReady)
                await SyncThemeToWebViewAsync();
        }
        catch
        {
            StatusText.Text = "Invalid HEX color code — example: #58A6FF";
        }
    }

    private async Task SyncThemeToWebViewAsync()
    {
        if (!_webViewReady) return;

        bool isRtl = RtlPreviewCheck.IsChecked == true;
        string script = $"applyTheme(" +
                        $"{JsonSerializer.Serialize(_activePreset.BackgroundHex)}, " +
                        $"{JsonSerializer.Serialize(_activePreset.SurfaceHex)}, " +
                        $"{JsonSerializer.Serialize(_activePreset.BorderHex)}, " +
                        $"{JsonSerializer.Serialize(_settings.AccentHex)}, " +
                        $"{(isRtl ? "true" : "false")});";

        await PreviewWebView.ExecuteScriptAsync(script);
    }

    private void DarkPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string presetId })
        {
            var preset = UserThemeSettings.GetPreset(presetId);
            ApplyTheme(preset, _settings.AccentHex);
            StatusText.Text = $"Base theme changed to {preset.Name}.";
        }
    }

    private void AccentPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string hex })
        {
            ApplyTheme(_activePreset, hex);
            StatusText.Text = $"Accent color changed to {hex}.";
        }
    }

    private void CustomHexBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyTheme(_activePreset, CustomHexBox.Text.Trim());
        }
    }

    private async void PreviewOption_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;

        _settings.ScrollSyncEnabled = ScrollSyncCheck.IsChecked == true;
        _settings.RtlPreviewEnabled = RtlPreviewCheck.IsChecked == true;
        _settings.Save();

        await SyncThemeToWebViewAsync();
    }

    // =========================================================================
    //  Keyboard Shortcuts & Quick Insert Snippets
    // =========================================================================
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.Control)
            return;

        switch (e.Key)
        {
            case Key.Space:
                e.Handled = true;
                var allSuggestions = ReadmeCompletionData.GetHtmlSuggestions()
                    .Concat(ReadmeCompletionData.GetBracketSuggestions())
                    .Concat(ReadmeCompletionData.GetBangSuggestions())
                    .Concat(ReadmeCompletionData.GetCodeBlockSuggestions())
                    .Concat(ReadmeCompletionData.GetHeadingSuggestions());
                ShowCompletion(allSuggestions);
                break;

            case Key.S:
                e.Handled = true;
                SaveFile();
                break;

            case Key.O:
                e.Handled = true;
                OpenFile();
                break;

            case Key.N:
                e.Handled = true;
                NewFile();
                break;

            case Key.B:
                e.Handled = true;
                WrapSelection("**", "**");
                break;

            case Key.I:
                e.Handled = true;
                WrapSelection("*", "*");
                break;

            case Key.K:
                e.Handled = true;
                WrapSelection("[", "](https://github.com/)");
                break;
        }
    }

    private void WrapSelection(string prefix, string suffix)
    {
        string selected = MarkdownEditor.SelectedText;
        int start = MarkdownEditor.SelectionStart;

        if (string.IsNullOrEmpty(selected))
        {
            MarkdownEditor.Document.Insert(start, prefix + suffix);
            MarkdownEditor.CaretOffset = start + prefix.Length;
        }
        else
        {
            MarkdownEditor.Document.Replace(start, selected.Length, prefix + selected + suffix);
            MarkdownEditor.Select(start + prefix.Length, selected.Length);
        }
    }

    private void InsertSnippetAtCaret(string snippet)
    {
        int offset = MarkdownEditor.CaretOffset;
        MarkdownEditor.Document.Insert(offset, snippet);
        MarkdownEditor.CaretOffset = offset + snippet.Length;
        MarkdownEditor.Focus();
    }

    private void InsertBadge_Click(object sender, RoutedEventArgs e) =>
        InsertSnippetAtCaret("![Build](https://img.shields.io/badge/Status-Active-3FB950?style=for-the-badge)\n");

    private void InsertTable_Click(object sender, RoutedEventArgs e) =>
        InsertSnippetAtCaret("\n| Feature | Description | Status |\n| :--- | :--- | :---: |\n| High Performance | Built on .NET 11 | ✅ |\n");

    private void InsertDetails_Click(object sender, RoutedEventArgs e) =>
        InsertSnippetAtCaret("\n<details>\n  <summary>Click to view details</summary>\n\n  Collapsible section content...\n\n</details>\n");

    private void CopyMarkdown_Click(object sender, RoutedEventArgs e)
    {
        Clipboard.SetText(MarkdownEditor.Text);
        StatusText.Text = "Markdown copied to clipboard.";
    }

    // =========================================================================
    //  File Operations (New / Open / Save / Export HTML)
    // =========================================================================
    private void NewFile_Click(object sender, RoutedEventArgs e) => NewFile();
    private void OpenFile_Click(object sender, RoutedEventArgs e) => OpenFile();
    private void SaveFile_Click(object sender, RoutedEventArgs e) => SaveFile();

    private void NewFile()
    {
        if (!ConfirmDiscardIfDirty()) return;

        _currentFilePath = null;
        MarkdownEditor.Text = "# New Project\n\n";
        _isDirty = false;
        UpdateWindowTitle();
        StatusText.Text = "Created a new document.";
    }

    private void OpenFile()
    {
        if (!ConfirmDiscardIfDirty()) return;

        var dialog = new OpenFileDialog
        {
            Filter = "Markdown Files (*.md;*.markdown)|*.md;*.markdown|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            _currentFilePath = dialog.FileName;
            MarkdownEditor.Text = File.ReadAllText(_currentFilePath);
            _isDirty = false;
            UpdateWindowTitle();
            StatusText.Text = $"Opened: {_currentFilePath}";
        }
    }

    private bool SaveFile()
    {
        if (string.IsNullOrEmpty(_currentFilePath))
        {
            var dialog = new SaveFileDialog
            {
                Filter = "Markdown Files (*.md)|*.md|All Files (*.*)|*.*",
                FileName = "README.md"
            };
            if (dialog.ShowDialog() != true)
                return false;

            _currentFilePath = dialog.FileName;
        }

        File.WriteAllText(_currentFilePath, MarkdownEditor.Text);
        _isDirty = false;
        UpdateWindowTitle();
        StatusText.Text = $"Saved: {_currentFilePath}";
        return true;
    }

    private void ExportHtml_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "HTML Files (*.html)|*.html",
            FileName = "README.html"
        };

        if (dialog.ShowDialog() != true) return;

        string htmlBody = Markdown.ToHtml(MarkdownEditor.Text, _pipeline);
        string rtlClass = RtlPreviewCheck.IsChecked == true ? " class=\"rtl\"" : string.Empty;
        string fullHtml = BuildGitHubHtmlShell()
            .Replace("<body>", $"<body{rtlClass}>")
            .Replace("<article id=\"content\"></article>", $"<article id=\"content\">{htmlBody}</article>");

        File.WriteAllText(dialog.FileName, fullHtml);
        StatusText.Text = $"Exported HTML: {dialog.FileName}";
    }

    private bool ConfirmDiscardIfDirty()
    {
        if (!_isDirty) return true;

        var result = MessageBox.Show(
            "You have unsaved changes. Would you like to save before continuing?",
            "Omega Wild",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question);

        return result switch
        {
            MessageBoxResult.Yes => SaveFile(),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!ConfirmDiscardIfDirty())
            e.Cancel = true;
    }

    private void UpdateWindowTitle()
    {
        string fileName = string.IsNullOrEmpty(_currentFilePath)
            ? "Untitled README.md"
            : Path.GetFileName(_currentFilePath);
        string dirtyMark = _isDirty ? " ●" : string.Empty;
        Title = $"{fileName}{dirtyMark} — Omega Wild";
    }

    // =========================================================================
    //  Starter Template & GitHub Dark HTML Shell
    // =========================================================================
    private static string GetStarterTemplate() => """
        <div align="center">
          <h1>⚡ Omega Wild</h1>
          <p><b>Live GitHub README Markdown Studio built on .NET 11</b></p>
          <p>
            <img src="https://img.shields.io/badge/.NET-11.0-512BD4?style=for-the-badge&logo=dotnet" alt=".NET 11" />
            <img src="https://img.shields.io/badge/Markdown-Live_Studio-58A6FF?style=for-the-badge&logo=markdown" alt="Markdown" />
            <img src="https://img.shields.io/badge/Theme-Dark_Custom-3FB950?style=for-the-badge" alt="Dark Theme" />
          </p>
        </div>

        ---

        ## ✨ Key Features

        - [x] **Live Preview** styled to match GitHub Dark mode
        - [x] **Smart IntelliSense** triggered by `<`, `[`, `!`, `#`, triple backticks, or `Ctrl + Space`
        - [x] **Auto-Closing HTML Tags** immediately after typing `>`
        - [x] **Customizable Dark UI** (base dark themes + custom HEX accent color)

        > [!TIP]
        > Switch base themes (`GitHub`, `Obsidian`, `Dracula`, `Slate`) or pick a custom HEX accent color from the top toolbar.

        > [!NOTE]
        > Shortcuts: <kbd>Ctrl</kbd> + <kbd>Space</kbd> (Suggestions) | <kbd>Ctrl</kbd> + <kbd>B</kbd> (Bold) | <kbd>Ctrl</kbd> + <kbd>I</kbd> (Italic) | <kbd>Ctrl</kbd> + <kbd>S</kbd> (Save)

        ## 🚀 Quick Start

        ```powershell
        dotnet run
        ```

        <details>
          <summary>📌 Quick Feature Overview</summary>

        | Capability | Status |
        | :--- | :---: |
        | Dark Syntax Highlighting | ✅ |
        | Synchronized Scrolling | ✅ |
        | RTL Preview Toggle | ✅ |

        </details>
        """;

    private string BuildGitHubHtmlShell() => $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
            <meta charset="utf-8" />
            <meta name="viewport" content="width=device-width, initial-scale=1.0" />
            <style>
                :root {
                    --bg: {{_activePreset.BackgroundHex}};
                    --surface: {{_activePreset.SurfaceHex}};
                    --border: {{_activePreset.BorderHex}};
                    --accent: {{_settings.AccentHex}};
                    --text: #E6EDF3;
                    --muted: #8B949E;
                }
                * { box-sizing: border-box; }
                html, body {
                    margin: 0;
                    padding: 0;
                    background: var(--bg);
                    color: var(--text);
                    font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", "Vazirmatn", "Tahoma", Helvetica, Arial, sans-serif;
                    font-size: 15px;
                    line-height: 1.65;
                    transition: background-color 0.2s ease;
                }
                body.rtl {
                    direction: rtl;
                    text-align: right;
                }
                #content {
                    max-width: 980px;
                    margin: 0 auto;
                    padding: 28px 36px 64px 36px;
                    word-wrap: break-word;
                }
                a { color: var(--accent); text-decoration: none; }
                a:hover { text-decoration: underline; }
                h1, h2 {
                    border-bottom: 1px solid var(--border);
                    padding-bottom: 0.32em;
                    margin-top: 24px;
                    margin-bottom: 16px;
                    font-weight: 600;
                    color: #FFFFFF;
                }
                h3, h4, h5, h6 {
                    color: #FFFFFF;
                    margin-top: 20px;
                    margin-bottom: 12px;
                }
                hr {
                    border: 0;
                    height: 1px;
                    background: var(--border);
                    margin: 24px 0;
                }
                code {
                    background: rgba(110, 118, 129, 0.28);
                    padding: 0.18em 0.42em;
                    border-radius: 6px;
                    font-family: "Cascadia Code", Consolas, "Courier New", monospace;
                    font-size: 87%;
                    direction: ltr;
                    unicode-bidi: embed;
                }
                pre {
                    background: var(--surface);
                    border: 1px solid var(--border);
                    border-radius: 8px;
                    padding: 16px;
                    overflow-x: auto;
                    direction: ltr;
                    text-align: left;
                }
                pre code {
                    background: transparent;
                    padding: 0;
                    font-size: 13.5px;
                }
                blockquote {
                    margin: 16px 0;
                    padding: 8px 16px;
                    color: var(--muted);
                    border-left: 4px solid var(--accent);
                    background: rgba(255, 255, 255, 0.02);
                    border-radius: 0 6px 6px 0;
                }
                body.rtl blockquote {
                    border-left: none;
                    border-right: 4px solid var(--accent);
                    border-radius: 6px 0 0 6px;
                }
                /* GitHub Alerts */
                .gh-alert {
                    padding: 10px 16px;
                    margin: 16px 0;
                    border-radius: 6px;
                    border-left: 4px solid var(--alert-color);
                    background: rgba(255, 255, 255, 0.03);
                    color: var(--text);
                }
                body.rtl .gh-alert {
                    border-left: none;
                    border-right: 4px solid var(--alert-color);
                }
                .gh-alert-title {
                    font-weight: 700;
                    color: var(--alert-color);
                    margin-bottom: 6px;
                    font-size: 13.5px;
                }
                .gh-alert-note      { --alert-color: #58A6FF; }
                .gh-alert-tip       { --alert-color: #3FB950; }
                .gh-alert-important { --alert-color: #A371F7; }
                .gh-alert-warning   { --alert-color: #D29922; }
                .gh-alert-caution   { --alert-color: #F85149; }

                table {
                    border-collapse: collapse;
                    margin: 16px 0;
                    width: auto;
                    max-width: 100%;
                }
                th, td {
                    border: 1px solid var(--border);
                    padding: 8px 14px;
                }
                th {
                    background: var(--surface);
                    font-weight: 600;
                }
                tr:nth-child(2n) {
                    background: rgba(255, 255, 255, 0.02);
                }
                img {
                    max-width: 100%;
                    border-radius: 6px;
                }
                kbd {
                    display: inline-block;
                    padding: 2px 6px;
                    font-size: 12px;
                    font-family: "Cascadia Code", Consolas, monospace;
                    color: var(--text);
                    background: var(--surface);
                    border: 1px solid var(--border);
                    border-bottom-width: 2px;
                    border-radius: 5px;
                }
                details {
                    background: var(--surface);
                    border: 1px solid var(--border);
                    border-radius: 8px;
                    padding: 10px 16px;
                    margin: 14px 0;
                }
                summary {
                    cursor: pointer;
                    font-weight: 600;
                    color: var(--accent);
                }
                ul.contains-task-list {
                    list-style: none;
                    padding-left: 8px;
                }
                body.rtl ul.contains-task-list {
                    padding-left: 0;
                    padding-right: 8px;
                }
                input[type="checkbox"] {
                    accent-color: var(--accent);
                    transform: scale(1.1);
                    margin-inline-end: 6px;
                }
                ::-webkit-scrollbar { width: 8px; height: 8px; }
                ::-webkit-scrollbar-track { background: transparent; }
                ::-webkit-scrollbar-thumb { background: var(--border); border-radius: 4px; }
                ::-webkit-scrollbar-thumb:hover { background: var(--accent); }
            </style>
        </head>
        <body>
            <article id="content"></article>
            <script>
                const alertMeta = {
                    NOTE:      { cls: 'gh-alert-note',      label: 'ℹ️ Note' },
                    TIP:       { cls: 'gh-alert-tip',       label: '💡 Tip' },
                    IMPORTANT: { cls: 'gh-alert-important', label: '❗ Important' },
                    WARNING:   { cls: 'gh-alert-warning',   label: '⚠️ Warning' },
                    CAUTION:   { cls: 'gh-alert-caution',   label: '🛑 Caution' }
                };

                function transformGitHubAlerts(root) {
                    const quotes = root.querySelectorAll('blockquote');
                    quotes.forEach(bq => {
                        const firstP = bq.querySelector('p');
                        if (!firstP) return;
                        const match = firstP.innerHTML.match(/^\s*\[!(NOTE|TIP|IMPORTANT|WARNING|CAUTION)\]\s*(?:<br\s*\/?>|\n)?/i);
                        if (!match) return;

                        const type = match[1].toUpperCase();
                        const meta = alertMeta[type];
                        firstP.innerHTML = firstP.innerHTML.replace(match[0], '');

                        const box = document.createElement('div');
                        box.className = 'gh-alert ' + meta.cls;

                        const title = document.createElement('div');
                        title.className = 'gh-alert-title';
                        title.textContent = meta.label;
                        box.appendChild(title);

                        while (bq.firstChild) {
                            box.appendChild(bq.firstChild);
                        }
                        bq.replaceWith(box);
                    });
                }

                function updateMarkdown(html) {
                    const container = document.getElementById('content');
                    container.innerHTML = html;
                    transformGitHubAlerts(container);
                }

                function applyTheme(bg, surface, border, accent, isRtl) {
                    const r = document.documentElement.style;
                    r.setProperty('--bg', bg);
                    r.setProperty('--surface', surface);
                    r.setProperty('--border', border);
                    r.setProperty('--accent', accent);
                    document.body.classList.toggle('rtl', !!isRtl);
                }

                function syncScroll(ratio) {
                    const max = document.documentElement.scrollHeight - window.innerHeight;
                    if (max > 0) {
                        window.scrollTo({ top: max * ratio, behavior: 'auto' });
                    }
                }

                document.addEventListener('DOMContentLoaded', () => {
                    const container = document.getElementById('content');
                    if (container && container.innerHTML.trim().length > 0) {
                        transformGitHubAlerts(container);
                    }
                });
            </script>
        </body>
        </html>
        """;
}
