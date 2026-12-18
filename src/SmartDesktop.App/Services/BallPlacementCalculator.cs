using System.Windows;
using SmartDesktop.Core.Models;

namespace SmartDesktop.App.Services;

/// <summary>
/// 悬浮球停靠位置：停靠角 + 两个方向的相对位置（百分比）。
/// </summary>
/// <remarks>
/// <para>
/// 对应 DESIGN.md 5.2「多显示器时记录所在显示器的相对偏移（百分比），换分辨率后不跑偏」
/// 与 7.8「高 DPI / 多显示器缩放不一致 → 悬浮球按百分比记录位置」。
/// </para>
/// <para>
/// 百分比是"可用空间内的比例"：水平方向 = (左边距) / (工作区宽 - 球宽)，垂直方向同理。
/// 因此分辨率或缩放变化后，同一个百分比仍落在屏幕内同一相对位置。
/// </para>
/// <para>
/// 12 章 T-03：v1 限制在主显示器，所以本类型不记录显示器 id。
/// </para>
/// </remarks>
/// <param name="Corner">停靠角。</param>
/// <param name="PercentX">水平方向相对位置（0-1）。</param>
/// <param name="PercentY">垂直方向相对位置（0-1）。</param>
public sealed record BallPlacement(FloatingBallPosition Corner, double PercentX, double PercentY)
{
    /// <summary>默认位置：右下角，偏移 24px 对应的百分比由 <see cref="BallPlacementCalculator.FromSettings"/> 换算。</summary>
    public static BallPlacement Default => new(FloatingBallPosition.BottomRight, 0.02, 0.02);
}

/// <summary>
/// 悬浮球位置换算与吸附（纯逻辑，不做 IO，便于单测）。
/// </summary>
public static class BallPlacementCalculator
{
    /// <summary>由设置中的"停靠角 + 像素偏移"换算成百分比位置。</summary>
    /// <param name="settings">悬浮球设置。</param>
    /// <param name="workArea">主显示器工作区（设备无关像素）。</param>
    /// <param name="ballSize">悬浮球窗口尺寸。</param>
    /// <returns>百分比位置。</returns>
    public static BallPlacement FromSettings(FloatingBallSettings settings, Rect workArea, Size ballSize)
    {
        ArgumentNullException.ThrowIfNull(settings);

        double freeX = Math.Max(0, workArea.Width - ballSize.Width);
        double freeY = Math.Max(0, workArea.Height - ballSize.Height);

        double offsetX = Math.Clamp(settings.OffsetX, 0, freeX);
        double offsetY = Math.Clamp(settings.OffsetY, 0, freeY);

        double percentX = freeX <= 0 ? 0 : offsetX / freeX;
        double percentY = freeY <= 0 ? 0 : offsetY / freeY;

        return new BallPlacement(settings.Position, Clamp01(percentX), Clamp01(percentY));
    }

    /// <summary>把百分比位置换算成窗口左上角坐标。</summary>
    /// <param name="placement">百分比位置。</param>
    /// <param name="workArea">主显示器工作区。</param>
    /// <param name="ballSize">悬浮球窗口尺寸。</param>
    /// <returns>窗口左上角坐标（设备无关像素）。</returns>
    public static Point ToTopLeft(BallPlacement placement, Rect workArea, Size ballSize)
    {
        ArgumentNullException.ThrowIfNull(placement);

        double freeX = Math.Max(0, workArea.Width - ballSize.Width);
        double freeY = Math.Max(0, workArea.Height - ballSize.Height);

        double offsetX = Clamp01(placement.PercentX) * freeX;
        double offsetY = Clamp01(placement.PercentY) * freeY;

        bool isRight = placement.Corner is FloatingBallPosition.TopRight or FloatingBallPosition.BottomRight;
        bool isBottom = placement.Corner is FloatingBallPosition.BottomLeft or FloatingBallPosition.BottomRight;

        double x = isRight ? workArea.Right - ballSize.Width - offsetX : workArea.Left + offsetX;
        double y = isBottom ? workArea.Bottom - ballSize.Height - offsetY : workArea.Top + offsetY;

        return new Point(x, y);
    }

    /// <summary>把窗口左上角坐标换算成百分比位置（不吸附）。</summary>
    /// <param name="topLeft">窗口左上角坐标。</param>
    /// <param name="workArea">主显示器工作区。</param>
    /// <param name="ballSize">悬浮球窗口尺寸。</param>
    /// <returns>百分比位置；坐标超出工作区时先夹到工作区内。</returns>
    public static BallPlacement FromTopLeft(Point topLeft, Rect workArea, Size ballSize)
    {
        double freeX = Math.Max(0, workArea.Width - ballSize.Width);
        double freeY = Math.Max(0, workArea.Height - ballSize.Height);

        double left = Math.Clamp(topLeft.X - workArea.Left, 0, freeX);
        double top = Math.Clamp(topLeft.Y - workArea.Top, 0, freeY);

        (bool isRight, bool isBottom) = ResolveSides(left, top, workArea, ballSize);

        return new BallPlacement(
            ResolveCorner(isRight, isBottom),
            Clamp01(freeX <= 0 ? 0 : (isRight ? freeX - left : left) / freeX),
            Clamp01(freeY <= 0 ? 0 : (isBottom ? freeY - top : top) / freeY));
    }

    /// <summary>松手后吸附到最近的屏幕边缘（5.2）。</summary>
    /// <param name="topLeft">松手时窗口左上角坐标。</param>
    /// <param name="workArea">主显示器工作区。</param>
    /// <param name="ballSize">悬浮球窗口尺寸。</param>
    /// <returns>贴边后的百分比位置；沿边方向保持原相对位置。</returns>
    public static BallPlacement Snap(Point topLeft, Rect workArea, Size ballSize)
    {
        double freeX = Math.Max(0, workArea.Width - ballSize.Width);
        double freeY = Math.Max(0, workArea.Height - ballSize.Height);

        double left = Math.Clamp(topLeft.X - workArea.Left, 0, freeX);
        double top = Math.Clamp(topLeft.Y - workArea.Top, 0, freeY);

        double toLeft = left;
        double toRight = freeX - left;
        double toTop = top;
        double toBottom = freeY - top;

        double min = Math.Min(Math.Min(toLeft, toRight), Math.Min(toTop, toBottom));

        (bool isRight, bool isBottom) = ResolveSides(left, top, workArea, ballSize);

        // 百分比以"停靠角所在的那条边"为基准，与 ToTopLeft / ToSettings 的含义保持一致。
        double percentX = freeX <= 0 ? 0 : (isRight ? freeX - left : left) / freeX;
        double percentY = freeY <= 0 ? 0 : (isBottom ? freeY - top : top) / freeY;

        FloatingBallPosition corner;

        if (min == toLeft)
        {
            corner = isBottom ? FloatingBallPosition.BottomLeft : FloatingBallPosition.TopLeft;
            percentX = 0;
        }
        else if (min == toRight)
        {
            corner = isBottom ? FloatingBallPosition.BottomRight : FloatingBallPosition.TopRight;
            percentX = 0;
        }
        else if (min == toTop)
        {
            corner = isRight ? FloatingBallPosition.TopRight : FloatingBallPosition.TopLeft;
            percentY = 0;
        }
        else
        {
            corner = isRight ? FloatingBallPosition.BottomRight : FloatingBallPosition.BottomLeft;
            percentY = 0;
        }

        return new BallPlacement(corner, Clamp01(percentX), Clamp01(percentY));
    }

    /// <summary>把百分比位置写回设置结构（换算成停靠角 + 像素偏移）。</summary>
    /// <param name="placement">百分比位置。</param>
    /// <param name="current">当前设置，用于保留与位置无关的字段。</param>
    /// <param name="workArea">主显示器工作区。</param>
    /// <param name="ballSize">悬浮球窗口尺寸。</param>
    /// <returns>新的悬浮球设置。</returns>
    public static FloatingBallSettings ToSettings(BallPlacement placement, FloatingBallSettings current, Rect workArea, Size ballSize)
    {
        ArgumentNullException.ThrowIfNull(placement);
        ArgumentNullException.ThrowIfNull(current);

        Point topLeft = ToTopLeft(placement, workArea, ballSize);

        double freeX = Math.Max(0, workArea.Width - ballSize.Width);
        double freeY = Math.Max(0, workArea.Height - ballSize.Height);

        bool isRight = placement.Corner is FloatingBallPosition.TopRight or FloatingBallPosition.BottomRight;
        bool isBottom = placement.Corner is FloatingBallPosition.BottomLeft or FloatingBallPosition.BottomRight;

        double offsetX = isRight
            ? workArea.Right - ballSize.Width - topLeft.X
            : topLeft.X - workArea.Left;
        double offsetY = isBottom
            ? workArea.Bottom - ballSize.Height - topLeft.Y
            : topLeft.Y - workArea.Top;

        return current with
        {
            Position = placement.Corner,
            OffsetX = (int)Math.Round(Math.Clamp(offsetX, 0, freeX)),
            OffsetY = (int)Math.Round(Math.Clamp(offsetY, 0, freeY))
        };
    }

    private static (bool IsRight, bool IsBottom) ResolveSides(double left, double top, Rect workArea, Size ballSize)
    {
        // 用球心判断靠哪一侧：比"偏移量是否过半"更符合直觉，也不会受可用空间不对称影响。
        double centerX = left + (ballSize.Width / 2);
        double centerY = top + (ballSize.Height / 2);

        bool isRight = workArea.Width > 0 && centerX > workArea.Width / 2;
        bool isBottom = workArea.Height > 0 && centerY > workArea.Height / 2;

        return (isRight, isBottom);
    }

    private static FloatingBallPosition ResolveCorner(bool isRight, bool isBottom) => (isRight, isBottom) switch
    {
        (true, true) => FloatingBallPosition.BottomRight,
        (true, false) => FloatingBallPosition.TopRight,
        (false, true) => FloatingBallPosition.BottomLeft,
        _ => FloatingBallPosition.TopLeft
    };

    private static double Clamp01(double value) => double.IsNaN(value) ? 0 : Math.Clamp(value, 0, 1);
}
