sampler2D input : register(s0);
float saturation : register(c0);
float contrast : register(c1);

float4 main(float2 uv : TEXCOORD) : COLOR
{
    float4 color = tex2D(input, uv);

    // Chỉnh độ rực rỡ (Saturation) theo hệ số sáng chuẩn Rec.709
    float luma = dot(color.rgb, float3(0.2126, 0.7152, 0.0722));
    float3 rgb = lerp(float3(luma, luma, luma), color.rgb, saturation);

    // Chỉnh độ tương phản (Contrast) quanh mốc trung tính 0.5
    rgb = (rgb - 0.5) * contrast + 0.5;

    // Giới hạn an toàn trong dải SDR [0, 1] và bảo toàn premultiplied alpha
    rgb = saturate(rgb);
    return float4(rgb * color.a, color.a);
}
