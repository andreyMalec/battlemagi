using System;
using System.Runtime.InteropServices;
using Unity.Profiling;
using UnityEngine;

/**
 * Графики производительности в правом верхнем углу: FPS, время кадра, загрузка CPU и GPU.
 * Пока оверлей скрыт, ничего не измеряется и не рисуется.
 */
public class PerformanceOverlay : MonoBehaviour {
    private const float ReferenceHeight = 1080f;
    private const int FrameBufferSize = 4096;

    private static readonly Color32 FpsColor = new(0x19, 0x9e, 0x70, 0xff);
    private static readonly Color32 FrameColor = new(0xc9, 0x85, 0x00, 0xff);
    private static readonly Color32 CpuColor = new(0x39, 0x87, 0xe5, 0xff);
    private static readonly Color32 GpuColor = new(0xd5, 0x51, 0x81, 0xff);

    private static readonly Color PanelColor = new(0.06f, 0.065f, 0.08f, 0.82f);
    private static readonly Color GuideColor = new(1f, 1f, 1f, 0.16f);
    private static readonly Color TextColor = new(0.95f, 0.95f, 0.95f, 1f);
    private static readonly Color SecondaryTextColor = new(0.72f, 0.73f, 0.76f, 1f);

    private static PerformanceOverlay _instance;

    [Header("Display")]
    [SerializeField] private KeyCode toggleKey = KeyCode.PageUp;
    [SerializeField] private bool visible = true;
    [SerializeField] private bool showMemory = true;
    [SerializeField] private bool showRendering = true;
    [SerializeField] private bool showHardware = true;
    [SerializeField] private Vector2 margin = new(10f, 10f);

    [Header("Timing")]
    [Tooltip("Как часто обновляются числа и загрузка CPU, сек")]
    [SerializeField] private float updateInterval = 0.5f;
    [Tooltip("Сколько секунд видно на графиках")]
    [SerializeField] private float historySeconds = 10f;

    private readonly Chart _fps = new("FPS", FpsColor, "", new[] { 60f, 120f, 240f, 480f, 1000f },
        new[] { 30f, 60f, 60f, 240f, 500f });
    private readonly Chart _frame = new("Frame", FrameColor, " ms", new[] { 25f, 50f, 100f },
        new[] { 16.7f, 16.7f, 33.3f });
    private readonly Chart _cpu = new("CPU", CpuColor, "%", new[] { 100f }, new[] { 50f });
    private readonly Chart _gpu = new("GPU", GpuColor, "%", new[] { 100f }, new[] { 50f });
    private Chart[] _charts;

    private readonly CpuUsage _cpuUsage = new();
    private readonly FrameTiming[] _timings = new FrameTiming[1];

    // Длительности последних кадров в мс, для среднего и 1% low
    private readonly float[] _frameTimes = new float[FrameBufferSize];
    private readonly float[] _sorted = new float[FrameBufferSize];
    private int _frameHead;
    private int _frameCount;

    // Накопление одного столбца графика
    private float _columnTime;
    private int _columnFrames;
    private float _columnWorst;
    private float _columnGpu;
    private int _columnGpuFrames;

    // Накопление между обновлениями чисел
    private float _statTime;
    private int _statFrames;
    private int _statTimings;
    private double _sumFull, _sumMain, _sumWait, _sumRender, _sumGpu;

    private ProfilerRecorder _systemMemory;
    private ProfilerRecorder _gcMemory;
    private ProfilerRecorder _gcAlloc;
    private ProfilerRecorder _drawCalls;
    private ProfilerRecorder _setPass;
    private ProfilerRecorder _triangles;

    private readonly string[] _footer = new string[6];
    private int _footerLines;
    private string _hardwareGpu;
    private string _hardwareCpu;
    private string _hint;

    private float _scale;
    private GUIStyle _nameStyle;
    private GUIStyle _valueStyle;
    private GUIStyle _detailStyle;
    private GUIStyle _footerStyle;
    private GUIStyle _axisStyle;

    private void Awake() {
        useGUILayout = false;
        _charts = new[] { _fps, _frame, _cpu, _gpu };
        _hardwareGpu = $"{SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsMemorySize} MB, {SystemInfo.graphicsDeviceType})";
        _hardwareCpu = $"{SystemInfo.processorType.Trim()} ({SystemInfo.processorCount} threads)";
        _hint = $"{toggleKey}: hide";
    }

    private void OnEnable() {
        // Оверлей из Setup живет между сценами, второй из загруженной сцены не нужен
        if (_instance != null && _instance != this) {
            enabled = false;
            return;
        }

        _instance = this;
        if (visible) StartMeasuring();
    }

    private void OnDisable() {
        if (_instance != this) return;
        _instance = null;
        StopMeasuring();
        foreach (var chart in _charts) chart.Release();
        _scale = 0f;
    }

    private void Update() {
        if (Input.GetKeyDown(toggleKey)) {
            visible = !visible;
            if (visible) StartMeasuring();
            else StopMeasuring();
        }

        if (!visible) return;

        var delta = Time.unscaledDeltaTime;
        if (delta <= 0f) return;

        CollectFrame(delta);
        CollectTimings();

        _statTime += delta;
        _statFrames++;
        if (_statTime >= updateInterval) UpdateStats();

        _columnTime += delta;
        PushColumns();
    }

    private void StartMeasuring() {
        _frameHead = _frameCount = 0;
        _columnTime = 0f;
        ResetColumn();
        ResetStats();
        foreach (var chart in _charts) chart.Clear();
        _footerLines = 0;
        _cpuUsage.Reset();

        _systemMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "System Used Memory");
        _gcMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
        _gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
    }

    private void StopMeasuring() {
        _systemMemory.Dispose();
        _gcMemory.Dispose();
        _gcAlloc.Dispose();
        _drawCalls.Dispose();
        _setPass.Dispose();
        _triangles.Dispose();
    }

    private void CollectFrame(float delta) {
        var ms = delta * 1000f;
        _frameTimes[_frameHead] = ms;
        _frameHead = (_frameHead + 1) % FrameBufferSize;
        _frameCount = Mathf.Min(_frameCount + 1, FrameBufferSize);

        _columnFrames++;
        _columnWorst = Mathf.Max(_columnWorst, ms);
    }

    private void CollectTimings() {
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, _timings) == 0) return;

        var timing = _timings[0];
        if (timing.cpuFrameTime <= 0) return;

        _statTimings++;
        _sumFull += timing.cpuFrameTime;
        _sumMain += timing.cpuMainThreadFrameTime;
        _sumWait += timing.cpuMainThreadPresentWaitTime;
        _sumRender += timing.cpuRenderThreadFrameTime;
        _sumGpu += timing.gpuFrameTime;

        if (timing.gpuFrameTime <= 0) return;
        _columnGpu += Mathf.Clamp((float)(timing.gpuFrameTime / timing.cpuFrameTime) * 100f, 0f, 100f);
        _columnGpuFrames++;
    }

    private void PushColumns() {
        var width = _fps.Width;
        if (width == 0) {
            // Текстуры еще не созданы первым OnGUI
            _columnTime = 0f;
            ResetColumn();
            return;
        }

        var interval = historySeconds / width;
        if (_columnTime < interval) return;

        // Долгий кадр занимает несколько столбцов, чтобы ось времени оставалась честной
        var columns = Mathf.FloorToInt(_columnTime / interval);
        var average = AverageColumnFrame();
        var gpu = _columnGpuFrames > 0 ? _columnGpu / _columnGpuFrames : float.NaN;

        for (var i = 0; i < Mathf.Min(columns, width); i++) {
            _fps.Push(1000f / average, 1000f / average);
            _frame.Push(_columnWorst, average);
            _cpu.Push(_cpuUsage.Total, _cpuUsage.Game);
            _gpu.Push(gpu, gpu);
        }

        foreach (var chart in _charts) chart.Apply();
        _columnTime -= columns * interval;
        ResetColumn();
    }

    private float AverageColumnFrame() {
        var sum = 0f;
        var count = Mathf.Min(_columnFrames, _frameCount);
        for (var i = 1; i <= count; i++)
            sum += _frameTimes[(_frameHead - i + FrameBufferSize) % FrameBufferSize];
        return sum / count;
    }

    private void ResetColumn() {
        _columnFrames = 0;
        _columnWorst = 0f;
        _columnGpu = 0f;
        _columnGpuFrames = 0;
    }

    private void ResetStats() {
        _statTime = 0f;
        _statFrames = 0;
        _statTimings = 0;
        _sumFull = _sumMain = _sumWait = _sumRender = _sumGpu = 0;
    }

    private void UpdateStats() {
        _cpuUsage.Sample();

        // Среднее, худший кадр и 1% low за то же время, что видно на графике
        var count = 0;
        var total = 0f;
        while (count < _frameCount && total < historySeconds * 1000f) {
            var ms = _frameTimes[(_frameHead - 1 - count + FrameBufferSize) % FrameBufferSize];
            _sorted[count++] = ms;
            total += ms;
        }

        Array.Sort(_sorted, 0, count);
        var average = total / count;
        var worst = _sorted[count - 1];
        var low = _sorted[Mathf.Clamp(Mathf.CeilToInt(count * 0.99f) - 1, 0, count - 1)];

        var frameMs = _statTime * 1000f / _statFrames;
        _fps.Value = $"{1000f / frameMs:0}";
        _fps.Detail = $"avg {1000f / average:0}   1% low {1000f / low:0}   min {1000f / worst:0}";
        _frame.Value = $"{frameMs:0.0} ms";
        _frame.Detail = $"avg {average:0.0}   max {worst:0.0}";

        var timings = Mathf.Max(_statTimings, 1);
        var full = _sumFull / timings;
        var main = _sumMain / timings;
        var wait = _sumWait / timings;
        var render = _sumRender / timings;
        var gpu = _sumGpu / timings;

        _cpu.Value = float.IsNaN(_cpuUsage.Total) ? "n/a" : $"{_cpuUsage.Total:0}%";
        _cpu.Detail = float.IsNaN(_cpuUsage.Game) ? "" : $"game {_cpuUsage.Game:0}%   ";
        _cpu.Detail += $"main {main:0.0} ms   render {render:0.0} ms";
        _gpu.Value = gpu > 0 ? $"{Math.Min(gpu / full * 100, 100):0}%" : "n/a";
        _gpu.Detail = gpu > 0 ? $"game {gpu:0.0} ms" : "no GPU timings";

        UpdateFooter(DescribeLimit(full, main, wait, render, gpu));
        ResetStats();
    }

    /** Та же логика, что в Rendering Debugger из SRP Core: кто занимает почти весь кадр, тот и ограничивает */
    private static string DescribeLimit(double full, double main, double wait, double render, double gpu) {
        if (gpu <= 0 || main <= 0) return "unknown";

        var nearFull = full * 0.8;
        var cpuBusy = main > nearFull || render > nearFull;
        if (gpu > nearFull && !cpuBusy) return "GPU";
        if (gpu < nearFull && cpuBusy) return "CPU";
        if (wait > 0.5 && gpu < nearFull && !cpuBusy) return "VSync / FPS cap";
        return "balanced";
    }

    private void UpdateFooter(string limit) {
        _footerLines = 0;
        var vsync = QualitySettings.vSyncCount > 0 ? "on" : "off";
        AddFooter($"Limited by: {limit}   {Screen.width}x{Screen.height}   VSync {vsync}");

        if (showMemory) {
            var alloc = _gcAlloc.Valid ? $"   alloc {_gcAlloc.LastValue / 1024f:0.0} KB/frame" : "";
            AddFooter($"RAM {Megabytes(_systemMemory)}   GC heap {Megabytes(_gcMemory)}{alloc}");
            AddFooter($"GC collections {GC.CollectionCount(0)}");
        }

        if (showRendering && _drawCalls.Valid)
            AddFooter($"Draw calls {_drawCalls.LastValue}   SetPass {_setPass.LastValue}   " +
                      $"Tris {_triangles.LastValue / 1000f:0}k");

        if (showHardware) {
            AddFooter(_hardwareGpu);
            AddFooter(_hardwareCpu);
        }
    }

    private void AddFooter(string line) {
        _footer[_footerLines++] = line;
    }

    private static string Megabytes(ProfilerRecorder recorder) {
        return recorder.Valid ? $"{recorder.LastValue / (1024 * 1024)} MB" : "n/a";
    }

    private void OnGUI() {
        if (!visible || Event.current.type != EventType.Repaint) return;

        var scale = Mathf.Max(1f, Screen.height / ReferenceHeight);
        if (!Mathf.Approximately(scale, _scale)) Rebuild(scale);

        GUI.depth = -1000;
        var padding = Px(10f);
        var header = Px(18f);
        var gap = Px(8f);
        var line = Px(15f);
        var plotWidth = _fps.Width;
        var plotHeight = _fps.Height;

        var panel = new Rect(0f, Px(margin.y), plotWidth + padding * 2,
            padding * 2 + _charts.Length * (header + plotHeight + gap) + (_footerLines + 1) * line);
        panel.x = Screen.width - panel.width - Px(margin.x);
        Fill(panel, PanelColor);

        var x = panel.x + padding;
        var y = panel.y + padding;
        foreach (var chart in _charts) {
            var swatch = Px(8f);
            Fill(new Rect(x, y + Px(5f), swatch, swatch), chart.Color);
            GUI.Label(new Rect(x + Px(13f), y, Px(45f), header), chart.Name, _nameStyle);
            GUI.Label(new Rect(x + Px(56f), y, Px(70f), header), chart.Value, _valueStyle);
            GUI.Label(new Rect(x + Px(110f), y, plotWidth - Px(110f), header), chart.Detail, _detailStyle);
            y += header;

            DrawPlot(chart, new Rect(x, y, plotWidth, plotHeight));
            y += plotHeight + gap;
        }

        for (var i = 0; i < _footerLines; i++) {
            GUI.Label(new Rect(x, y, plotWidth, line), _footer[i], _footerStyle);
            y += line;
        }

        GUI.Label(new Rect(x, y, plotWidth, line), _hint, _footerStyle);
    }

    private void DrawPlot(Chart chart, Rect plot) {
        Fill(new Rect(plot.x, plot.y, plot.width, 1f), GuideColor);
        Fill(new Rect(plot.x, plot.yMax, plot.width, 1f), GuideColor);
        var guide = Mathf.Round(plot.yMax - plot.height * chart.Guide / chart.Max);
        Fill(new Rect(plot.x, guide, plot.width, 1f), GuideColor);

        chart.Draw(plot);

        var label = Px(12f);
        GUI.Label(new Rect(plot.x + 2f, plot.y, plot.width, label), chart.MaxLabel, _axisStyle);
        GUI.Label(new Rect(plot.x + 2f, guide, plot.width, label), chart.GuideLabel, _axisStyle);
    }

    private void Rebuild(float scale) {
        _scale = scale;
        foreach (var chart in _charts) chart.Resize((int)Px(330f), (int)Px(46f));

        _nameStyle = CreateStyle(12f, SecondaryTextColor, TextAnchor.MiddleLeft, FontStyle.Normal);
        _valueStyle = CreateStyle(14f, TextColor, TextAnchor.MiddleLeft, FontStyle.Bold);
        _detailStyle = CreateStyle(11f, SecondaryTextColor, TextAnchor.MiddleRight, FontStyle.Normal);
        _footerStyle = CreateStyle(11f, SecondaryTextColor, TextAnchor.MiddleLeft, FontStyle.Normal);
        _axisStyle = CreateStyle(9f, SecondaryTextColor, TextAnchor.UpperLeft, FontStyle.Normal);
    }

    private GUIStyle CreateStyle(float size, Color color, TextAnchor anchor, FontStyle fontStyle) {
        var style = new GUIStyle {
            font = GUI.skin.font,
            fontSize = (int)Px(size),
            fontStyle = fontStyle,
            alignment = anchor,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        style.normal.textColor = color;
        return style;
    }

    private float Px(float value) {
        return Mathf.Round(value * _scale);
    }

    private static void Fill(Rect rect, Color color) {
        var previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }

    /** График в текстуре-кольце: каждый шаг меняет один столбец, прокрутка делается сдвигом UV */
    private class Chart {
        private const byte FillAlpha = 70;
        private static readonly Color32 Clear32 = new(0, 0, 0, 0);

        private readonly string _unit;
        private readonly float[] _scales;
        private readonly float[] _guides;
        private readonly Color32 _fillColor;

        private Texture2D _texture;
        private Color32[] _pixels;
        private float[] _line;
        private float[] _area;
        private int _head;
        private int _level;

        public readonly string Name;
        public readonly Color32 Color;
        public string Value = "";
        public string Detail = "";
        public string MaxLabel { get; private set; }
        public string GuideLabel { get; private set; }
        public int Width { get; private set; }
        public int Height { get; private set; }
        public float Max => _scales[_level];
        public float Guide => _guides[_level];

        /** Для каждого масштаба из scales своя опорная линия из guides */
        public Chart(string name, Color32 color, string unit, float[] scales, float[] guides) {
            Name = name;
            Color = color;
            _unit = unit;
            _scales = scales;
            _guides = guides;
            _fillColor = new Color32(color.r, color.g, color.b, FillAlpha);
            UpdateLabels();
        }

        public void Resize(int width, int height) {
            Release();
            Width = width;
            Height = height;
            _texture = new Texture2D(width, height, TextureFormat.RGBA32, false) {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };
            _pixels = new Color32[width * height];
            _line = new float[width];
            _area = new float[width];
            Clear();
        }

        public void Release() {
            if (_texture != null) Destroy(_texture);
            _texture = null;
            Width = Height = 0;
        }

        public void Clear() {
            Value = Detail = "";
            if (_texture == null) return;

            Array.Fill(_line, float.NaN);
            Array.Fill(_area, float.NaN);
            Array.Fill(_pixels, Clear32);
            _head = 0;
            Apply();
        }

        public void Push(float line, float area) {
            _line[_head] = line;
            _area[_head] = area;
            var column = _head;
            _head = (_head + 1) % Width;

            if (UpdateScale()) {
                for (var i = 0; i < Width; i++) DrawColumn(i);
            } else {
                DrawColumn(column);
            }
        }

        public void Apply() {
            _texture.SetPixels32(_pixels);
            _texture.Apply(false);
        }

        public void Draw(Rect rect) {
            GUI.DrawTextureWithTexCoords(rect, _texture, new Rect((float)_head / Width, 0f, 1f, 1f));
        }

        private bool UpdateScale() {
            var max = 0f;
            foreach (var value in _line)
                if (value > max)
                    max = value;

            var level = 0;
            while (level < _scales.Length - 1 && _scales[level] < max) level++;
            if (level == _level) return false;

            _level = level;
            UpdateLabels();
            return true;
        }

        private void UpdateLabels() {
            MaxLabel = $"{Max:0.#}{_unit}";
            GuideLabel = $"{Guide:0.#}{_unit}";
        }

        private void DrawColumn(int column) {
            var line = _line[column];
            var hasValue = !float.IsNaN(line);
            var top = hasValue ? ToRow(line) : -1;
            var bottom = top;

            // Соединяем с предыдущим столбцом, у самого старого предыдущего нет
            var previous = column == _head ? float.NaN : _line[(column - 1 + Width) % Width];
            if (hasValue && !float.IsNaN(previous)) {
                var row = ToRow(previous);
                bottom = Mathf.Min(top, row);
                top = Mathf.Max(top, row);
            }

            var area = float.IsNaN(_area[column]) ? -1 : ToRow(_area[column]);
            for (var y = 0; y < Height; y++) {
                var color = Clear32;
                if (hasValue && y >= bottom - 1 && y <= top) color = Color;
                else if (y <= area) color = _fillColor;
                _pixels[y * Width + column] = color;
            }
        }

        private int ToRow(float value) {
            return Mathf.Clamp(Mathf.RoundToInt(value / Max * (Height - 1)), 0, Height - 1);
        }
    }

    /** Загрузка всех ядер в процентах, как в диспетчере задач. Вне Windows значений нет */
    private class CpuUsage {
        public float Total { get; private set; } = float.NaN;
        public float Game { get; private set; } = float.NaN;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private long _idle, _system, _process;

        public void Reset() {
            Total = Game = float.NaN;
            Read(out _idle, out _system, out _process);
        }

        public void Sample() {
            if (!Read(out var idle, out var system, out var process)) return;

            var elapsed = (float)(system - _system);
            if (elapsed <= 0f) return;

            Total = Mathf.Clamp01(1f - (idle - _idle) / elapsed) * 100f;
            Game = Mathf.Clamp01((process - _process) / elapsed) * 100f;
            _idle = idle;
            _system = system;
            _process = process;
        }

        private static bool Read(out long idle, out long system, out long process) {
            system = process = 0;
            // Время ядра системы уже включает простой
            if (!GetSystemTimes(out idle, out var kernel, out var user)) return false;
            if (!GetProcessTimes(GetCurrentProcess(), out _, out _, out var gameKernel, out var gameUser)) return false;
            system = kernel + user;
            process = gameKernel + gameUser;
            return true;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [DllImport("kernel32.dll")]
        private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel,
            out long user);
#else
        public void Reset() { }

        public void Sample() { }
#endif
    }
}
