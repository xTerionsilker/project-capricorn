using System.IO;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class SoundServiceTests
{
    [Fact]
    public void NormalizeSamples_ScalesQuietAndLoudSignalsToTargetRms()
    {
        float[] quiet = [0.05f, -0.05f, 0.05f, -0.05f];
        float[] loud = [0.60f, -0.60f, 0.60f, -0.60f];

        SoundService.NormalizeSamples(quiet, targetRms: 0.18f, maxPeak: 0.90f);
        SoundService.NormalizeSamples(loud, targetRms: 0.18f, maxPeak: 0.90f);

        Assert.Equal(0.18f, MathF.Abs(quiet[0]), precision: 4);
        Assert.Equal(0.18f, MathF.Abs(loud[0]), precision: 4);
    }

    [Fact]
    public void NormalizeSamples_CapsGainToPreventPeakClipping()
    {
        // Один высокий пик и тихий хвост -> усиление ограничено потолком MaxPeak
        float[] spiky = [0.50f, 0.01f, -0.01f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f];

        SoundService.NormalizeSamples(spiky, targetRms: 0.50f, maxPeak: 0.90f);

        float peak = spiky.Max(MathF.Abs);
        Assert.True(peak <= 0.9001f);
        Assert.Equal(0.90f, peak, precision: 4);
    }

    [Fact]
    public void NormalizeSamples_HandlesEmptyAndSilentArraysSafely()
    {
        float[] empty = [];
        float[] silence = [0f, 0f, 0f];

        SoundService.NormalizeSamples(empty);
        SoundService.NormalizeSamples(silence);

        Assert.Empty(empty);
        Assert.All(silence, s => Assert.Equal(0f, s));
    }

    [Fact]
    public void MapPerceptualVolume_IsMonotonicAndBounded()
    {
        Assert.Equal(0f, SoundService.MapPerceptualVolume(-0.5));
        Assert.Equal(0f, SoundService.MapPerceptualVolume(0.0));
        Assert.Equal(1f, SoundService.MapPerceptualVolume(1.5));

        float at20 = SoundService.MapPerceptualVolume(0.2);
        float at50 = SoundService.MapPerceptualVolume(0.5);
        float at100 = SoundService.MapPerceptualVolume(1.0);

        Assert.True(at20 < 0.2f);
        Assert.True(at20 < at50 && at50 < at100);
        Assert.Equal(1f, at100, precision: 4);
    }

    [Fact]
    public void PickVariantIndex_ReturnsZeroForSingleOrEmptyAndValidIndexForMultiple()
    {
        Assert.Equal(0, SoundService.PickVariantIndex(0));
        Assert.Equal(0, SoundService.PickVariantIndex(1));

        var rng = new Random(123);
        for (int i = 0; i < 20; i++)
        {
            int idx = SoundService.PickVariantIndex(3, rng);
            Assert.InRange(idx, 0, 2);
        }
    }

    [Fact]
    public void BuiltInResourcePaths_EveryEffectHasBetweenThreeAndFiveVariants()
    {
        foreach (SoundEffect effect in Enum.GetValues<SoundEffect>())
        {
            Assert.True(
                SoundService.BuiltInResourcePaths.TryGetValue(effect, out var paths),
                $"Missing resource paths for {effect}");
            Assert.InRange(paths!.Length, 3, 5);
        }

        var allPaths = SoundService.BuiltInResourcePaths.Values.SelectMany(p => p).ToList();
        Assert.Equal(allPaths.Count, allPaths.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(allPaths, path => Assert.EndsWith(".wav", path, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void BuiltInSoundFiles_ExistAndAreNonSilentMono16BitWav()
    {
        foreach (var (effect, paths) in SoundService.BuiltInResourcePaths)
        {
            foreach (string relativePath in paths)
            {
                string fullPath = FindRepoFile(relativePath);
                Assert.True(File.Exists(fullPath), $"Sound file for {effect} not found: {fullPath}");

                byte[] bytes = File.ReadAllBytes(fullPath);
                Assert.True(bytes.Length > 1000, $"Sound file too small: {relativePath}");
                Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
                Assert.Equal(1, BitConverter.ToInt16(bytes, 22)); // mono
                Assert.Equal(44100, BitConverter.ToInt32(bytes, 24));
                Assert.Equal(16, BitConverter.ToInt16(bytes, 34));

                long sumSquares = 0;
                int peak = 0;
                int samples = 0;
                for (int i = 44; i + 1 < bytes.Length; i += 2)
                {
                    short sample = BitConverter.ToInt16(bytes, i);
                    sumSquares += (long)sample * sample;
                    peak = Math.Max(peak, Math.Abs((int)sample));
                    samples++;
                }

                Assert.True(samples > 0, $"No PCM samples in {relativePath}");
                Assert.True(peak > 1000, $"Sound file looks silent (peak) : {relativePath}");
                double rms = Math.Sqrt((double)sumSquares / samples) / short.MaxValue;
                Assert.True(rms > 0.02, $"Sound file looks silent (rms {rms:F3}): {relativePath}");
            }
        }
    }

    private static string FindRepoFile(string relativePath)
    {
        // Тесты запускаются из bin/, поднимаемся до корня репозитория.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 10 && dir != null; depth++, dir = dir.Parent)
        {
            string candidate = Path.Combine(dir.FullName, "ProjectCapricorn", relativePath);
            if (File.Exists(candidate)) return candidate;
            string direct = Path.Combine(dir.FullName, relativePath);
            if (File.Exists(direct)) return direct;
        }

        return Path.Combine(AppContext.BaseDirectory, relativePath);
    }

    [Fact]
    public void PickVariantIndex_WithLastIndex_NeverRepeatsBackToBack()
    {
        var rng = new Random(42);
        int last = 0;
        for (int i = 0; i < 50; i++)
        {
            int next = SoundService.PickVariantIndex(3, last, rng);
            Assert.InRange(next, 0, 2);
            Assert.NotEqual(last, next);
            last = next;
        }
    }
}
