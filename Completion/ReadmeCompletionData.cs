using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ICSharpCode.AvalonEdit.CodeCompletion;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Editing;

namespace OmegaWild.Completion;

public sealed class ReadmeCompletionData : ICompletionData
{
    private readonly string _insertText;
    private readonly string _category;
    private readonly string _descriptionText;

    public ReadmeCompletionData(string text, string insertText, string description, string category = "TAG")
    {
        Text = text;
        _insertText = insertText;
        _descriptionText = description;
        _category = category;
    }

    public ImageSource? Image => null;
    public string Text { get; }
    public double Priority => 0;

    public object Content
    {
        get
        {
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(2, 2, 6, 2)
            };

            var badge = new Border
            {
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#21262D")),
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#30363D")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = _category,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8B949E"))
                }
            };

            var label = new TextBlock
            {
                Text = Text,
                FontFamily = new FontFamily("Cascadia Code, Consolas, Courier New"),
                FontSize = 12.5,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E6EDF3")),
                VerticalAlignment = VerticalAlignment.Center
            };

            panel.Children.Add(badge);
            panel.Children.Add(label);
            return panel;
        }
    }

    public object Description => new TextBlock
    {
        Text = _descriptionText,
        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E6EDF3")),
        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#161B22")),
        Padding = new Thickness(8, 5, 8, 5),
        FontSize = 12
    };

    public void Complete(TextArea textArea, ISegment completionSegment, EventArgs insertionRequestEventArgs)
    {
        int cursorOffset = _insertText.IndexOf("$0", StringComparison.Ordinal);
        string finalText = cursorOffset >= 0 ? _insertText.Replace("$0", string.Empty) : _insertText;

        textArea.Document.Replace(completionSegment, finalText);

        if (cursorOffset >= 0)
        {
            textArea.Caret.Offset = completionSegment.Offset + cursorOffset;
        }
    }

    public static IEnumerable<ReadmeCompletionData> GetHtmlSuggestions() =>
    [
        new("<div align=\"center\">", "<div align=\"center\">\n  $0\n</div>", "Centered container (ideal for headers, banners, and logos)", "HTML"),
        new("<p align=\"center\">", "<p align=\"center\">\n  $0\n</p>", "Centered paragraph (ideal for badges and icons)", "HTML"),
        new("<img src=\"\">", "<img src=\"$0\" alt=\"preview\" width=\"500\" />", "Insert an image or GIF with custom width", "HTML"),
        new("<a href=\"\">", "<a href=\"$0\" target=\"_blank\">Link</a>", "Clickable HTML hyperlink", "HTML"),
        new("<details>", "<details>\n  <summary>Click to expand details</summary>\n\n  $0\n</details>", "Collapsible GitHub details section", "HTML"),
        new("<kbd>", "<kbd>$0</kbd>", "Keyboard key styling (e.g., Ctrl + S)", "HTML"),
        new("<h1>", "<h1 align=\"center\">$0</h1>", "Centered main HTML heading", "HTML"),
        new("<h2>", "<h2>$0</h2>", "Level 2 HTML heading", "HTML"),
        new("<h3>", "<h3>$0</h3>", "Level 3 HTML heading", "HTML"),
        new("<table>", "<table>\n  <tr>\n    <th>Column 1</th>\n    <th>Column 2</th>\n  </tr>\n  <tr>\n    <td>$0</td>\n    <td>Value</td>\n  </tr>\n</table>", "Custom HTML table", "HTML"),
        new("<picture>", "<picture>\n  <source media=\"(prefers-color-scheme: dark)\" srcset=\"$0\" />\n  <img alt=\"Logo\" src=\"\" />\n</picture>", "Theme-aware image for GitHub Dark/Light mode", "HTML"),
        new("<br/>", "<br/>$0", "Line break", "HTML"),
        new("<hr/>", "<hr/>$0", "Horizontal divider line", "HTML"),
        new("<sub>", "<sub>$0</sub>", "Subscript text", "HTML"),
        new("<sup>", "<sup>$0</sup>", "Superscript text", "HTML"),
        new("<code>", "<code>$0</code>", "Inline HTML code", "HTML"),
        new("<pre>", "<pre>\n$0\n</pre>", "Preformatted text block", "HTML"),
        new("<blockquote>", "<blockquote>$0</blockquote>", "HTML blockquote", "HTML")
    ];

    public static IEnumerable<ReadmeCompletionData> GetBracketSuggestions() =>
    [
        new("[!NOTE]", "> [!NOTE]\n> $0", "GitHub blue Note callout box", "ALERT"),
        new("[!TIP]", "> [!TIP]\n> $0", "GitHub green Tip callout box", "ALERT"),
        new("[!IMPORTANT]", "> [!IMPORTANT]\n> $0", "GitHub purple Important callout box", "ALERT"),
        new("[!WARNING]", "> [!WARNING]\n> $0", "GitHub yellow Warning callout box", "ALERT"),
        new("[!CAUTION]", "> [!CAUTION]\n> $0", "GitHub red Caution callout box", "ALERT"),
        new("[Link](url)", "[$0](https://github.com/)", "Markdown hyperlink", "MD"),
        new("[ ] Task", "- [ ] $0", "Unchecked task list item", "TASK"),
        new("[x] Done", "- [x] $0", "Checked task list item", "TASK")
    ];

    public static IEnumerable<ReadmeCompletionData> GetBangSuggestions() =>
    [
        new("![Image](url)", "![Alt text]($0)", "Markdown image", "IMG"),
        new("![Badge](shields.io)", "![Badge](https://img.shields.io/badge/$0-58A6FF?style=for-the-badge)", "Custom Shields.io badge", "BADGE"),
        new("![.NET Badge]", "![.NET](https://img.shields.io/badge/.NET-11.0-512BD4?style=for-the-badge&logo=dotnet)$0", ".NET 11 badge", "BADGE"),
        new("![License Badge]", "![License](https://img.shields.io/badge/License-MIT-3FB950?style=for-the-badge)$0", "MIT License badge", "BADGE"),
        new("![Stars Badge]", "![GitHub Stars](https://img.shields.io/github/stars/$0?style=for-the-badge&color=F0883E)", "Repository stars badge (user/repo)", "BADGE")
    ];

    public static IEnumerable<ReadmeCompletionData> GetCodeBlockSuggestions() =>
    [
        new("```csharp", "```csharp\n$0\n```", "C# code block", "CODE"),
        new("```powershell", "```powershell\n$0\n```", "PowerShell command block", "CODE"),
        new("```bash", "```bash\n$0\n```", "Bash / Terminal block", "CODE"),
        new("```python", "```python\n$0\n```", "Python code block", "CODE"),
        new("```json", "```json\n{\n  \"$0\": \"value\"\n}\n```", "JSON code block", "CODE"),
        new("```xml", "```xml\n$0\n```", "XML / XAML code block", "CODE"),
        new("```yaml", "```yaml\n$0\n```", "YAML / GitHub Actions block", "CODE"),
        new("```diff", "```diff\n+ $0\n- removed\n```", "Diff block for showing changes", "CODE"),
        new("```table", "| Feature | Status |\n| :--- | :---: |\n| $0 | ✅ |\n", "Markdown table", "MD")
    ];

    public static IEnumerable<ReadmeCompletionData> GetHeadingSuggestions() =>
    [
        new("# Heading 1", "# $0", "Heading level 1", "MD"),
        new("## Heading 2", "## $0", "Heading level 2", "MD"),
        new("### Heading 3", "### $0", "Heading level 3", "MD"),
        new("## ✨ Features", "## ✨ Features\n\n- $0", "Ready-made Features section", "SNIP"),
        new("## 🚀 Installation", "## 🚀 Installation\n\n```powershell\n$0\n```", "Ready-made Installation section", "SNIP"),
        new("## 📸 Screenshots", "## 📸 Screenshots\n\n<div align=\"center\">\n  <img src=\"$0\" width=\"700\" />\n</div>", "Ready-made Screenshots section", "SNIP")
    ];
}
