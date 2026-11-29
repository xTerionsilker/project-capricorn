using System;
using System.Linq;
using System.Threading;
using System.Windows.Documents;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class MarkdownFlowDocumentRendererTests
{
    private static void RunInSta(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw failure;
    }

    [Fact]
    public void Render_EmptyOrWhitespace_ReturnsFallbackParagraph() => RunInSta(() =>
    {
        var doc = MarkdownFlowDocumentRenderer.Render("   \r\n  ");
        var paragraph = Assert.IsType<Paragraph>(Assert.Single(doc.Blocks));
        string text = new TextRange(paragraph.ContentStart, paragraph.ContentEnd).Text;
        Assert.Equal("Описание изменений не указано.", text);
    });

    [Fact]
    public void Render_HeadingsAndBulletList_CreatesStyledBlocks() => RunInSta(() =>
    {
        const string md = """
        ## Project Capricorn v0.8.0-alpha

        ### Основные изменения
        - **Окно обновления (`UpdateDialogWindow`)**: поддержка Markdown.
        - **Тесты**: 100/100 пройдено.
        """;

        var doc = MarkdownFlowDocumentRenderer.Render(md);
        Assert.Equal(3, doc.Blocks.Count);

        var h2 = Assert.IsType<Paragraph>(doc.Blocks.ElementAt(0));
        Assert.Equal(13, h2.FontSize);
        Assert.Equal("Project Capricorn v0.8.0-alpha", new TextRange(h2.ContentStart, h2.ContentEnd).Text);

        var h3 = Assert.IsType<Paragraph>(doc.Blocks.ElementAt(1));
        Assert.Equal(12, h3.FontSize);

        var list = Assert.IsType<List>(doc.Blocks.ElementAt(2));
        Assert.Equal(2, list.ListItems.Count);
        var firstParagraph = Assert.IsType<Paragraph>(list.ListItems.FirstListItem.Blocks.FirstBlock);
        Assert.Contains(firstParagraph.Inlines, inline => inline is Bold);
    });

    [Fact]
    public void Render_InlineFormattingAndLinks_HandlesSafeAndUnsafeUrls() => RunInSta(() =>
    {
        const string md = "Текст *курсив*, `my_var_name` и [сайт](https://example.com) и [xss](javascript:alert(1)).";
        var doc = MarkdownFlowDocumentRenderer.Render(md);

        var p = Assert.IsType<Paragraph>(Assert.Single(doc.Blocks));
        Assert.Contains(p.Inlines, inline => inline is Italic);
        var links = p.Inlines.OfType<Hyperlink>().ToList();
        var link = Assert.Single(links);
        Assert.Equal("https://example.com/", link.NavigateUri.AbsoluteUri);
    });

    [Fact]
    public void Render_CodeFenceQuoteAndUnclosedMarkers_DoesNotCrash() => RunInSta(() =>
    {
        const string md = """
        > Примечание: **незакрытый жирный и `незакрытый код

        ```
        ## это не заголовок
        - это не список
        ```

        ---

        1. Первый шаг
        2. Второй шаг
        """;

        var doc = MarkdownFlowDocumentRenderer.Render(md);
        Assert.Equal(4, doc.Blocks.Count);

        var quote = Assert.IsType<Paragraph>(doc.Blocks.ElementAt(0));
        Assert.Equal(2, quote.BorderThickness.Left);

        var code = Assert.IsType<Paragraph>(doc.Blocks.ElementAt(1));
        string codeText = new TextRange(code.ContentStart, code.ContentEnd).Text;
        Assert.Contains("## это не заголовок", codeText);

        var orderedList = Assert.IsType<List>(doc.Blocks.ElementAt(3));
        Assert.Equal(2, orderedList.ListItems.Count);
    });
}
