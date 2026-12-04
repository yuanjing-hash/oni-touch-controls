using System;

namespace OniTouchControls
{
    internal struct TouchDockBounds
    {
        private readonly float left;
        private readonly float bottom;
        private readonly float right;
        private readonly float top;

        internal TouchDockBounds(float viewportWidth, float viewportHeight, float dockWidth, float dockHeight, float margin)
        {
            float halfWidth = viewportWidth * 0.5f;
            float halfHeight = viewportHeight * 0.5f;
            float horizontalMargin = Math.Min(margin, Math.Max(0f, viewportWidth - dockWidth) * 0.5f);
            float verticalMargin = Math.Min(margin, Math.Max(0f, viewportHeight - dockHeight) * 0.5f);
            left = -halfWidth + horizontalMargin;
            bottom = -halfHeight + verticalMargin + dockHeight;
            right = Math.Max(left, halfWidth - horizontalMargin - dockWidth);
            top = halfHeight - verticalMargin;
            bottom = Math.Min(bottom, top);
        }

        internal TouchPoint Position(float fractionX, float fractionY)
        {
            return new TouchPoint(left + (right - left) * fractionX, bottom + (top - bottom) * fractionY);
        }

        internal TouchPoint Fraction(TouchPoint position)
        {
            return new TouchPoint(Fraction(position.X, left, right), Fraction(position.Y, bottom, top));
        }

        private static float Fraction(float position, float min, float max)
        {
            return min == max ? 0.5f : Math.Max(0f, Math.Min(1f, (position - min) / (max - min)));
        }
    }
}
