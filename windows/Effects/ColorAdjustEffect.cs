using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace KMO_LiveWallpaper.Effects
{
    /// <summary>
    /// Bộ lọc màu sắc phần cứng (GPU Pixel Shader 2.0) cho Nara Wallpaper trên Windows.
    /// Shader được biên dịch từ Effects/ColorAdjust.hlsl bằng fxc.exe thành Effects/ColorAdjust.ps.
    /// Tự động kiểm tra tài nguyên khi khởi động: nếu thiếu hoặc lỗi nạp, IsSupported = false
    /// để MediaElement luôn hiển thị video trực tiếp (Zero-Copy Direct Scanout), không bao giờ đen màn hình.
    /// </summary>
    public class ColorAdjustEffect : ShaderEffect
    {
        private static readonly PixelShader? _pixelShader;
        public static bool IsSupported { get; }

        static ColorAdjustEffect()
        {
            try
            {
                var uri = new Uri("pack://application:,,,/Effects/ColorAdjust.ps", UriKind.Absolute);
                var resourceInfo = System.Windows.Application.GetResourceStream(uri);
                if (resourceInfo?.Stream != null)
                {
                    using var stream = resourceInfo.Stream;
                    var shader = new PixelShader();
                    shader.SetStreamSource(stream);
                    shader.Freeze();
                    _pixelShader = shader;
                    IsSupported = true;
                    App.Log("[ColorAdjustEffect] Loaded compiled GPU pixel shader (ps_2_0) successfully.");
                }
                else
                {
                    IsSupported = false;
                    App.Log("[ColorAdjustEffect] ColorAdjust.ps resource not found; staying in Direct Scanout mode.");
                }
            }
            catch (Exception ex)
            {
                _pixelShader = null;
                IsSupported = false;
                App.Log($"[ColorAdjustEffect] Failed to load pixel shader: {ex.Message}");
            }
        }

        public ColorAdjustEffect()
        {
            if (_pixelShader != null)
            {
                PixelShader = _pixelShader;
                UpdateShaderValue(InputProperty);
                UpdateShaderValue(SaturationProperty);
                UpdateShaderValue(ContrastProperty);
            }
        }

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
