namespace AudioFool.Visualizer;

/// <summary>
/// The visualizer's shaders, in HLSL for Direct3D 11. Warp and composite shaders are
/// written as MilkDrop 2's are ("shader_body { ... }", ret, uv, rad, ang, sampler_main,
/// GetBlur1, q1...): <see cref="Wrap"/> puts one inside the environment MilkDrop 2's
/// include.fx gives it. Compiled with backwards compatibility, Direct3D 9's
/// sampler and tex2D work as written (checked with Windows' d3dcompiler_47), so a
/// preset's own shader text could go through the same door later.
/// </summary>
internal static class MilkShaders
{
    /// <summary>The constants every warp and composite shader sees (<see cref="MilkConstants"/>).</summary>
    private const string Environment = """
        cbuffer _milk : register(b0)
        {
            float4 rand_frame;
            float4 rand_preset;
            float4 aspect;        // (aspectX, aspectY, 1/aspectX, 1/aspectY)
            float4 _time;         // (time, fps, frame, progress)
            float4 _bands;        // (bass, mid, treb, vol)
            float4 _bands_att;    // (bass_att, mid_att, treb_att, vol_att)
            float4 _blur1;        // (scale, bias) for GetBlur1
            float4 _blur2;
            float4 _blur3;
            float4 texsize;       // (width, height, 1/width, 1/height)
            float4 roam_cos;
            float4 roam_sin;
            float4 slow_roam_cos;
            float4 slow_roam_sin;
            float4 _echo;         // (gamma, echo_zoom, echo_alpha, echo_orient)
            float4 _filters;      // (brighten, darken, solarize, invert)
            float4 _misc;         // (decay this frame, wrap, weight, this frame in 60ths of a second)
            float4 _hue[4];       // hue_shader at the corners: top left, top right, bottom left, bottom right
            float4 _qa, _qb, _qc, _qd, _qe, _qf, _qg, _qh;
        };

        #define time _time.x
        #define fps _time.y
        #define frame _time.z
        #define progress _time.w
        #define bass _bands.x
        #define mid _bands.y
        #define treb _bands.z
        #define vol _bands.w
        #define bass_att _bands_att.x
        #define mid_att _bands_att.y
        #define treb_att _bands_att.z
        #define vol_att _bands_att.w
        #define q1 _qa.x
        #define q2 _qa.y
        #define q3 _qa.z
        #define q4 _qa.w
        #define q5 _qb.x
        #define q6 _qb.y
        #define q7 _qb.z
        #define q8 _qb.w
        #define q9 _qc.x
        #define q10 _qc.y
        #define q11 _qc.z
        #define q12 _qc.w
        #define q13 _qd.x
        #define q14 _qd.y
        #define q15 _qd.z
        #define q16 _qd.w
        #define q17 _qe.x
        #define q18 _qe.y
        #define q19 _qe.z
        #define q20 _qe.w
        #define q21 _qf.x
        #define q22 _qf.y
        #define q23 _qf.z
        #define q24 _qf.w
        #define q25 _qg.x
        #define q26 _qg.y
        #define q27 _qg.z
        #define q28 _qg.w
        #define q29 _qh.x
        #define q30 _qh.y
        #define q31 _qh.z
        #define q32 _qh.w
        #define _decay _misc.x
        #define _frames _misc.w
        #define M_PI 3.14159265359
        #define M_PI_2 6.28318530718
        #define M_INV_PI_2 0.159154943091895

        sampler2D sampler_main;
        sampler2D sampler_fw_main;
        sampler2D sampler_fc_main;
        sampler2D sampler_pw_main;
        sampler2D sampler_pc_main;
        sampler2D sampler_blur1;
        sampler2D sampler_blur2;
        sampler2D sampler_blur3;
        sampler2D sampler_noise_lq;
        sampler2D sampler_noise_lq_lite;
        sampler2D sampler_noise_mq;
        sampler2D sampler_noise_hq;
        sampler2D sampler_pw_noise_lq;
        sampler3D sampler_noisevol_lq;
        sampler3D sampler_noisevol_hq;

        #define tex2d tex2D
        #define tex3d tex3D
        #define GetMain(uv) (tex2D(sampler_main, uv).xyz)
        #define GetPixel(uv) (tex2D(sampler_main, uv).xyz)
        #define GetBlur1(uv) (tex2D(sampler_blur1, uv).xyz * _blur1.x + _blur1.y)
        #define GetBlur2(uv) (tex2D(sampler_blur2, uv).xyz * _blur2.x + _blur2.y)
        #define GetBlur3(uv) (tex2D(sampler_blur3, uv).xyz * _blur3.x + _blur3.y)
        #define lum(x) (dot(x, float3(0.32, 0.49, 0.29)))

        """;

    /// <summary>MilkDrop's warp without a warp shader: the last frame where the grid says, faded by decay.</summary>
    public const string DefaultWarp = """
        shader_body
        {
            ret = tex2D(sampler_main, uv).xyz * _misc.x;
        }
        """;

    /// <summary>
    /// MilkDrop's composite without a comp shader (ShowToUser_NoShaders): the echo
    /// laid over the picture, the gamma, then brighten, darken, solarize and invert.
    /// </summary>
    public const string DefaultComp = """
        shader_body
        {
            float2 echo_uv = (uv - 0.5) / max(_echo.y, 0.001) + 0.5;
            if (fmod(_echo.w, 2) >= 1) echo_uv.x = 1 - echo_uv.x;
            if (_echo.w >= 2) echo_uv.y = 1 - echo_uv.y;
            ret = lerp(tex2D(sampler_main, uv).xyz, tex2D(sampler_main, echo_uv).xyz, saturate(_echo.z));
            ret = saturate(ret * _echo.x);
            if (_filters.x > 0.5) ret = 1 - (1 - ret) * (1 - ret);
            if (_filters.y > 0.5) ret = ret * ret;
            if (_filters.z > 0.5) ret = 2 * ret * (1 - ret);
            if (_filters.w > 0.5) ret = 1 - ret;
        }
        """;

    /// <summary>
    /// A MilkDrop 2 shader made whole: the environment, what the text declares before
    /// shader_body, then the body inside the pixel shader MilkDrop gives it. A warp's
    /// result is held to 0 to 1, as MilkDrop's 8-bit picture held it: the picture is
    /// kept in floating point here, and without the ceiling bright trails would pile up
    /// past white and stay there.
    /// <paramref name="warp"/>: the grid's per-point values; otherwise the composite's,
    /// worked out per pixel. The result's alpha is the shader's weight (a change of
    /// scene draws the leaving one under the new one).
    /// </summary>
    public static string Wrap(string text, bool warp)
    {
        var at = text.IndexOf("shader_body", StringComparison.Ordinal);
        var open = at < 0 ? -1 : text.IndexOf('{', at);
        var close = text.LastIndexOf('}');
        if (at < 0 || open < 0 || close < open)
            throw new FormatException("No shader_body { ... } in the shader.");

        var declarations = text[..at];
        var body = text[(open + 1)..close];

        var input = warp
            ? """
              struct _In { float4 pos : SV_Position; float4 diffuse : COLOR; float4 uv : TEXCOORD0; float2 rad_ang : TEXCOORD1; };
              """
            : """
              struct _In { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
              """;

        var locals = warp
            ? """
                  float2 uv = _i.uv.xy;
                  float2 uv_orig = _i.uv.zw;
                  float rad = _i.rad_ang.x;
                  float ang = _i.rad_ang.y;
                  float3 hue_shader = _i.diffuse.xyz;
                  float _weight = _i.diffuse.w;
              """
            : """
                  float2 uv = _i.uv;
                  float2 uv_orig = _i.uv;
                  float2 _m = (uv * 2 - 1) * aspect.xy;
                  float rad = length(_m) / length(aspect.xy);
                  float ang = atan2(_m.y, _m.x);
                  if (ang < 0) ang += 6.28318530718;
                  float3 hue_shader = lerp(lerp(_hue[0], _hue[1], uv.x), lerp(_hue[2], _hue[3], uv.x), uv.y).xyz;
                  float _weight = _misc.z;
              """;

        return $$"""
            {{Environment}}
            {{input}}
            {{declarations}}
            float4 PS(_In _i) : SV_Target
            {
                float3 ret = 0;
            {{locals}}
                {
            {{body}}
                }
                return float4({{(warp ? "saturate(ret)" : "ret")}}, _weight);
            }
            """;
    }

    /// <summary>The grid: its points, where they read the last frame, and their rad and ang.</summary>
    public const string WarpVertex = """
        cbuffer _draw : register(b1) { float4 _weight; };
        struct _In { float2 pos : POSITION; float4 uv : TEXCOORD0; float2 rad_ang : TEXCOORD1; };
        struct _Out { float4 pos : SV_Position; float4 diffuse : COLOR; float4 uv : TEXCOORD0; float2 rad_ang : TEXCOORD1; };
        _Out VS(_In i)
        {
            _Out o;
            o.pos = float4(i.pos, 0, 1);
            o.diffuse = float4(1, 1, 1, _weight.x);
            o.uv = i.uv;
            o.rad_ang = i.rad_ang;
            return o;
        }
        """;

    /// <summary>One triangle over the whole target, its uv 0 to 1 across it (top left 0, 0).</summary>
    public const string FullVertex = """
        struct _Out { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
        _Out VS(uint id : SV_VertexID)
        {
            float2 p = float2((id << 1) & 2, id & 2);
            _Out o;
            o.pos = float4(p * float2(2, -2) + float2(-1, 1), 0, 1);
            o.uv = p;
            return o;
        }
        """;

    /// <summary>Waves, shapes and borders: a colour each, lines softened over their last pixel.</summary>
    public const string Draw = """
        struct _In { float2 pos : POSITION; float4 colour : COLOR; float2 stroke : TEXCOORD0; };
        struct _Out { float4 pos : SV_Position; float4 colour : COLOR; float2 stroke : TEXCOORD0; };
        _Out VS(_In i)
        {
            _Out o;
            o.pos = float4(i.pos, 0, 1);
            o.colour = i.colour;
            o.stroke = i.stroke;
            return o;
        }
        float4 PS(_Out i) : SV_Target
        {
            float edge = saturate((1 - abs(i.stroke.x)) * i.stroke.y);
            return float4(i.colour.rgb, i.colour.a * edge);
        }
        """;

    /// <summary>
    /// One pass of a blur level, across or down (a 9-tap Gaussian in five reads). The
    /// first pass of a level puts the value into the level's range
    /// (MilkDrop's b1n..b3x), which GetBlur1..3 take out again.
    /// </summary>
    public const string Blur = """
        Texture2D _src : register(t0);
        SamplerState _smp : register(s0);
        cbuffer _blur : register(b2) { float4 _step; float4 _range; };   // step: (dx, dy, encode?, 0); range: (in scale, in bias, out min, 1 / (out max - out min))
        struct _In { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
        float4 PS(_In i) : SV_Target
        {
            float2 d = _step.xy;
            float3 s = _src.Sample(_smp, i.uv).xyz * 0.2270270270
                     + (_src.Sample(_smp, i.uv + d * 1.3846153846).xyz + _src.Sample(_smp, i.uv - d * 1.3846153846).xyz) * 0.3162162162
                     + (_src.Sample(_smp, i.uv + d * 3.2307692308).xyz + _src.Sample(_smp, i.uv - d * 3.2307692308).xyz) * 0.0702702703;
            if (_step.z > 0.5)
                s = saturate((s * _range.x + _range.y - _range.z) * _range.w);
            return float4(s, 1);
        }
        """;

    /// <summary>A picture copied over, stretched to fit: the trails kept when the window changes size.</summary>
    public const string Copy = """
        Texture2D _src : register(t0);
        SamplerState _smp : register(s0);
        struct _In { float4 pos : SV_Position; float2 uv : TEXCOORD0; };
        float4 PS(_In i) : SV_Target { return float4(_src.Sample(_smp, i.uv).xyz, 1); }
        """;
}
