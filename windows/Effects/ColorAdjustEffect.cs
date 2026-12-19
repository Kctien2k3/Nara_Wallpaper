using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace KMO_LiveWallpaper.Effects
{
    /// <summary>
    /// Bộ lọc màu sắc phần cứng (GPU Shader Model 2.0) cho Nara Wallpaper trên Windows.
    /// Lưu ý: PixelShader bytecode phải được biên dịch bằng fxc.exe trên Windows SDK trước khi bật.
    /// Khi chưa có tệp .ps đã biên dịch chính thức, IsSupported = false để MediaElement luôn hiển thị
    /// video trực tiếp sắc nét (Zero-Copy Direct Scanout), tránh hoàn toàn lỗi màn hình đen.
    /// </summary>
    public class ColorAdjustEffect : ShaderEffect
    {
        public static bool IsSupported { get; } = false;

        public System.Windows.Media.Brush Input
        {
            get => (System.Windows.Media.Brush)GetValue(InputProperty);
            set => SetValue(InputProperty, value);
        }

        public static readonly DependencyProperty InputProperty =
            RegisterPixelShaderSamplerProperty(nameof(Input), typeof(ColorAdjustEffect), 0);

        public double Saturation
        {
            get => (double)GetValue(SaturationProperty);
            set => SetValue(SaturationProperty, value);
        }

        public static readonly DependencyProperty SaturationProperty =
            DependencyProperty.Register(nameof(Saturation), typeof(double), typeof(ColorAdjustEffect),
                new UIPropertyMetadata(1.0, PixelShaderConstantCallback(0)));

        public double Contrast
        {
            get => (double)GetValue(ContrastProperty);
            set => SetValue(ContrastProperty, value);
        }

        public static readonly DependencyProperty ContrastProperty =
            DependencyProperty.Register(nameof(Contrast), typeof(double), typeof(ColorAdjustEffect),
                new UIPropertyMetadata(1.0, PixelShaderConstantCallback(1)));
    }
}
