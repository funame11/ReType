using ReType.Converters;
using ReType.Core;
using Xunit;

namespace ReType.Tests;

public sealed class PandocConverterTests : IDisposable
{
    private const string SampleMarkdown = """
        # Title

        Hello **world**, this is a *test*.

        - item one
        - item two
        """;

    private readonly string _dir;
    private readonly PandocConverter _converter = new();

    public PandocConverterTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "retype-pandoc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public async Task MdToHtml_ProducesHtml()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return; // pandoc not installed on this machine; nothing to verify.
        }

        var md = Path.Combine(_dir, "doc.md");
        var html = Path.Combine(_dir, "doc.html");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".html", html, CancellationToken.None);

        var content = await File.ReadAllTextAsync(html);
        Assert.Contains("<h1", content);
        Assert.Contains("Hello", content);
    }

    [Fact]
    public async Task MdToDocx_ProducesZipContainer()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var docx = Path.Combine(_dir, "doc.docx");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".docx", docx, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(docx);
        Assert.True(bytes.Length > 4 && bytes[0] == 0x50 && bytes[1] == 0x4B, "docx should be a zip container");
    }

    [Fact]
    public async Task MdToOdt_ProducesZipContainer()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var odt = Path.Combine(_dir, "doc.odt");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".odt", odt, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(odt);
        Assert.True(bytes.Length > 4 && bytes[0] == 0x50 && bytes[1] == 0x4B, "odt should be a zip container");
    }

    [Fact]
    public async Task MdToTex_ProducesLatexSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var tex = Path.Combine(_dir, "doc.tex");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".tex", tex, CancellationToken.None);

        var content = await File.ReadAllTextAsync(tex);
        Assert.Contains("\\section", content);
        Assert.Contains("\\textbf", content);
    }

    [Fact]
    public async Task TexToMd_ReadsLatexSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var tex = Path.Combine(_dir, "doc.tex");
        var md = Path.Combine(_dir, "doc.md");
        await File.WriteAllTextAsync(tex, "\\section{Title}\n\nHello \\textbf{world}.\n");

        await _converter.ConvertAsync(tex, ".tex", ".md", md, CancellationToken.None);

        var content = await File.ReadAllTextAsync(md);
        Assert.Contains("Title", content);
        Assert.Contains("Hello", content);
    }

    [Fact]
    public async Task MdToIpynb_ProducesNotebookJson()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var ipynb = Path.Combine(_dir, "doc.ipynb");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".ipynb", ipynb, CancellationToken.None);

        var content = await File.ReadAllTextAsync(ipynb);
        Assert.Contains("\"cells\"", content);
        Assert.Contains("\"nbformat\"", content);
    }

    [Fact]
    public async Task MdToWiki_ProducesMediaWikiSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var wiki = Path.Combine(_dir, "doc.wiki");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".wiki", wiki, CancellationToken.None);

        var content = await File.ReadAllTextAsync(wiki);
        Assert.Contains("= Title", content);      // MediaWiki level-1 heading
        Assert.Contains("'''world'''", content);  // MediaWiki bold
    }

    [Fact]
    public async Task MdToDj_ProducesDjotSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var dj = Path.Combine(_dir, "doc.dj");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".dj", dj, CancellationToken.None);

        var content = await File.ReadAllTextAsync(dj);
        Assert.Contains("# Title", content);
        Assert.Contains("*world*", content);
    }

    [Fact]
    public async Task MdToTyp_ProducesTypstSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var typ = Path.Combine(_dir, "doc.typ");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".typ", typ, CancellationToken.None);

        var content = await File.ReadAllTextAsync(typ);
        Assert.Contains("= Title", content);          // Typst level-1 heading
        Assert.Contains("#strong[world]", content);   // Typst strong emphasis
    }

    [Fact]
    public async Task MdToFodt_ProducesOpenDocumentXml()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var fodt = Path.Combine(_dir, "doc.fodt");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".fodt", fodt, CancellationToken.None);

        var content = await File.ReadAllTextAsync(fodt);
        Assert.Contains("<?xml", content);
        Assert.Contains("<office:document", content);
    }

    [Fact]
    public async Task MdToPptx_ProducesZipContainer()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var pptx = Path.Combine(_dir, "doc.pptx");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".pptx", pptx, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(pptx);
        Assert.True(bytes.Length > 4 && bytes[0] == 0x50 && bytes[1] == 0x4B, "pptx should be a zip container");
    }

    [Fact]
    public async Task MdToText_ProducesMarkdownSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var text = Path.Combine(_dir, "doc.text");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".text", text, CancellationToken.None);

        var content = await File.ReadAllTextAsync(text);
        Assert.Contains("# Title", content);
        Assert.Contains("**world**", content);
    }

    [Fact]
    public async Task MdToDokuwiki_ProducesDokuWikiSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var dokuwiki = Path.Combine(_dir, "doc.dokuwiki");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".dokuwiki", dokuwiki, CancellationToken.None);

        var content = await File.ReadAllTextAsync(dokuwiki);
        Assert.Contains("====== Title ======", content);
    }

    [Fact]
    public async Task MdToOpml_ProducesOutlineXml()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var opml = Path.Combine(_dir, "doc.opml");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".opml", opml, CancellationToken.None);

        var content = await File.ReadAllTextAsync(opml);
        Assert.Contains("<outline", content);
    }

    [Fact]
    public async Task MdToTextile_ProducesTextileSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var textile = Path.Combine(_dir, "doc.textile");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".textile", textile, CancellationToken.None);

        var content = await File.ReadAllTextAsync(textile);
        Assert.Contains("h1(", content); // Textile heading with attribute span
    }

    [Fact]
    public async Task MdToOrg_ProducesOrgSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var org = Path.Combine(_dir, "doc.org");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".org", org, CancellationToken.None);

        var content = await File.ReadAllTextAsync(org);
        Assert.Contains("* Title", content); // Org mode level-1 heading
    }

    [Fact]
    public async Task MdToAsciidoc_ProducesAsciidocSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var asciidoc = Path.Combine(_dir, "doc.asciidoc");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".asciidoc", asciidoc, CancellationToken.None);

        var content = await File.ReadAllTextAsync(asciidoc);
        Assert.Contains("== Title", content); // pandoc's asciidoc writer uses '==' for level 1
    }

    [Fact]
    public async Task MdToT2t_ProducesTxt2TagsSource()
    {
        if (ToolRunner.Locate("pandoc.exe") is null)
        {
            return;
        }

        var md = Path.Combine(_dir, "doc.md");
        var t2t = Path.Combine(_dir, "doc.t2t");
        await File.WriteAllTextAsync(md, SampleMarkdown);

        await _converter.ConvertAsync(md, ".md", ".t2t", t2t, CancellationToken.None);

        var content = await File.ReadAllTextAsync(t2t);
        Assert.Contains("= Title =", content); // txt2tags level-1 heading
    }

    [Fact]
    public void CanConvert_RespectsMatrix()
    {
        Assert.True(_converter.CanConvert(".md", ".docx"));
        Assert.False(_converter.CanConvert(".png", ".jpg"));
    }
}
