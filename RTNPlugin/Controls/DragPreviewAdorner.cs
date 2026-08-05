using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace RTNPlugin.Controls
{
    /// <summary>
    /// Draws the same semi-transparent picked-up item used by the host plugin settings list.
    /// This stays inside the plugin so the example does not reference host WPF implementation assemblies.
    /// </summary>
    public sealed class DragPreviewAdorner : Adorner
    {
        private readonly VisualBrush _visualBrush;
        private readonly Size _previewSize;
        private readonly Point _grabOffset;
        private Point _position;

        public DragPreviewAdorner(UIElement adornedElement, UIElement previewElement, Point grabOffset) : base(adornedElement)
        {
            _visualBrush = new VisualBrush(previewElement);
            _previewSize = previewElement.RenderSize;
            _grabOffset = grabOffset;
            IsHitTestVisible = false;
        }

        public void UpdatePosition(Point position)
        {
            _position = position;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            Rect previewBounds = new(_position.X - _grabOffset.X, _position.Y - _grabOffset.Y, _previewSize.Width, _previewSize.Height);
            drawingContext.PushOpacity(0.62);
            drawingContext.DrawRoundedRectangle(_visualBrush, null, previewBounds, 10, 10);
            drawingContext.Pop();
        }
    }
}
