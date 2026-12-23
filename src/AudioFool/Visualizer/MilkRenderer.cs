using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using AudioFool.Core.Visualizer;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.Direct3D11.Shader;
using Vortice.DXGI;
using Vortice.Mathematics;
using MapFlags = Vortice.Direct3D11.MapFlags;

namespace AudioFool.Visualizer;

/// <summary>The constants the warp and composite shaders see (MilkShaders' cbuffer _milk), in its order.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct MilkConstants
{
    public Vector4 RandFrame, RandPreset, Aspect, Time, Bands, BandsAtt, Blur1, Blur2, Blur3, TexSize;
    public Vector4 RoamCos, RoamSin, SlowRoamCos, SlowRoamSin, Echo, Filters, Misc;
    public Vector4 Hue0, Hue1, Hue2, Hue3;
    public Vector4 Qa, Qb, Qc, Qd, Qe, Qf, Qg, Qh;
}

/// <summary>A graphics device went away (a driver update, a GPU reset): everything must be made again.</summary>
public sealed class DeviceLostException(string message) : Exception(message);

/// <summary>
/// Draws a <see cref="MilkFrame"/> the way MilkDrop 2 does, with Direct3D 11:
/// <list type="number">
/// <item>the warp: the last frame drawn back through the grid, faded (a warp shader, MilkDrop's own or the scene's);</item>
/// <item>the frame's waves, shapes and borders on top;</item>
/// <item>the blur levels, when a shader reads them;</item>
/// <item>the composite: the picture to the screen (a comp shader, MilkDrop's own or the scene's).</item>
/// </list>
/// The picture between frames is kept in floating point, so trails fade smoothly
/// to black rather than sticking at a last shade. Into a window's swap chain
/// (<see cref="AttachWindow"/>) or, for ThemeLab, an off-screen picture
/// (<see cref="UseOffscreen"/>). One thread only: the one that made it.
/// </summary>
public sealed class MilkRenderer : IDisposable
{
    private const int DrawStride = MilkGeometry.Floats * sizeof(float);
    private const int WarpFloats = 8;
    private const int WarpStride = WarpFloats * sizeof(float);
    private const Format PictureFormat = Format.R16G16B16A16_Float;
    private const Format TargetFormat = Format.B8G8R8A8_UNorm;

    private readonly ID3D11Device _device;
    private readonly ID3D11DeviceContext _context;
    private readonly ConcurrentDictionary<(string Text, bool Warp), Lazy<Compiled?>> _shaders = new();
    private readonly Random _random = new();
    private readonly Vector4 _randPreset;
    private readonly float[] _warpVertices;
    private readonly int _indexCount;

    private readonly ID3D11VertexShader _warpVertex;
    private readonly ID3D11InputLayout _warpLayout;
    private readonly ID3D11VertexShader _fullVertex;
    private readonly ID3D11VertexShader _drawVertex;
    private readonly ID3D11PixelShader _drawPixel;
    private readonly ID3D11InputLayout _drawLayout;
    private readonly ID3D11PixelShader _blurPixel;
    private readonly ID3D11PixelShader _copyPixel;
    private readonly ID3D11Buffer _warpBuffer;
    private readonly ID3D11Buffer _indexBuffer;
    private readonly ID3D11Buffer _drawBuffer;
    private readonly int _drawCapacity;
    private readonly ID3D11Buffer _milkBuffer;
    private readonly ID3D11Buffer _weightBuffer;
    private readonly ID3D11Buffer _blurBuffer;
    private readonly ID3D11SamplerState _linearWrap;
    private readonly ID3D11SamplerState _linearClamp;
    private readonly ID3D11SamplerState _pointWrap;
    private readonly ID3D11SamplerState _pointClamp;
    private readonly ID3D11BlendState _opaque;
    private readonly ID3D11BlendState _alpha;
    private readonly ID3D11BlendState _additive;
    private readonly ID3D11RasterizerState _rasterizer;
    private readonly Picture _noise;

    private IDXGISwapChain1? _swapChain;
    private IntPtr _frameWait;
    private ID3D11Texture2D? _targetTexture;
    private ID3D11RenderTargetView? _target;
    private ID3D11Texture2D? _staging;
    private Picture? _current;
    private Picture? _next;
    private readonly Picture?[] _blur = new Picture?[3];
    private readonly Picture?[] _blurTemp = new Picture?[3];
    private MilkConstants _constants;
    private Task _preparing = Task.CompletedTask;
    private volatile bool _disposing;

    private MilkRenderer(ID3D11Device device, ID3D11DeviceContext context, string adapter, FeatureLevel level, int gridVertices, int[] triangles)
    {
        _device = device;
        _context = context;
        Adapter = adapter;
        Level = level;

        var warpVertex = CompileBytes(MilkShaders.WarpVertex, "VS", "vs_4_0");
        _warpVertex = device.CreateVertexShader(warpVertex.Span);
        _warpLayout = device.CreateInputLayout(
        [
            new InputElementDescription("POSITION", 0, Format.R32G32_Float, 0, 0),
            new InputElementDescription("TEXCOORD", 0, Format.R32G32B32A32_Float, 8, 0),
            new InputElementDescription("TEXCOORD", 1, Format.R32G32_Float, 24, 0),
        ], warpVertex.Span);
        _fullVertex = device.CreateVertexShader(CompileBytes(MilkShaders.FullVertex, "VS", "vs_4_0").Span);
        var drawVertex = CompileBytes(MilkShaders.Draw, "VS", "vs_4_0");
        _drawVertex = device.CreateVertexShader(drawVertex.Span);
        _drawPixel = device.CreatePixelShader(CompileBytes(MilkShaders.Draw, "PS", "ps_4_0").Span);
        _drawLayout = device.CreateInputLayout(
        [
            new InputElementDescription("POSITION", 0, Format.R32G32_Float, 0, 0),
            new InputElementDescription("COLOR", 0, Format.R32G32B32A32_Float, 8, 0),
            new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 24, 0),
        ], drawVertex.Span);
        _blurPixel = device.CreatePixelShader(CompileBytes(MilkShaders.Blur, "PS", "ps_4_0").Span);
        _copyPixel = device.CreatePixelShader(CompileBytes(MilkShaders.Copy, "PS", "ps_4_0").Span);

        _warpVertices = new float[gridVertices * WarpFloats];
        _warpBuffer = device.CreateBuffer((uint)(_warpVertices.Length * sizeof(float)), BindFlags.VertexBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write);
        _indexBuffer = device.CreateBuffer(triangles, BindFlags.IndexBuffer);
        _indexCount = triangles.Length;
        _drawCapacity = 96 * 1024;
        _drawBuffer = device.CreateBuffer((uint)(_drawCapacity * DrawStride), BindFlags.VertexBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write);
        _milkBuffer = device.CreateBuffer((uint)Marshal.SizeOf<MilkConstants>(), BindFlags.ConstantBuffer);
        _weightBuffer = device.CreateBuffer(16, BindFlags.ConstantBuffer);
        _blurBuffer = device.CreateBuffer(32, BindFlags.ConstantBuffer);

        _linearWrap = device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Wrap, 0, 1, ComparisonFunction.Never, 0, float.MaxValue));
        _linearClamp = device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Clamp, 0, 1, ComparisonFunction.Never, 0, float.MaxValue));
        _pointWrap = device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipPoint, TextureAddressMode.Wrap, 0, 1, ComparisonFunction.Never, 0, float.MaxValue));
        _pointClamp = device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipPoint, TextureAddressMode.Clamp, 0, 1, ComparisonFunction.Never, 0, float.MaxValue));
        _opaque = device.CreateBlendState(BlendDescription.Opaque);
        _alpha = device.CreateBlendState(BlendDescription.NonPremultiplied);
        _additive = device.CreateBlendState(Additive());
        _rasterizer = device.CreateRasterizerState(RasterizerDescription.CullNone);
        _noise = Noise();
        _randPreset = new Vector4(_random.NextSingle(), _random.NextSingle(), _random.NextSingle(), _random.NextSingle());
    }

    private readonly List<string> _shaderErrors = [];

    /// <summary>Shaders that wouldn't compile (each then drawn as MilkDrop's own), for ThemeLab and the log.</summary>
    public IReadOnlyList<string> ShaderErrors
    {
        get
        {
            lock (_shaderErrors)
                return [.. _shaderErrors];
        }
    }

    /// <summary>The GPU it draws on, as Windows names it, and the feature level it got.</summary>
    public string Adapter { get; }
    public FeatureLevel Level { get; }

    public int Width { get; private set; }
    public int Height { get; private set; }

    /// <summary>
    /// A device on the GPU Windows gives AudioFool, or Windows' software renderer if
    /// there is none to be had, for a grid of <paramref name="grid"/>'s size.
    /// </summary>
    public static MilkRenderer Create(WarpGrid grid)
    {
        FeatureLevel[] levels = [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0];
        var result = D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, levels,
            out ID3D11Device? device, out FeatureLevel level, out ID3D11DeviceContext? context);
        var software = false;
        if (result.Failure || device is null || context is null)
        {
            result = D3D11.D3D11CreateDevice(null, DriverType.Warp, DeviceCreationFlags.BgraSupport, levels,
                out device, out level, out context);
            if (result.Failure || device is null || context is null)
                throw new InvalidOperationException($"No Direct3D 11 device, not even Windows' software one (0x{result.Code:X8}).");
            software = true;
        }

        string adapter;
        using (var dxgi = device.QueryInterface<IDXGIDevice>())
        using (var physical = dxgi.GetAdapter())
            adapter = physical.Description.Description + (software ? " (software)" : "");

        return new MilkRenderer(device, context, adapter, level, grid.VertexCount, grid.Triangles());
    }

    // ------------------------------------------------------------ targets

    /// <summary>Draws into <paramref name="hwnd"/>, vsync-paced, a frame held at most.</summary>
    public void AttachWindow(IntPtr hwnd, int width, int height)
    {
        using var dxgi = _device.QueryInterface<IDXGIDevice>();
        using var adapter = dxgi.GetAdapter();
        using var factory = adapter.GetParent<IDXGIFactory2>();
        var description = new SwapChainDescription1
        {
            Width = (uint)Math.Max(1, width),
            Height = (uint)Math.Max(1, height),
            Format = TargetFormat,
            SampleDescription = new SampleDescription(1, 0),
            BufferUsage = Usage.RenderTargetOutput,
            BufferCount = 2,
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipDiscard,
            AlphaMode = AlphaMode.Ignore,
            Flags = SwapChainFlags.FrameLatencyWaitableObject,
        };
        _swapChain = factory.CreateSwapChainForHwnd(_device, hwnd, description, null, null);
        factory.MakeWindowAssociation(hwnd, WindowAssociationFlags.IgnoreAll);
        using (var latency = _swapChain.QueryInterface<IDXGISwapChain2>())
        {
            latency.MaximumFrameLatency = 1;
            _frameWait = latency.FrameLatencyWaitableObject;
        }

        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        _targetTexture = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        _target = _device.CreateRenderTargetView(_targetTexture);
    }

    /// <summary>Draws into a picture of its own, read with <see cref="ReadPixels"/>: no window.</summary>
    public void UseOffscreen(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        _targetTexture = _device.CreateTexture2D(new Texture2DDescription(TargetFormat, (uint)Width, (uint)Height, 1, 1, BindFlags.RenderTarget));
        _target = _device.CreateRenderTargetView(_targetTexture);
    }

    /// <summary>The window's new size: the swap chain follows, the picture is stretched to it.</summary>
    public void Resize(int width, int height)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        if (width == Width && height == Height)
            return;

        Width = width;
        Height = height;
        _target?.Dispose();
        _targetTexture?.Dispose();
        _staging?.Dispose();
        _staging = null;
        if (_swapChain is not null)
        {
            // Nothing may still hold the old buffers.
            _context.ClearState();
            _context.Flush();
            _swapChain.ResizeBuffers(0, (uint)width, (uint)height, Format.Unknown, SwapChainFlags.FrameLatencyWaitableObject).CheckError();
            _targetTexture = _swapChain.GetBuffer<ID3D11Texture2D>(0);
        }
        else
        {
            _targetTexture = _device.CreateTexture2D(new Texture2DDescription(TargetFormat, (uint)width, (uint)height, 1, 1, BindFlags.RenderTarget));
        }
        _target = _device.CreateRenderTargetView(_targetTexture);
    }

    /// <summary>Waits until the screen can take a new frame (vsync); false after the time given.</summary>
    public bool WaitForFrame(int milliseconds) =>
        _frameWait == IntPtr.Zero || WaitForSingleObjectEx(_frameWait, (uint)milliseconds, true) == 0;

    /// <summary>Shows the frame drawn; a lost device throws <see cref="DeviceLostException"/>.</summary>
    public void Present()
    {
        if (_swapChain is null)
            return;
        var result = _swapChain.Present(1, PresentFlags.None);
        if (result.Code is unchecked((int)0x887A0005) or unchecked((int)0x887A0007))
            throw new DeviceLostException($"the graphics device went away (0x{result.Code:X8})");
    }

    // ------------------------------------------------------------ a frame

    /// <summary>One frame: warp, shapes and waves, blur, composite, into the target.</summary>
    public void Render(MilkFrame frame)
    {
        if (_target is null)
            throw new InvalidOperationException("No target to draw into.");

        EnsurePictures();
        var current = _current!;
        var next = _next!;
        var scene = Compile(frame.CompShader ?? MilkShaders.DefaultComp, warp: false) ?? Compile(MilkShaders.DefaultComp, warp: false)!;
        var leaving = frame.BlendsComposite
            ? Compile(frame.LeavingCompShader ?? MilkShaders.DefaultComp, warp: false) ?? Compile(MilkShaders.DefaultComp, warp: false)
            : null;
        var warp = Compile(frame.WarpShader ?? MilkShaders.DefaultWarp, warp: true) ?? Compile(MilkShaders.DefaultWarp, warp: true)!;
        var leavingWarp = frame.BlendsWarp
            ? Compile(frame.LeavingWarpShader ?? MilkShaders.DefaultWarp, warp: true) ?? Compile(MilkShaders.DefaultWarp, warp: true)
            : null;

        _context.RSSetState(_rasterizer);

        // 1. The warp, into the next picture; the leaving scene's under the new one's during a change.
        UploadGrid(frame.Grid);
        _context.OMSetRenderTargets(next.Target);
        _context.RSSetViewport(new Viewport(next.Width, next.Height));
        _context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        _context.IASetInputLayout(_warpLayout);
        _context.IASetVertexBuffer(0, _warpBuffer, (uint)WarpStride, 0);
        _context.IASetIndexBuffer(_indexBuffer, Format.R32_UInt, 0);
        _context.VSSetShader(_warpVertex);
        _context.VSSetConstantBuffer(1, _weightBuffer);
        if (leavingWarp is not null)
        {
            SetConstants(frame, frame.LeavingValues, weight: 1);
            Warp(leavingWarp, current, frame.LeavingValues.Wrap, _opaque, weight: 1);
            SetConstants(frame, frame.SceneValues, weight: 1);
            Warp(warp, current, frame.SceneValues.Wrap, _alpha, weight: (float)frame.Blend);
        }
        else
        {
            SetConstants(frame, frame.Values, weight: 1);
            Warp(warp, current, frame.Values.Wrap, _opaque, weight: 1);
        }

        // 2. The waves, shapes and borders on top.
        DrawGeometry(frame.Geometry);

        // 3. The blur levels the composites read, and the warps next frame.
        var blurLevels = Math.Max(Math.Max(scene.BlurLevels, leaving?.BlurLevels ?? 0), Math.Max(warp.BlurLevels, leavingWarp?.BlurLevels ?? 0));
        if (blurLevels > 0)
            Blur(next, blurLevels, frame.Values);

        // 4. The composite, the leaving scene's under the new one's during a change.
        _context.OMSetRenderTargets(_target);
        _context.RSSetViewport(new Viewport(Width, Height));
        _context.IASetInputLayout(null);
        _context.VSSetShader(_fullVertex);
        if (leaving is not null)
        {
            SetConstants(frame, frame.LeavingValues, weight: 1);
            Composite(leaving, next, frame.LeavingValues.Wrap, _opaque);
            SetConstants(frame, frame.SceneValues, weight: (float)frame.Blend);
            Composite(scene, next, frame.SceneValues.Wrap, _alpha);
        }
        else
        {
            SetConstants(frame, frame.Values, weight: 1);
            Composite(scene, next, frame.Values.Wrap, _opaque);
        }

        (_current, _next) = (next, current);
    }

    private void Warp(Compiled shader, Picture picture, bool wrap, ID3D11BlendState blend, float weight)
    {
        _context.OMSetBlendState(blend);
        SetWeight(weight);
        Bind(shader, picture, wrap);
        _context.PSSetConstantBuffer(0, _milkBuffer);
        _context.DrawIndexed((uint)_indexCount, 0, 0);
        Unbind(shader);
    }

    private void Composite(Compiled shader, Picture picture, bool wrap, ID3D11BlendState blend)
    {
        _context.OMSetBlendState(blend);
        Bind(shader, picture, wrap);
        _context.PSSetConstantBuffer(0, _milkBuffer);
        _context.Draw(3, 0);
        Unbind(shader);
    }

    private void DrawGeometry(MilkGeometry geometry)
    {
        var blend = Math.Min(geometry.BlendCount, _drawCapacity);
        var additive = Math.Min(geometry.AdditiveCount, _drawCapacity - blend);
        if (blend + additive == 0)
            return;

        var mapped = _context.Map(_drawBuffer, MapMode.WriteDiscard, MapFlags.None);
        Marshal.Copy(geometry.Blend, 0, mapped.DataPointer, blend * MilkGeometry.Floats);
        Marshal.Copy(geometry.Additive, 0, mapped.DataPointer + blend * DrawStride, additive * MilkGeometry.Floats);
        _context.Unmap(_drawBuffer);

        _context.IASetInputLayout(_drawLayout);
        _context.IASetVertexBuffer(0, _drawBuffer, (uint)DrawStride, 0);
        _context.VSSetShader(_drawVertex);
        _context.PSSetShader(_drawPixel);
        if (blend > 0)
        {
            _context.OMSetBlendState(_alpha);
            _context.Draw((uint)(blend - blend % 3), 0);
        }
        if (additive > 0)
        {
            _context.OMSetBlendState(_additive);
            _context.Draw((uint)(additive - additive % 3), (uint)blend);
        }
    }

    /// <summary>MilkDrop 2's blur levels: half, a quarter and an eighth the size, each blurred across then down.</summary>
    private void Blur(Picture source, int levels, MilkValues values)
    {
        _context.IASetInputLayout(null);
        _context.VSSetShader(_fullVertex);
        _context.PSSetShader(_blurPixel);
        _context.PSSetConstantBuffer(2, _blurBuffer);
        _context.PSSetSampler(0, _linearClamp);
        _context.OMSetBlendState(_opaque);

        double inScale = 1, inBias = 0;
        var from = source;
        for (var level = 0; level < levels; level++)
        {
            var (min, max) = level switch
            {
                0 => (values.B1n, values.B1x),
                1 => (values.B2n, values.B2x),
                _ => (values.B3n, values.B3x),
            };
            var range = Math.Max(max - min, 1e-4);
            var temp = _blurTemp[level]!;
            var target = _blur[level]!;

            // Across, into the level's range.
            SetBlur(1f / from.Width, 0, encode: true, (float)inScale, (float)inBias, (float)min, (float)(1 / range));
            Pass(from, temp);
            // Down.
            SetBlur(0, 1f / temp.Height, encode: false, 1, 0, 0, 1);
            Pass(temp, target);

            inScale = range;
            inBias = min;
            from = target;
        }

        void Pass(Picture input, Picture output)
        {
            _context.OMSetRenderTargets(output.Target);
            _context.RSSetViewport(new Viewport(output.Width, output.Height));
            _context.PSSetShaderResource(0, input.View);
            _context.Draw(3, 0);
            _context.PSSetShaderResource(0, null!);
        }
    }

    // ------------------------------------------------------------ shaders

    /// <summary>A pixel shader and what it reads, by MilkDrop's sampler names.</summary>
    private sealed class Compiled
    {
        public Compiled(ID3D11PixelShader shader, (uint Texture, uint Sampler, string Name)[] samplers)
        {
            Shader = shader;
            Samplers = samplers;
            foreach (var (_, _, name) in samplers)
                BlurLevels = Math.Max(BlurLevels, name switch
                {
                    "sampler_blur3" => 3,
                    "sampler_blur2" => 2,
                    "sampler_blur1" => 1,
                    _ => 0,
                });
        }

        public ID3D11PixelShader Shader { get; }

        /// <summary>
        /// Each sampler it reads, with its texture's slot and its sampler's. The two
        /// can differ: the compiler numbers textures and samplers apart, by first use.
        /// </summary>
        public (uint Texture, uint Sampler, string Name)[] Samplers { get; }

        /// <summary>The highest blur level it reads, 0 to 3.</summary>
        public int BlurLevels { get; }
    }

    /// <summary>
    /// Compiles these scenes' shaders ahead, on another thread (a Direct3D 11 device
    /// makes shaders for any thread), so a scene's first frame doesn't wait for its own.
    /// </summary>
    public void Prepare(IEnumerable<Scene> scenes)
    {
        var shaders = scenes.SelectMany(s => new[] { (Text: s.WarpShader, Warp: true), (Text: s.CompShader, Warp: false) })
            .Where(s => s.Text is not null).Distinct().ToArray();
        _preparing = Task.Run(() =>
        {
            foreach (var (text, warp) in shaders)
            {
                if (_disposing)
                    return;
                Compile(text!, warp);
            }
        });
    }

    /// <summary>A warp or comp shader in MilkDrop 2's form, compiled once; null (and logged) if it won't compile.</summary>
    private Compiled? Compile(string text, bool warp) =>
        _shaders.TryGetValue((text, warp), out var known)
            ? known.Value
            : _shaders.GetOrAdd((text, warp), key => new Lazy<Compiled?>(() => CompileNew(key.Text, key.Warp))).Value;

    private Compiled? CompileNew(string text, bool warp)
    {
        Compiled? compiled = null;
        try
        {
            var bytes = Compiler.Compile(MilkShaders.Wrap(text, warp), "PS", warp ? "warp" : "comp", "ps_4_0",
                ShaderFlags.EnableBackwardsCompatibility | ShaderFlags.OptimizationLevel3);
            using var reflection = Compiler.Reflect<ID3D11ShaderReflection>(bytes.Span);
            var textures = new Dictionary<string, uint>();
            var samplers = new Dictionary<string, uint>();
            for (uint i = 0; i < reflection.Description.BoundResources; i++)
            {
                var resource = reflection.GetResourceBindingDescription(i);
                if (resource.Type == ShaderInputType.Texture)
                    textures[resource.Name] = resource.BindPoint;
                else if (resource.Type == ShaderInputType.Sampler)
                    samplers[resource.Name] = resource.BindPoint;
            }
            compiled = new Compiled(_device.CreatePixelShader(bytes.Span),
                [.. textures.Select(t => (t.Value, samplers.GetValueOrDefault(t.Key, t.Value), t.Key))]);
        }
        catch (Exception ex)
        {
            var error = $"a {(warp ? "warp" : "comp")} shader didn't compile: {ex.Message.Split('\n')[0]}";
            lock (_shaderErrors)
                _shaderErrors.Add(error);
            AudioFool.Core.Playback.PlaybackDiagnostics.Note("visualizer: " + error);
        }

        return compiled;
    }

    /// <summary>The shader, with each sampler it reads bound to its picture and MilkDrop's filtering for the name.</summary>
    private void Bind(Compiled shader, Picture picture, bool wrap)
    {
        _context.PSSetShader(shader.Shader);
        foreach (var (texture, slot, name) in shader.Samplers)
        {
            var (view, sampler) = name switch
            {
                "sampler_main" => (picture.View, wrap ? _linearWrap : _linearClamp),
                "sampler_fw_main" => (picture.View, _linearWrap),
                "sampler_fc_main" => (picture.View, _linearClamp),
                "sampler_pw_main" => (picture.View, _pointWrap),
                "sampler_pc_main" => (picture.View, _pointClamp),
                "sampler_blur1" => (_blur[0]?.View, _linearClamp),
                "sampler_blur2" => (_blur[1]?.View, _linearClamp),
                "sampler_blur3" => (_blur[2]?.View, _linearClamp),
                "sampler_pw_noise_lq" => (_noise.View, _pointWrap),
                _ when name.Contains("noise", StringComparison.Ordinal) && !name.Contains("noisevol", StringComparison.Ordinal) => (_noise.View, _linearWrap),
                _ => (null, _linearWrap),
            };
            _context.PSSetShaderResource(texture, view!);
            _context.PSSetSampler(slot, sampler);
        }
    }

    private void Unbind(Compiled shader)
    {
        foreach (var (texture, _, _) in shader.Samplers)
            _context.PSSetShaderResource(texture, null!);
    }

    private static ReadOnlyMemory<byte> CompileBytes(string source, string entry, string profile) =>
        Compiler.Compile(source, entry, entry, profile, ShaderFlags.OptimizationLevel3);

    // ------------------------------------------------------------ constants and buffers

    private void SetConstants(MilkFrame frame, MilkValues values, float weight)
    {
        var t = (float)frame.Time;
        var grid = frame.Grid;
        ref var c = ref _constants;
        c.RandFrame = new Vector4(_random.NextSingle(), _random.NextSingle(), _random.NextSingle(), _random.NextSingle());
        c.RandPreset = _randPreset;
        c.Aspect = new Vector4((float)grid.AspectX, (float)grid.AspectY, (float)(1 / grid.AspectX), (float)(1 / grid.AspectY));
        c.Time = new Vector4(t, (float)frame.Fps, frame.Frame, 0);
        c.Bands = new Vector4((float)frame.Bass, (float)frame.Mid, (float)frame.Treb, (float)frame.Vol);
        c.BandsAtt = new Vector4((float)frame.BassAtt, (float)frame.MidAtt, (float)frame.TrebAtt, (float)frame.VolAtt);
        c.Blur1 = new Vector4((float)Math.Max(values.B1x - values.B1n, 1e-4), (float)values.B1n, 0, 0);
        c.Blur2 = new Vector4((float)Math.Max(values.B2x - values.B2n, 1e-4), (float)values.B2n, 0, 0);
        c.Blur3 = new Vector4((float)Math.Max(values.B3x - values.B3n, 1e-4), (float)values.B3n, 0, 0);
        c.TexSize = new Vector4(Width, Height, 1f / Width, 1f / Height);
        // MilkDrop 2's slowly roaming values, approximately.
        c.RoamCos = new Vector4(0.5f + 0.5f * MathF.Cos(t * 0.40f), 0.5f + 0.5f * MathF.Cos(t * 0.47f), 0.5f + 0.5f * MathF.Cos(t * 0.53f), 0.5f + 0.5f * MathF.Cos(t * 0.61f));
        c.RoamSin = new Vector4(0.5f + 0.5f * MathF.Sin(t * 0.40f), 0.5f + 0.5f * MathF.Sin(t * 0.47f), 0.5f + 0.5f * MathF.Sin(t * 0.53f), 0.5f + 0.5f * MathF.Sin(t * 0.61f));
        c.SlowRoamCos = new Vector4(0.5f + 0.5f * MathF.Cos(t * 0.005f), 0.5f + 0.5f * MathF.Cos(t * 0.008f), 0.5f + 0.5f * MathF.Cos(t * 0.013f), 0.5f + 0.5f * MathF.Cos(t * 0.022f));
        c.SlowRoamSin = new Vector4(0.5f + 0.5f * MathF.Sin(t * 0.005f), 0.5f + 0.5f * MathF.Sin(t * 0.008f), 0.5f + 0.5f * MathF.Sin(t * 0.013f), 0.5f + 0.5f * MathF.Sin(t * 0.022f));
        c.Echo = new Vector4((float)Math.Clamp(values.Gamma, 0, 8), (float)Math.Clamp(values.EchoZoom, 0.001, 1000), (float)values.EchoAlpha, values.EchoOrient % 4);
        c.Filters = new Vector4(values.Brighten ? 1 : 0, values.Darken ? 1 : 0, values.Solarize ? 1 : 0, values.Invert ? 1 : 0);
        var frames = Math.Clamp(frame.Seconds, 0, 0.25) * WarpGrid.PresetFps;
        var decay = (float)Math.Pow(Math.Clamp(values.Decay, 0, 1), frames);
        c.Misc = new Vector4(decay, values.Wrap ? 1 : 0, weight, (float)frames);
        c.Hue0 = Hue(t, 0);
        c.Hue1 = Hue(t, 1);
        c.Hue2 = Hue(t, 2);
        c.Hue3 = Hue(t, 3);
        var q = values.Q;
        c.Qa = new Vector4((float)q[0], (float)q[1], (float)q[2], (float)q[3]);
        c.Qb = new Vector4((float)q[4], (float)q[5], (float)q[6], (float)q[7]);
        c.Qc = new Vector4((float)q[8], (float)q[9], (float)q[10], (float)q[11]);
        c.Qd = new Vector4((float)q[12], (float)q[13], (float)q[14], (float)q[15]);
        c.Qe = new Vector4((float)q[16], (float)q[17], (float)q[18], (float)q[19]);
        c.Qf = new Vector4((float)q[20], (float)q[21], (float)q[22], (float)q[23]);
        c.Qg = new Vector4((float)q[24], (float)q[25], (float)q[26], (float)q[27]);
        c.Qh = new Vector4((float)q[28], (float)q[29], (float)q[30], (float)q[31]);
        _context.UpdateSubresource(in _constants, _milkBuffer);
    }

    /// <summary>hue_shader at a corner: MilkDrop 2's slowly drifting tint, approximately.</summary>
    private static Vector4 Hue(float t, int corner)
    {
        var r = 0.6f + 0.3f * MathF.Sin(t * 30 * 0.0143f + 3 + corner * 21);
        var g = 0.6f + 0.3f * MathF.Sin(t * 30 * 0.0107f + 1 + corner * 13);
        var b = 0.6f + 0.3f * MathF.Sin(t * 30 * 0.0129f + 6 + corner * 9);
        var max = MathF.Max(r, MathF.Max(g, b));
        return new Vector4(0.5f + 0.5f * r / max, 0.5f + 0.5f * g / max, 0.5f + 0.5f * b / max, 1);
    }

    private void SetWeight(float weight)
    {
        var value = new Vector4(weight, 0, 0, 0);
        _context.UpdateSubresource(in value, _weightBuffer);
    }

    private void SetBlur(float dx, float dy, bool encode, float inScale, float inBias, float min, float inverseRange)
    {
        var value = new BlurConstants(new Vector4(dx, dy, encode ? 1 : 0, 0), new Vector4(inScale, inBias, min, inverseRange));
        _context.UpdateSubresource(in value, _blurBuffer);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct BlurConstants(Vector4 Step, Vector4 Range);

    private void UploadGrid(WarpGrid grid)
    {
        var v = _warpVertices;
        for (int n = 0, i = 0; n < grid.VertexCount; n++, i += WarpFloats)
        {
            v[i] = grid.X[n];
            v[i + 1] = grid.Y[n];
            v[i + 2] = grid.U[n];
            v[i + 3] = grid.V[n];
            v[i + 4] = grid.UOrig[n];
            v[i + 5] = grid.VOrig[n];
            v[i + 6] = grid.Rad[n];
            v[i + 7] = grid.Ang[n];
        }
        var mapped = _context.Map(_warpBuffer, MapMode.WriteDiscard, MapFlags.None);
        Marshal.Copy(v, 0, mapped.DataPointer, v.Length);
        _context.Unmap(_warpBuffer);
    }

    // ------------------------------------------------------------ pictures

    /// <summary>A picture the GPU draws into and reads from.</summary>
    private sealed class Picture : IDisposable
    {
        public Picture(ID3D11Device device, int width, int height, Format format)
        {
            Width = width;
            Height = height;
            Texture = device.CreateTexture2D(new Texture2DDescription(format, (uint)width, (uint)height, 1, 1, BindFlags.ShaderResource | BindFlags.RenderTarget));
            View = device.CreateShaderResourceView(Texture);
            Target = device.CreateRenderTargetView(Texture);
        }

        public int Width { get; }
        public int Height { get; }
        public ID3D11Texture2D Texture { get; }
        public ID3D11ShaderResourceView View { get; }
        public ID3D11RenderTargetView Target { get; }

        public void Dispose()
        {
            Target.Dispose();
            View.Dispose();
            Texture.Dispose();
        }
    }

    /// <summary>The two pictures and the blur levels at the target's size; a new size keeps the trails, stretched.</summary>
    private void EnsurePictures()
    {
        if (_current is not null && _current.Width == Width && _current.Height == Height)
            return;

        var old = _current;
        _current = new Picture(_device, Width, Height, PictureFormat);
        _next?.Dispose();
        _next = new Picture(_device, Width, Height, PictureFormat);
        _context.ClearRenderTargetView(_current.Target, new Color4(0, 0, 0, 1));
        _context.ClearRenderTargetView(_next.Target, new Color4(0, 0, 0, 1));
        if (old is not null)
        {
            _context.OMSetRenderTargets(_current.Target);
            _context.RSSetViewport(new Viewport(Width, Height));
            _context.OMSetBlendState(_opaque);
            _context.IASetInputLayout(null);
            _context.VSSetShader(_fullVertex);
            _context.PSSetShader(_copyPixel);
            _context.PSSetSampler(0, _linearClamp);
            _context.PSSetShaderResource(0, old.View);
            _context.Draw(3, 0);
            _context.PSSetShaderResource(0, null!);
            old.Dispose();
        }

        for (var level = 0; level < 3; level++)
        {
            _blur[level]?.Dispose();
            _blurTemp[level]?.Dispose();
            var w = Math.Max(16, Width >> (level + 1));
            var h = Math.Max(16, Height >> (level + 1));
            _blur[level] = new Picture(_device, w, h, PictureFormat);
            _blurTemp[level] = new Picture(_device, w, h, PictureFormat);
        }
    }

    /// <summary>MilkDrop's noise texture: 256 × 256 random colours.</summary>
    private Picture Noise()
    {
        var random = new Random(1);
        var pixels = new byte[256 * 256 * 4];
        random.NextBytes(pixels);
        var picture = new Picture(_device, 256, 256, Format.R8G8B8A8_UNorm);
        _context.UpdateSubresource(pixels, picture.Texture, 0, 256 * 4, 0, null);
        return picture;
    }

    private static BlendDescription Additive()
    {
        var description = new BlendDescription();
        description.RenderTarget[0] = new RenderTargetBlendDescription
        {
            BlendEnable = true,
            SourceBlend = Blend.SourceAlpha,
            DestinationBlend = Blend.One,
            BlendOperation = BlendOperation.Add,
            SourceBlendAlpha = Blend.One,
            DestinationBlendAlpha = Blend.One,
            BlendOperationAlpha = BlendOperation.Add,
            RenderTargetWriteMask = ColorWriteEnable.All,
        };
        return description;
    }

    // ------------------------------------------------------------ reading back

    /// <summary>The last frame drawn, BGRA, top row first (before it is shown, for ThemeLab and the beat score).</summary>
    public byte[] ReadPixels()
    {
        _staging ??= _device.CreateTexture2D(new Texture2DDescription(TargetFormat, (uint)Width, (uint)Height, 1, 1,
            BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read));
        _context.CopyResource(_staging, _targetTexture!);
        var mapped = _context.Map(_staging, 0, MapMode.Read, MapFlags.None);
        try
        {
            var pixels = new byte[Width * Height * 4];
            for (var y = 0; y < Height; y++)
                Marshal.Copy(mapped.DataPointer + (int)(y * mapped.RowPitch), pixels, y * Width * 4, Width * 4);
            return pixels;
        }
        finally
        {
            _context.Unmap(_staging, 0);
        }
    }

    public void Dispose()
    {
        _disposing = true;
        _preparing.Wait();
        foreach (var compiled in _shaders.Values)
            compiled.Value?.Shader.Dispose();
        _shaders.Clear();
        _current?.Dispose();
        _next?.Dispose();
        foreach (var picture in _blur)
            picture?.Dispose();
        foreach (var picture in _blurTemp)
            picture?.Dispose();
        _noise.Dispose();
        _staging?.Dispose();
        _target?.Dispose();
        _targetTexture?.Dispose();
        _swapChain?.Dispose();
        if (_frameWait != IntPtr.Zero)
            CloseHandle(_frameWait);
        _warpVertex.Dispose();
        _warpLayout.Dispose();
        _fullVertex.Dispose();
        _drawVertex.Dispose();
        _drawPixel.Dispose();
        _drawLayout.Dispose();
        _blurPixel.Dispose();
        _copyPixel.Dispose();
        _warpBuffer.Dispose();
        _indexBuffer.Dispose();
        _drawBuffer.Dispose();
        _milkBuffer.Dispose();
        _weightBuffer.Dispose();
        _blurBuffer.Dispose();
        _linearWrap.Dispose();
        _linearClamp.Dispose();
        _pointWrap.Dispose();
        _pointClamp.Dispose();
        _opaque.Dispose();
        _alpha.Dispose();
        _additive.Dispose();
        _rasterizer.Dispose();
        _context.ClearState();
        _context.Flush();
        _context.Dispose();
        _device.Dispose();
    }

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObjectEx(IntPtr handle, uint milliseconds, bool alertable);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);
}
