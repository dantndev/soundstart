using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia;
using SkiaSharp;
using Avalonia.Skia;
using Avalonia.Threading;
using System.Collections.Generic;
using System.Linq;

namespace SpliceLocal.Controls
{
    public class WaveformControl : Control
    {
        public static readonly StyledProperty<float[]> WaveformDataProperty =
            AvaloniaProperty.Register<WaveformControl, float[]>(nameof(WaveformData));

        public float[] WaveformData
        {
            get => GetValue(WaveformDataProperty);
            set => SetValue(WaveformDataProperty, value);
        }

        static WaveformControl()
        {
            AffectsRender<WaveformControl>(WaveformDataProperty);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            var data = WaveformData;
            if (data == null || data.Length == 0) return;

            var bounds = Bounds;
            var width = bounds.Width;
            var height = bounds.Height;
            var mid = height / 2;

            // Simple drawing
            var pen = new Pen(Brushes.Cyan, 1);

            // We need to scale data to fit width
            double step = width / data.Length;

            for (int i = 0; i < data.Length; i++)
            {
                double x = i * step;
                double h = data[i] * mid; // Amplitude 0-1 scaled to half height

                context.DrawLine(pen, new Point(x, mid - h), new Point(x, mid + h));
            }
        }
    }
}
