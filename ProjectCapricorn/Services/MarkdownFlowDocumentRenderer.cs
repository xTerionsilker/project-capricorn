using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Navigation;

namespace ProjectCapricorn.Services;

public static class MarkdownFlowDocumentRenderer
{
    private const string EmptyFallbackText = "Описание изменений не указано.";

    private static readonly SolidColorBrush PrimaryTextBrush = CreateFrozenBrush("#f0f1f5");
    private static readonly SolidColorBrush HeadingPrimaryBrush = CreateFrozenBrush("#0fff55");
    private static readonly SolidColorBrush AccentBlueBrush = CreateFrozenBrush("#4280f1");
    private static readonly SolidColorBrush CodeBackgroundBrush = CreateFrozenBrush("#040014");
    private static readonly SolidColorBrush BorderBlueBrush = CreateFrozenBrush("#1c3566");
    private static readonly FontFamily MonoFont = new("Consolas, 'Cascadia Code', monospace");

    public static FlowDocument Render(string? markdown)
    {
        var doc = new FlowDocument
        {
            PagePadding = new Thickness(0),
            FontFamily = MonoFont,
            FontSize = 11,
            Foreground = PrimaryTextBrush,
            Background = Brushes.Transparent
        };

        if (string.IsNullOrWhiteSpace(markdown))
        {
            doc.Blocks.Add(CreateParagraph(EmptyFallbackText, marginBottom: 0));
            return doc;
        }

        string[] lines = markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        ParseBlocks(lines, doc.Blocks);
        return doc;
    }

    private static SolidColorBrush CreateFrozenBrush(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    private static void ParseBlocks(string[] lines, BlockCollection blocks)
    {
        int i = 0;
        while (i < lines.Length)
        {
            string trimmed = lines[i].Trim();
            if (trimmed.Length == 0)
            {
                i++;
                continue;
            }

            if (trimmed.StartsWith("```", StringComparison.Ordinal))
            {
                blocks.Add(ParseCodeBlock(lines, ref i));
                continue;
            }

            if (IsHorizontalRule(trimmed))
            {
                blocks.Add(CreateHorizontalRule());
                i++;
                continue;
            }

            if (TryParseHeading(trimmed, out int level, out string headingText))
            {
                blocks.Add(CreateHeading(level, headingText));
                i++;
                continue;
            }

            if (trimmed.StartsWith('>'))
            {
                blocks.Add(ParseQuoteBlock(lines, ref i));
                continue;
            }

            if (TryParseListItem(lines[i], out bool isOrdered, out _))
            {
                blocks.Add(ParseListBlock(lines, ref i, isOrdered));
                continue;
            }

            blocks.Add(ParseParagraphBlock(lines, ref i));
        }
    }

    private static Paragraph ParseCodeBlock(string[] lines, ref int index)
    {
        index++;
        var codeLines = new List<string>();
        while (index < lines.Length && !lines[index].TrimStart().StartsWith("```", StringComparison.Ordinal))
        {
            codeLines.Add(lines[index]);
            index++;
        }
        if (index < lines.Length) index++;

        return new Paragraph(new Run(string.Join("\n", codeLines)))
        {
            Background = CodeBackgroundBrush,
            BorderBrush = BorderBlueBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(0, 2, 0, 6),
            Foreground = HeadingPrimaryBrush,
            FontSize = 10.5
        };
    }

    private static Paragraph ParseQuoteBlock(string[] lines, ref int index)
    {
        var quoteLines = new List<string>();
        while (index < lines.Length)
        {
            string trimmed = lines[index].Trim();
            if (!trimmed.StartsWith('>')) break;
            quoteLines.Add(trimmed[1..].TrimStart());
            index++;
        }

        var paragraph = new Paragraph
        {
            BorderBrush = AccentBlueBrush,
            BorderThickness = new Thickness(2, 0, 0, 0),
            Padding = new Thickness(8, 2, 0, 2),
            Margin = new Thickness(0, 2, 0, 6)
        };
        AppendInlines(paragraph.Inlines, string.Join(" ", quoteLines));
        return paragraph;
    }

    private static List ParseListBlock(string[] lines, ref int index, bool isOrdered)
    {
        var list = new List
        {
            MarkerStyle = isOrdered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc,
            Padding = new Thickness(16, 0, 0, 0),
            Margin = new Thickness(0, 2, 0, 6),
            Foreground = AccentBlueBrush
        };

        while (index < lines.Length && TryParseListItem(lines[index], out bool itemOrdered, out string itemText))
        {
            if (itemOrdered != isOrdered) break;
            var p = new Paragraph { Foreground = PrimaryTextBrush, Margin = new Thickness(0, 0, 0, 3) };
            AppendInlines(p.Inlines, itemText);
            list.ListItems.Add(new ListItem(p));
            index++;
        }

        return list;
    }

    private static Paragraph ParseParagraphBlock(string[] lines, ref int index)
    {
        var parts = new List<string>();
        while (index < lines.Length)
        {
            string trimmed = lines[index].Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith("```", StringComparison.Ordinal) ||
                trimmed.StartsWith('>') || IsHorizontalRule(trimmed) ||
                TryParseHeading(trimmed, out _, out _) || TryParseListItem(lines[index], out _, out _))
            {
                break;
            }
            parts.Add(trimmed);
            index++;
        }

        var paragraph = CreateParagraph(string.Empty, marginBottom: 6);
        AppendInlines(paragraph.Inlines, string.Join(" ", parts));
        return paragraph;
    }

    private static Paragraph CreateHeading(int level, string text)
    {
        double fontSize = level switch
        {
            1 => 14,
            2 => 13,
            3 => 12,
            _ => 11.5
        };

        var paragraph = new Paragraph
        {
            FontSize = fontSize,
            FontWeight = FontWeights.Bold,
            Foreground = level <= 2 ? HeadingPrimaryBrush : AccentBlueBrush,
            Margin = new Thickness(0, level == 1 ? 0 : 4, 0, 4)
        };
        AppendInlines(paragraph.Inlines, text);
        return paragraph;
    }

    private static Paragraph CreateHorizontalRule() => new()
    {
        BorderBrush = BorderBlueBrush,
        BorderThickness = new Thickness(0, 0, 0, 1),
        Margin = new Thickness(0, 2, 0, 6),
        FontSize = 1
    };

    private static Paragraph CreateParagraph(string text, double marginBottom)
    {
        var p = new Paragraph { Margin = new Thickness(0, 0, 0, marginBottom) };
        if (text.Length > 0) p.Inlines.Add(new Run(text));
        return p;
    }

    private static bool TryParseHeading(string trimmed, out int level, out string text)
    {
        level = 0;
        text = string.Empty;
        while (level < trimmed.Length && trimmed[level] == '#') level++;
        if (level is < 1 or > 6 || level >= trimmed.Length || trimmed[level] != ' ')
            return false;

        text = trimmed[(level + 1)..].Trim();
        return text.Length > 0;
    }

    private static bool TryParseListItem(string line, out bool isOrdered, out string itemText)
    {
        isOrdered = false;
        itemText = string.Empty;
        string trimmed = line.TrimStart();
        if (trimmed.Length >= 2 && (trimmed[0] is '-' or '*' or '+') && trimmed[1] == ' ')
        {
            itemText = trimmed[2..].Trim();
            return true;
        }

        int dot = trimmed.IndexOf(". ", StringComparison.Ordinal);
        if (dot > 0 && int.TryParse(trimmed[..dot], out _))
        {
            isOrdered = true;
            itemText = trimmed[(dot + 2)..].Trim();
            return true;
        }

        return false;
    }

    private static bool IsHorizontalRule(string trimmed)
    {
        if (trimmed.Length < 3) return false;
        char ch = trimmed[0];
        if (ch is not ('-' or '*' or '_')) return false;
        foreach (char c in trimmed)
        {
            if (c != ch && c != ' ') return false;
        }
        return true;
    }

    private static void AppendInlines(InlineCollection inlines, string text)
    {
        int i = 0;
        int plainStart = 0;

        void FlushPlain(int end)
        {
            if (end > plainStart)
                inlines.Add(new Run(text[plainStart..end]));
        }

        while (i < text.Length)
        {
            char c = text[i];

            if (c == '\\' && i + 1 < text.Length)
            {
                FlushPlain(i);
                inlines.Add(new Run(text[i + 1].ToString()));
                i += 2;
                plainStart = i;
                continue;
            }

            if (c == '`')
            {
                int close = text.IndexOf('`', i + 1);
                if (close > i + 1)
                {
                    FlushPlain(i);
                    inlines.Add(new Run($" {text[(i + 1)..close]} ")
                    {
                        Background = CodeBackgroundBrush,
                        Foreground = AccentBlueBrush
                    });
                    i = close + 1;
                    plainStart = i;
                    continue;
                }
            }

            if (c == '[' && TryParseLink(text, i, out string label, out Uri? uri, out int nextIndex))
            {
                FlushPlain(i);
                if (uri != null)
                {
                    var link = new Hyperlink(new Run(label))
                    {
                        NavigateUri = uri,
                        Foreground = AccentBlueBrush
                    };
                    link.RequestNavigate += OnHyperlinkNavigate;
                    inlines.Add(link);
                }
                else
                {
                    inlines.Add(new Run(label));
                }
                i = nextIndex;
                plainStart = i;
                continue;
            }

            if ((c == '*' || c == '_') && TryParseEmphasis(text, i, c, out Span? span, out int emphNext))
            {
                FlushPlain(i);
                inlines.Add(span!);
                i = emphNext;
                plainStart = i;
                continue;
            }

            i++;
        }

        FlushPlain(text.Length);
    }

    private static bool TryParseLink(string text, int start, out string label, out Uri? uri, out int nextIndex)
    {
        label = string.Empty;
        uri = null;
        nextIndex = start;

        int closeBracket = text.IndexOf(']', start + 1);
        if (closeBracket <= start + 1 || closeBracket + 1 >= text.Length || text[closeBracket + 1] != '(')
            return false;

        int closeParen = text.IndexOf(')', closeBracket + 2);
        if (closeParen <= closeBracket + 2) return false;

        label = text[(start + 1)..closeBracket];
        string rawUrl = text[(closeBracket + 2)..closeParen].Trim();
        if (Uri.TryCreate(rawUrl, UriKind.Absolute, out Uri? parsed)
            && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps))
        {
            uri = parsed;
        }

        nextIndex = closeParen + 1;
        return true;
    }

    private static bool TryParseEmphasis(string text, int start, char marker, out Span? span, out int nextIndex)
    {
        span = null;
        nextIndex = start;

        bool isDouble = start + 1 < text.Length && text[start + 1] == marker;
        if (isDouble)
        {
            string token = new(marker, 2);
            int close = text.IndexOf(token, start + 2, StringComparison.Ordinal);
            if (close <= start + 2) return false;

            var bold = new Bold();
            AppendInlines(bold.Inlines, text[(start + 2)..close]);
            span = bold;
            nextIndex = close + 2;
            return true;
        }

        if (marker == '_' && start > 0 && char.IsLetterOrDigit(text[start - 1]))
            return false;

        int singleClose = text.IndexOf(marker, start + 1);
        while (singleClose > start + 1)
        {
            bool invalidUnderscore = marker == '_'
                && singleClose + 1 < text.Length
                && char.IsLetterOrDigit(text[singleClose + 1]);
            if (!invalidUnderscore) break;
            singleClose = text.IndexOf(marker, singleClose + 1);
        }

        if (singleClose <= start + 1) return false;

        var italic = new Italic();
        AppendInlines(italic.Inlines, text[(start + 1)..singleClose]);
        span = italic;
        nextIndex = singleClose + 1;
        return true;
    }

    private static void OnHyperlinkNavigate(object sender, RequestNavigateEventArgs e)
    {
        if (e.Uri.Scheme != Uri.UriSchemeHttp && e.Uri.Scheme != Uri.UriSchemeHttps) return;
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }
}
