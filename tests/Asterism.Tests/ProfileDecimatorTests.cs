using Asterism.Controls;
using SkiaSharp;

namespace Asterism.Tests;

public class ProfileDecimatorTests
{
    [Fact]
    public void SpikeSurvivesMinMaxBins()
    {
        var samples = new double[101];
        samples[50] = 100;
        var points = new SKPoint[64];
        var segments = new DrawSegment[64];

        int count = ProfileDecimator.Decimate(
            samples,
            pixelCount: 10,
            origin: 0,
            length: 10,
            scaleMin: 0,
            scaleMax: 100,
            ProfileDecimator.ConvertNone,
            valueOnY: true,
            valueOrigin: 0,
            valueLength: 100,
            points,
            segments,
            out int segmentCount);

        Assert.InRange(count, 1, 20);
        Assert.True(segmentCount >= 1);
        bool kept = false;
        for (int i = 0; i < count; i++)
        {
            if (points[i].Y < 1f)
                kept = true;
        }

        Assert.True(kept);
    }

    [Fact]
    public void NanSplitsThePolyline()
    {
        double[] samples = [1, 2, double.NaN, 4];
        var points = new SKPoint[16];
        var segments = new DrawSegment[16];

        int count = ProfileDecimator.Decimate(
            samples,
            pixelCount: 10,
            origin: 0,
            length: 10,
            scaleMin: 0,
            scaleMax: 4,
            ProfileDecimator.ConvertNone,
            valueOnY: true,
            valueOrigin: 0,
            valueLength: 10,
            points,
            segments,
            out int segmentCount);

        Assert.Equal(2, segmentCount);
        Assert.Equal(3, count);
    }

    [Fact]
    public void DenseSeriesStaysWithinTwoVerticesPerPixel()
    {
        var samples = new double[1000];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = i;

        var points = new SKPoint[256];
        var segments = new DrawSegment[256];
        int count = ProfileDecimator.Decimate(
            samples,
            pixelCount: 50,
            origin: 0,
            length: 50,
            scaleMin: 0,
            scaleMax: 999,
            ProfileDecimator.ConvertNone,
            valueOnY: true,
            valueOrigin: 0,
            valueLength: 100,
            points,
            segments,
            out _);

        Assert.InRange(count, 1, 100);
    }

    [Fact]
    public void NonPositiveValuesBreakLogSeries()
    {
        double[] samples = [1, 10, 0, 100];
        var points = new SKPoint[16];
        var segments = new DrawSegment[16];
        ProfileDecimator.Decimate(
            samples,
            pixelCount: 10,
            origin: 0,
            length: 10,
            scaleMin: 0,
            scaleMax: 2,
            ProfileDecimator.ConvertLog,
            valueOnY: true,
            valueOrigin: 0,
            valueLength: 10,
            points,
            segments,
            out int segmentCount);

        Assert.Equal(2, segmentCount);
    }
}
