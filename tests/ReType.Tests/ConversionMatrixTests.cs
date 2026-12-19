using ReType.Core;
using Xunit;

namespace ReType.Tests;

public class ConversionMatrixTests
{
    [Theory]
    [InlineData(".jpg", ".png")]
    [InlineData(".png", ".webp")]
    [InlineData(".jfif", ".png")]
    [InlineData(".mp4", ".mkv")]
    [InlineData(".wmv", ".mp4")]
    [InlineData(".m2ts", ".mp4")]
    [InlineData(".wav", ".mp3")]
    [InlineData(".aif", ".mp3")]
    [InlineData(".md", ".docx")]
    [InlineData(".tex", ".md")]
    [InlineData(".odt", ".docx")]
    [InlineData(".asf", ".mp4")]
    [InlineData(".nut", ".mkv")]
    [InlineData(".oga", ".mp3")]
    [InlineData(".m4b", ".wav")]
    [InlineData(".pptx", ".md")]
    [InlineData(".wiki", ".docx")]
    [InlineData(".dj", ".md")]
    [InlineData(".typ", ".md")]
    [InlineData(".fodt", ".docx")]
    [InlineData(".org", ".md")]
    public void SameCategoryPair_IsSupported(string from, string to)
    {
        Assert.True(ConversionMatrix.IsSupported(from, to));
    }

    [Theory]
    [InlineData(".jpg", ".jpg")]
    [InlineData(".jpg", ".jpeg")]
    [InlineData(".jpg", ".jfif")]
    [InlineData(".jfif", ".jpeg")]
    [InlineData(".tif", ".tiff")]
    [InlineData(".htm", ".html")]
    [InlineData(".md", ".markdown")]
    [InlineData(".markdown", ".mdown")]
    [InlineData(".mdown", ".mkd")]
    [InlineData(".mdwn", ".md")]
    [InlineData(".asciidoc", ".adoc")]
    [InlineData(".tex", ".latex")]
    [InlineData(".ts", ".m2ts")]
    [InlineData(".mts", ".ts")]
    [InlineData(".mpg", ".mpeg")]
    [InlineData(".aif", ".aiff")]
    public void SameOrAliasedFormat_IsNotAConversion(string from, string to)
    {
        Assert.False(ConversionMatrix.IsSupported(from, to));
    }

    [Theory]
    [InlineData(".jpg", ".mp3")]
    [InlineData(".md", ".png")]
    [InlineData(".wmv", ".mp3")]
    [InlineData(".odt", ".jpg")]
    [InlineData(".jpg", ".xyz")]
    [InlineData(".abc", ".png")]
    public void CrossCategoryOrUnknown_IsUnsupported(string from, string to)
    {
        Assert.False(ConversionMatrix.IsSupported(from, to));
    }

    [Fact]
    public void Extensions_AreCaseInsensitive()
    {
        Assert.True(ConversionMatrix.IsSupported(".JPG", ".WEBP"));
        Assert.True(ConversionMatrix.IsSupported(".WMV", ".MP4"));
    }

    [Theory]
    [InlineData(".png", ConversionCategory.Image)]
    [InlineData(".jfif", ConversionCategory.Image)]
    [InlineData(".mp4", ConversionCategory.Video)]
    [InlineData(".wmv", ConversionCategory.Video)]
    [InlineData(".ogv", ConversionCategory.Video)]
    [InlineData(".asf", ConversionCategory.Video)]
    [InlineData(".3g2", ConversionCategory.Video)]
    [InlineData(".flac", ConversionCategory.Audio)]
    [InlineData(".mka", ConversionCategory.Audio)]
    [InlineData(".aif", ConversionCategory.Audio)]
    [InlineData(".caf", ConversionCategory.Audio)]
    [InlineData(".oga", ConversionCategory.Audio)]
    [InlineData(".docx", ConversionCategory.Document)]
    [InlineData(".odt", ConversionCategory.Document)]
    [InlineData(".ipynb", ConversionCategory.Document)]
    [InlineData(".org", ConversionCategory.Document)]
    [InlineData(".typ", ConversionCategory.Document)]
    [InlineData(".xyz", null)]
    public void CategoryOf_ResolvesKnownExtensions(string ext, ConversionCategory? expected)
    {
        Assert.Equal(expected, ConversionMatrix.CategoryOf(ext));
    }
}
