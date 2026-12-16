using System.Collections.Generic;
using System.Windows;
using ProjectCapricorn.Models;
using ProjectCapricorn.Services;
using Xunit;

namespace ProjectCapricorn.Tests;

public class AudioAndDisplayTests
{
    [Fact]
    public void AppSettings_NewAudioAndDisplayDefaults_AreExpected()
    {
        var settings = new AppSettings();
        Assert.Null(settings.MicrophoneDeviceName);
        Assert.Equal(1.0, settings.MicrophoneGain);
        Assert.Null(settings.SelectedMonitorDeviceName);
        Assert.False(settings.EffectsOnSelectedMonitorOnly);
    }

    [Fact]
    public void AudioInputDeviceHelper_ResolveDeviceIndex_MatchesByNameAndFallsBackToZero()
    {
        IReadOnlyList<AudioInputDeviceInfo> devices =
        [
            new(0, "Built-in Mic"),
            new(1, "HyperX SoloCast")
        ];

        Assert.Equal(0, AudioInputDeviceHelper.ResolveDeviceIndex(null, devices));
        Assert.Equal(1, AudioInputDeviceHelper.ResolveDeviceIndex("hyperx solocast", devices));
        Assert.Equal(0, AudioInputDeviceHelper.ResolveDeviceIndex("Disconnected Mic", devices));
        Assert.Equal(0, AudioInputDeviceHelper.ResolveDeviceIndex("Any", []));
    }

    [Fact]
    public void DisplayMonitorHelper_ResolveMonitor_MatchesByNameAndFallsBackToPrimary()
    {
        IReadOnlyList<DisplayMonitorInfo> monitors =
        [
            new(@"\\.\DISPLAY1", "Монитор 1", new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1040), false),
            new(@"\\.\DISPLAY2", "Монитор 2 [Основной]", new Rect(1920, 0, 2560, 1440), new Rect(1920, 0, 2560, 1400), true)
        ];

        var byName = DisplayMonitorHelper.ResolveMonitor(@"\\.\display1", monitors);
        Assert.Equal(@"\\.\DISPLAY1", byName.DeviceName);

        var primaryFallback = DisplayMonitorHelper.ResolveMonitor(@"\\.\DISPLAY99", monitors);
        Assert.Equal(@"\\.\DISPLAY2", primaryFallback.DeviceName);

        var defaultPrimary = DisplayMonitorHelper.ResolveMonitor(null, monitors);
        Assert.Equal(@"\\.\DISPLAY2", defaultPrimary.DeviceName);
    }

    [Fact]
    public void FullscreenAppDetector_IsRectCoveringMonitor_DetectsFullscreenAndWindowed()
    {
        Assert.True(FullscreenAppDetector.IsRectCoveringMonitor(0, 0, 1920, 1080, 0, 0, 1920, 1080));
        Assert.True(FullscreenAppDetector.IsRectCoveringMonitor(-1, -1, 1921, 1081, 0, 0, 1920, 1080));
        Assert.False(FullscreenAppDetector.IsRectCoveringMonitor(100, 100, 1280, 720, 0, 0, 1920, 1080));
        Assert.False(FullscreenAppDetector.IsRectCoveringMonitor(0, 0, 1920, 1040, 0, 0, 1920, 1080));
        Assert.False(FullscreenAppDetector.IsRectCoveringMonitor(0, 0, 0, 0, 0, 0, 0, 0));
    }

    [Fact]
    public void VoiceActivitySegmentBuffer_SpeechFollowedBySilence_EmitsPooledSegment()
    {
        var vad = new VoiceActivitySegmentBuffer(
            sampleRate: 16000,
            rmsThreshold: 0.015f,
            silenceFlushMs: 200,
            minSpeechSamples: 800,
            maxSpeechSamples: 16000);
        var channel = SpeechAudioPipeline.CreatePooledChannel<float>(4);

        // 100 ms loud PCM16 chunk (1600 samples * 2 bytes = 3200 bytes)
        byte[] loudChunk = new byte[3200];
        for (int i = 0; i < 1600; i++)
        {
            short sample = 4000;
            loudChunk[i * 2] = (byte)(sample & 0xFF);
            loudChunk[(i * 2) + 1] = (byte)((sample >> 8) & 0xFF);
        }

        // 250 ms silence chunk (4000 samples * 2 bytes = 8000 bytes)
        byte[] silentChunk = new byte[8000];

        vad.ProcessPcm16(loudChunk, loudChunk.Length, channel.Writer);
        Assert.False(channel.Reader.TryRead(out _));

        vad.ProcessPcm16(silentChunk, silentChunk.Length, channel.Writer);
        Assert.True(channel.Reader.TryRead(out var segment));
        try
        {
            Assert.Equal(5600, segment.Length);
            Assert.True(segment.Buffer.Length >= segment.Length);
        }
        finally
        {
            System.Buffers.ArrayPool<float>.Shared.Return(segment.Buffer);
        }
    }

    [Fact]
    public void SpeechAudioPipeline_ApplyPcm16GainAndPeak_ScalesAndClampsSafely()
    {
        byte[] pcm = new byte[4];
        short s0 = 10000;
        short s1 = -20000;
        pcm[0] = (byte)(s0 & 0xFF);
        pcm[1] = (byte)((s0 >> 8) & 0xFF);
        pcm[2] = (byte)(s1 & 0xFF);
        pcm[3] = (byte)((s1 >> 8) & 0xFF);

        SpeechAudioPipeline.ApplyPcm16Gain(pcm, pcm.Length, 2.5f);

        short out0 = (short)(pcm[0] | (pcm[1] << 8));
        short out1 = (short)(pcm[2] | (pcm[3] << 8));
        Assert.Equal(25000, out0);
        Assert.Equal(short.MinValue, out1);
        Assert.Equal(1.0f, SpeechAudioPipeline.CalculatePcm16PeakLevel(pcm, pcm.Length));
        Assert.Equal(1.0f, SpeechAudioPipeline.ClampMicrophoneGain(double.NaN));
        Assert.Equal(SpeechAudioPipeline.MinMicrophoneGain, SpeechAudioPipeline.ClampMicrophoneGain(0.0));
        Assert.Equal(SpeechAudioPipeline.MaxMicrophoneGain, SpeechAudioPipeline.ClampMicrophoneGain(10.0));
    }

    [Theory]
    [InlineData(0f, false)]
    [InlineData(0.014f, false)]
    [InlineData(0.015f, true)]
    [InlineData(0.2f, true)]
    public void SpeechAudioPipeline_IsSpeechLevel_UsesDefaultRmsThreshold(float rms, bool expected) =>
        // Порог общий для VAD у GigaAM и RMS-гейта стримингового Sherpa.
        Assert.Equal(expected, SpeechAudioPipeline.IsSpeechLevel(rms));

    [Fact]
    public void VoiceActivitySegmentBuffer_WithMicrophoneGain_BoostsQuietSignalAboveThreshold()
    {
        var vad = new VoiceActivitySegmentBuffer(
            sampleRate: 16000,
            rmsThreshold: 0.015f,
            silenceFlushMs: 200,
            minSpeechSamples: 800,
            maxSpeechSamples: 16000);
        var channel = SpeechAudioPipeline.CreatePooledChannel<float>(4);

        // Quiet signal: sample = 300 (~0.0091 RMS, below 0.015 threshold at 1.0x gain, ~0.0275 at 3.0x)
        byte[] quietChunk = new byte[3200];
        for (int i = 0; i < 1600; i++)
        {
            short sample = 300;
            quietChunk[i * 2] = (byte)(sample & 0xFF);
            quietChunk[(i * 2) + 1] = (byte)((sample >> 8) & 0xFF);
        }
        byte[] silentChunk = new byte[8000];

        vad.ProcessPcm16(quietChunk, quietChunk.Length, channel.Writer, gain: 1.0f);
        vad.ProcessPcm16(silentChunk, silentChunk.Length, channel.Writer, gain: 1.0f);
        Assert.False(channel.Reader.TryRead(out _));

        vad.ProcessPcm16(quietChunk, quietChunk.Length, channel.Writer, gain: 3.0f);
        vad.ProcessPcm16(silentChunk, silentChunk.Length, channel.Writer, gain: 3.0f);
        Assert.True(channel.Reader.TryRead(out var segment));
        System.Buffers.ArrayPool<float>.Shared.Return(segment.Buffer);
    }

    [Fact]
    public void WindowClickThroughHelper_ComputeHideFromTaskSwitcherExStyle_PreservesOrClearsNoActivate()
    {
        const int wsExToolWindow = 0x00000080;
        const int wsExNoActivate = 0x08000000;

        int overlayStyle = WindowClickThroughHelper.ComputeHideFromTaskSwitcherExStyle(0, preventActivation: true);
        Assert.Equal(wsExToolWindow | wsExNoActivate, overlayStyle);

        int interactiveStyle = WindowClickThroughHelper.ComputeHideFromTaskSwitcherExStyle(overlayStyle, preventActivation: false);
        Assert.Equal(wsExToolWindow, interactiveStyle);
    }

    [Fact]
    public void WindowClickThroughHelper_ComputeOverlayExStyle_AddsTransparentToolWindowAndNoActivate()
    {
        const int wsExTransparent = 0x00000020;
        const int wsExToolWindow = 0x00000080;
        const int wsExNoActivate = 0x08000000;

        int overlayStyle = WindowClickThroughHelper.ComputeOverlayExStyle(0);

        Assert.Equal(wsExTransparent | wsExToolWindow | wsExNoActivate, overlayStyle);
    }
}
