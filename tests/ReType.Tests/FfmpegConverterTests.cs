using ReType.Converters;
using ReType.Core;
using Xunit;

namespace ReType.Tests;

public sealed class FfmpegConverterTests : IDisposable
{
    private readonly string _dir;
    private readonly FfmpegConverter _converter = new();

    public FfmpegConverterTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "retype-ffmpeg-" + Guid.NewGuid().ToString("N"));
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

    private static string? Ffmpeg => ToolRunner.Locate("ffmpeg.exe");

    [Fact]
    public async Task WavToMp3_ProducesMp3()
    {
        if (Ffmpeg is null)
        {
            return; // ffmpeg not installed on this machine; nothing to verify.
        }

        var wav = Path.Combine(_dir, "tone.wav");
        var mp3 = Path.Combine(_dir, "tone.mp3");
        await File.WriteAllBytesAsync(wav, BuildSilentWav(TimeSpan.FromMilliseconds(200)));

        await _converter.ConvertAsync(wav, ".wav", ".mp3", mp3, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(mp3);
        bool looksLikeMp3 = bytes.Length > 3 &&
            ((bytes[0] == 'I' && bytes[1] == 'D' && bytes[2] == '3') || (bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0));
        Assert.True(looksLikeMp3, "output does not look like an MP3 file");
    }

    [Fact]
    public async Task Mp4ToMkv_RemuxesLosslessly()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var mkv = Path.Combine(_dir, "sample.mkv");

        await _converter.ConvertAsync(mp4, ".mp4", ".mkv", mkv, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(mkv);
        Assert.True(bytes.Length > 4 &&
            bytes[0] == 0x1A && bytes[1] == 0x45 && bytes[2] == 0xDF && bytes[3] == 0xA3,
            "output is not a Matroska container");
    }

    [Fact]
    public async Task Mp4ToWebm_ReEncodes()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var webm = Path.Combine(_dir, "sample.webm");

        await _converter.ConvertAsync(mp4, ".mp4", ".webm", webm, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(webm);
        Assert.True(bytes.Length > 4 &&
            bytes[0] == 0x1A && bytes[1] == 0x45 && bytes[2] == 0xDF && bytes[3] == 0xA3,
            "output is not a Matroska/WebM container");
    }

    [Fact]
    public async Task Mp4ToWmv_RemuxesLosslessly()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var wmv = Path.Combine(_dir, "sample.wmv");

        await _converter.ConvertAsync(mp4, ".mp4", ".wmv", wmv, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(wmv);
        // ASF/WMV files start with the ASF GUID header (30 26 B2 75 ...).
        Assert.True(bytes.Length > 4 &&
            bytes[0] == 0x30 && bytes[1] == 0x26 && bytes[2] == 0xB2 && bytes[3] == 0x75,
            "output is not an ASF/WMV container");
    }

    [Fact]
    public async Task Mp4ToMpg_ReEncodesToMpegProgramStream()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var mpg = Path.Combine(_dir, "sample.mpg");

        await _converter.ConvertAsync(mp4, ".mp4", ".mpg", mpg, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(mpg);
        // MPEG program streams start with the pack start code 00 00 01 BA.
        Assert.True(bytes.Length > 4 &&
            bytes[0] == 0x00 && bytes[1] == 0x00 && bytes[2] == 0x01 && bytes[3] == 0xBA,
            "output is not an MPEG program stream");
    }

    [Fact]
    public async Task Mp4ToOgv_ReEncodesToOgg()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var ogv = Path.Combine(_dir, "sample.ogv");

        await _converter.ConvertAsync(mp4, ".mp4", ".ogv", ogv, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(ogv);
        Assert.True(bytes.Length > 4 &&
            bytes[0] == (byte)'O' && bytes[1] == (byte)'g' && bytes[2] == (byte)'g' && bytes[3] == (byte)'S',
            "output is not an Ogg container");
    }

    [Fact]
    public async Task Mp4ToAsf_RemuxesLosslessly()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var asf = Path.Combine(_dir, "sample.asf");

        await _converter.ConvertAsync(mp4, ".mp4", ".asf", asf, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(asf);
        // ASF files start with the ASF GUID header (30 26 B2 75 ...).
        Assert.True(bytes.Length > 4 &&
            bytes[0] == 0x30 && bytes[1] == 0x26 && bytes[2] == 0xB2 && bytes[3] == 0x75,
            "output is not an ASF container");
    }

    [Fact]
    public async Task Mp4ToF4v_RemuxesLosslessly()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var f4v = Path.Combine(_dir, "sample.f4v");

        await _converter.ConvertAsync(mp4, ".mp4", ".f4v", f4v, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(f4v);
        // F4V is ISO base media: an "ftyp" box starts at offset 4.
        Assert.True(bytes.Length > 8 &&
            bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p',
            "output is not an ISO base media (ftyp) container");
    }

    [Fact]
    public async Task Mp4To3g2_RemuxesLosslessly()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var t3g2 = Path.Combine(_dir, "sample.3g2");

        await _converter.ConvertAsync(mp4, ".mp4", ".3g2", t3g2, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(t3g2);
        // 3G2 is ISO base media: an "ftyp" box starts at offset 4.
        Assert.True(bytes.Length > 8 &&
            bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p',
            "output is not an ISO base media (ftyp) container");
    }

    [Fact]
    public async Task Mp4ToNut_RemuxesLosslessly()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var mp4 = await CreateSampleMp4Async();
        var nut = Path.Combine(_dir, "sample.nut");

        await _converter.ConvertAsync(mp4, ".mp4", ".nut", nut, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(nut);
        // NUT files start with the "nut" magic.
        Assert.True(bytes.Length > 4 &&
            bytes[0] == (byte)'n' && bytes[1] == (byte)'u' && bytes[2] == (byte)'t',
            "output is not a NUT container");
    }

    [Fact]
    public async Task WavToMka_ProducesMatroskaAudio()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var wav = Path.Combine(_dir, "tone.wav");
        var mka = Path.Combine(_dir, "tone.mka");
        await File.WriteAllBytesAsync(wav, BuildSilentWav(TimeSpan.FromMilliseconds(200)));

        await _converter.ConvertAsync(wav, ".wav", ".mka", mka, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(mka);
        // Matroska (EBML) magic, shared with .mkv/.webm.
        Assert.True(bytes.Length > 4 &&
            bytes[0] == 0x1A && bytes[1] == 0x45 && bytes[2] == 0xDF && bytes[3] == 0xA3,
            "output is not a Matroska container");
    }

    [Fact]
    public async Task WavToM4b_ProducesIsoAudio()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var wav = Path.Combine(_dir, "tone.wav");
        var m4b = Path.Combine(_dir, "tone.m4b");
        await File.WriteAllBytesAsync(wav, BuildSilentWav(TimeSpan.FromMilliseconds(200)));

        await _converter.ConvertAsync(wav, ".wav", ".m4b", m4b, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(m4b);
        // M4B is ISO base media: an "ftyp" box starts at offset 4.
        Assert.True(bytes.Length > 8 &&
            bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p',
            "output is not an ISO base media container");
    }

    [Fact]
    public async Task WavToCaf_ProducesCaf()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var wav = Path.Combine(_dir, "tone.wav");
        var caf = Path.Combine(_dir, "tone.caf");
        await File.WriteAllBytesAsync(wav, BuildSilentWav(TimeSpan.FromMilliseconds(200)));

        await _converter.ConvertAsync(wav, ".wav", ".caf", caf, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(caf);
        // CAF files start with the "caff" magic.
        Assert.True(bytes.Length > 4 &&
            bytes[0] == (byte)'c' && bytes[1] == (byte)'a' && bytes[2] == (byte)'f' && bytes[3] == (byte)'f',
            "output is not a CAF container");
    }

    [Fact]
    public async Task WavToAu_ProducesSnd()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var wav = Path.Combine(_dir, "tone.wav");
        var au = Path.Combine(_dir, "tone.au");
        await File.WriteAllBytesAsync(wav, BuildSilentWav(TimeSpan.FromMilliseconds(200)));

        await _converter.ConvertAsync(wav, ".wav", ".au", au, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(au);
        // NeXT/Sun .au files start with the ".snd" magic.
        Assert.True(bytes.Length > 4 &&
            bytes[0] == (byte)'.' && bytes[1] == (byte)'s' && bytes[2] == (byte)'n' && bytes[3] == (byte)'d',
            "output is not a .snd container");
    }

    [Fact]
    public async Task WavToOga_EncodesVorbis()
    {
        if (Ffmpeg is null)
        {
            return;
        }

        var wav = Path.Combine(_dir, "tone.wav");
        var oga = Path.Combine(_dir, "tone.oga");
        await File.WriteAllBytesAsync(wav, BuildSilentWav(TimeSpan.FromMilliseconds(200)));

        await _converter.ConvertAsync(wav, ".wav", ".oga", oga, CancellationToken.None);

        var bytes = await File.ReadAllBytesAsync(oga);
        Assert.True(bytes.Length > 4 &&
            bytes[0] == (byte)'O' && bytes[1] == (byte)'g' && bytes[2] == (byte)'g' && bytes[3] == (byte)'S',
            "output is not an Ogg container");

        // The Ogg muxer defaults to FLAC for .oga; the converter must select Vorbis.
        // The first packet of a Vorbis stream starts with the identification header
        // (01 'v' 'o' 'r' 'b' 'i' 's'), which appears right after the page header.
        var head = System.Text.Encoding.Latin1.GetString(bytes, 0, Math.Min(64, bytes.Length));
        Assert.Contains("vorbis", head);
    }

    [Fact]
    public void CanConvert_RespectsMatrix()
    {
        Assert.True(_converter.CanConvert(".mp4", ".mkv"));
        Assert.True(_converter.CanConvert(".wav", ".flac"));
        Assert.False(_converter.CanConvert(".mp4", ".mp3"));
        Assert.False(_converter.CanConvert(".md", ".docx"));
    }

    [Theory]
    [InlineData("  Duration: 00:12:34.56, start: 0.000000, bitrate: 100 kb/s", 754.56)]
    [InlineData("  Duration: 00:00:01.02, start: 0.100000", 1.02)]
    [InlineData("no duration here", null)]
    public void TryGetDuration_ParsesFfmpegStreamInfo(string output, double? expectedSeconds)
    {
        var duration = FfmpegConverter.TryGetDuration(output);
        if (expectedSeconds is null)
        {
            Assert.Null(duration);
        }
        else
        {
            Assert.NotNull(duration);
            Assert.Equal(expectedSeconds.Value, duration.Value.TotalSeconds, 2);
        }
    }

    [Theory]
    [InlineData("out_time_ms=30000000", 40.0)]   // 30s of a 75s total (out_time_ms is microseconds)
    [InlineData("out_time_ms=99999999999", 100.0)] // clamped
    [InlineData("bitrate=1234.5", null)]          // not a progress line
    [InlineData("out_time_ms=garbage", null)]
    public void TryGetProgressPercent_ComputesFromOutTime(string line, double? expectedPercent)
    {
        var duration = TimeSpan.FromSeconds(75);
        var percent = FfmpegConverter.TryGetProgressPercent(line, duration);
        if (expectedPercent is null)
        {
            Assert.Null(percent);
        }
        else
        {
            Assert.NotNull(percent);
            Assert.Equal(expectedPercent.Value, percent.Value, 1);
        }
    }

    [Fact]
    public void TryGetProgressPercent_UnknownDurationYieldsNull()
    {
        Assert.Null(FfmpegConverter.TryGetProgressPercent("out_time_ms=30000000", TimeSpan.Zero));
    }

    private async Task<string> CreateSampleMp4Async()
    {
        var mp4 = Path.Combine(_dir, "sample.mp4");
        var result = await ToolRunner.RunAsync(
            Ffmpeg!,
            $"-hide_banner -loglevel error -y -f lavfi -i testsrc=duration=1:size=64x64:rate=10 -c:v libx264 \"{mp4}\"",
            TimeSpan.FromMinutes(2),
            CancellationToken.None);
        Assert.Equal(0, result.ExitCode);
        return mp4;
    }

    private static byte[] BuildSilentWav(TimeSpan duration)
    {
        const int sampleRate = 8000;
        const int bitsPerSample = 16;
        const int channels = 1;
        int sampleCount = (int)(sampleRate * duration.TotalSeconds);
        int dataSize = sampleCount * channels * bitsPerSample / 8;
        int headerSize = 44;

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(headerSize + dataSize - 8);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * bitsPerSample / 8);
        writer.Write((short)(channels * bitsPerSample / 8));
        writer.Write((short)bitsPerSample);
        writer.Write("data"u8);
        writer.Write(dataSize);
        writer.Write(new byte[dataSize]);
        return stream.ToArray();
    }
}
