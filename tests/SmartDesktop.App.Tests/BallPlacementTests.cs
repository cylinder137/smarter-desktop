using System.Windows;
using SmartDesktop.App.Services;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Tests;

/// <summary>
/// 悬浮球位置换算与吸附（DESIGN.md 5.2 / 7.8：按百分比记录、吸附最近屏幕边缘）。
/// </summary>
public sealed class BallPlacementTests
{
    private static readonly Rect WorkArea = new(0, 0, 1920, 1040);
    private static readonly Size Ball = new(48, 48);

    [Fact]
    public void ToTopLeft_BottomRightCorner_PlacesBallAtRightBottom()
    {
        var placement = new BallPlacement(FloatingBallPosition.BottomRight, 0, 0);

        Point point = BallPlacementCalculator.ToTopLeft(placement, WorkArea, Ball);

        Assert.Equal(1920 - 48, point.X, 3);
        Assert.Equal(1040 - 48, point.Y, 3);
    }

    [Fact]
    public void Snap_NearLeftEdge_DocksLeftAndKeepsVerticalPosition()
    {
        BallPlacement placement = BallPlacementCalculator.Snap(new Point(10, 400), WorkArea, Ball);

        Assert.Equal(FloatingBallPosition.TopLeft, placement.Corner);
        Assert.Equal(0, placement.PercentX, 6);
        Assert.True(placement.PercentY > 0.3 && placement.PercentY < 0.5);
    }

    [Fact]
    public void Snap_NearBottomEdge_DocksBottomAndKeepsHorizontalPosition()
    {
        // 球心在屏幕左半边，所以贴底后停在左下角。
        BallPlacement placement = BallPlacementCalculator.Snap(new Point(900, 1030), WorkArea, Ball);

        Assert.Equal(FloatingBallPosition.BottomLeft, placement.Corner);
        Assert.Equal(0, placement.PercentY, 6);
        Assert.True(placement.PercentX > 0.4);
    }

    [Fact]
    public void Snap_NearRightEdge_DocksRight()
    {
        BallPlacement placement = BallPlacementCalculator.Snap(new Point(1900, 20), WorkArea, Ball);

        Assert.Equal(FloatingBallPosition.TopRight, placement.Corner);
        Assert.Equal(0, placement.PercentX, 6);
    }

    [Fact]
    public void FromTopLeft_OutsideWorkArea_ClampsIntoWorkArea()
    {
        BallPlacement placement = BallPlacementCalculator.FromTopLeft(new Point(-500, -500), WorkArea, Ball);

        Assert.Equal(FloatingBallPosition.TopLeft, placement.Corner);
        Assert.Equal(0, placement.PercentX, 6);
        Assert.Equal(0, placement.PercentY, 6);
    }

    [Fact]
    public void SettingsRoundTrip_KeepsCornerAndOffset()
    {
        var settings = new FloatingBallSettings
        {
            Position = FloatingBallPosition.BottomLeft,
            OffsetX = 24,
            OffsetY = 36
        };

        BallPlacement placement = BallPlacementCalculator.FromSettings(settings, WorkArea, Ball);
        FloatingBallSettings restored = BallPlacementCalculator.ToSettings(placement, settings, WorkArea, Ball);

        Assert.Equal(FloatingBallPosition.BottomLeft, restored.Position);
        Assert.Equal(24, restored.OffsetX);
        Assert.Equal(36, restored.OffsetY);
    }

    [Fact]
    public void Percentage_KeepsRelativePositionWhenResolutionChanges()
    {
        var placement = new BallPlacement(FloatingBallPosition.TopLeft, 0.5, 0.5);

        Point small = BallPlacementCalculator.ToTopLeft(placement, new Rect(0, 0, 1280, 720), Ball);
        Point large = BallPlacementCalculator.ToTopLeft(placement, new Rect(0, 0, 2560, 1440), Ball);

        // 两块屏幕上球都落在可用空间的正中间（按停靠边起算的偏移比例一致）。
        Assert.Equal(0.5, small.X / (1280 - 48), 3);
        Assert.Equal(0.5, large.X / (2560 - 48), 3);
        Assert.Equal(0.5, small.Y / (720 - 48), 3);
        Assert.Equal(0.5, large.Y / (1440 - 48), 3);
    }

    [Fact]
    public void Snap_AfterSnap_BallStaysFullyInsideWorkArea()
    {
        BallPlacement placement = BallPlacementCalculator.Snap(new Point(1915, 1035), WorkArea, Ball);
        Point point = BallPlacementCalculator.ToTopLeft(placement, WorkArea, Ball);

        Assert.True(point.X >= WorkArea.Left);
        Assert.True(point.Y >= WorkArea.Top);
        Assert.True(point.X + Ball.Width <= WorkArea.Right);
        Assert.True(point.Y + Ball.Height <= WorkArea.Bottom);
    }
}
