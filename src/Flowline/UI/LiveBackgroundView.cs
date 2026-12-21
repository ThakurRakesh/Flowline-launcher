using Android.Content;
using Android.Graphics;
using Android.Views;
using Flowline.Core;

namespace Flowline.UI;

/// <summary>
/// Live theme layer drawn at display refresh rate: floating orbs, twinkling stars, waves, aurora,
/// rising particles or monsoon rain. Speed, density and opacity come from Theme Studio.
/// Pauses itself when hidden or when "Reduce motion" is on, so it costs nothing in the background.
/// </summary>
public sealed class LiveBackgroundView : View
{
    private readonly Paint _p = new(PaintFlags.AntiAlias);
    private readonly Random _rnd = new(7);
    private float[] _x = Array.Empty<float>(), _y = Array.Empty<float>(), _r = Array.Empty<float>(), _ph = Array.Empty<float>(), _v = Array.Empty<float>();
    private long _start = Java.Lang.JavaSystem.NanoTime();
    private bool _running;
    public LiveMotion Motion { get; private set; } = LiveMotion.None;
    public float Speed { get; set; } = 1;
    public int Density { get; set; } = 40;
    public int Opacity { get; set; } = 60;

    public LiveBackgroundView(Context c) : base(c) { SetLayerType(LayerType.Hardware, null); }

    public void Apply(ThemeSettings t)
    {
        Motion = t.ReduceMotion ? LiveMotion.None : t.Motion;
        Speed = t.MotionSpeed; Density = t.MotionDensity; Opacity = t.MotionOpacity;
        Seed();
        SetBackgroundColor(Ui.C(Ui.P.Bg));
        Invalidate();
    }

    private void Seed()
    {
        int n = Motion switch { LiveMotion.Orbs => Math.Clamp(Density / 8, 3, 14), LiveMotion.Aurora => 4, LiveMotion.Waves => 4, LiveMotion.None => 0, _ => Density };
        _x = new float[n]; _y = new float[n]; _r = new float[n]; _ph = new float[n]; _v = new float[n];
        for (int i = 0; i < n; i++)
        {
            _x[i] = (float)_rnd.NextDouble(); _y[i] = (float)_rnd.NextDouble();
            _r[i] = (float)_rnd.NextDouble(); _ph[i] = (float)(_rnd.NextDouble() * Math.PI * 2); _v[i] = 0.5f + (float)_rnd.NextDouble();
        }
    }

    protected override void OnVisibilityChanged(View changedView, ViewStates visibility)
    {
        base.OnVisibilityChanged(changedView, visibility);
        _running = visibility == ViewStates.Visible && IsShown;
        if (_running) PostInvalidateOnAnimation();
    }

    protected override void OnDetachedFromWindow() { _running = false; base.OnDetachedFromWindow(); }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        if (Motion == LiveMotion.None || Width == 0) return;
        float t = (Java.Lang.JavaSystem.NanoTime() - _start) / 1e9f * Speed;
        int w = Width, h = Height, alpha = (int)(Opacity * 2.55f);
        try
        {
            switch (Motion)
            {
                case LiveMotion.Orbs: DrawOrbs(canvas, t, w, h, alpha); break;
                case LiveMotion.Stars: DrawStars(canvas, t, w, h, alpha); break;
                case LiveMotion.Waves: DrawWaves(canvas, t, w, h, alpha); break;
                case LiveMotion.Aurora: DrawAurora(canvas, t, w, h, alpha); break;
                case LiveMotion.Particles: DrawParticles(canvas, t, w, h, alpha); break;
                case LiveMotion.Rain: DrawRain(canvas, t, w, h, alpha); break;
            }
        }
        catch (Exception ex) { FlowApp.Log("LiveBg", ex); Motion = LiveMotion.None; }
        if (_running || IsShown) PostInvalidateOnAnimation();
    }

    private void DrawOrbs(Canvas c, float t, int w, int h, int a)
    {
        for (int i = 0; i < _x.Length; i++)
        {
            float cx = w * (_x[i] + 0.08f * MathF.Sin(t * 0.25f * _v[i] + _ph[i]));
            float cy = h * (_y[i] + 0.06f * MathF.Cos(t * 0.2f * _v[i] + _ph[i]));
            float r = Math.Min(w, h) * (0.18f + 0.22f * _r[i]);
            uint col = i % 2 == 0 ? Ui.P.Accent : Ui.P.Accent2;
            using var g = new RadialGradient(cx, cy, r, Ui.C(col, (int)(a * 0.45f)), Ui.C(col, 0), Shader.TileMode.Clamp!);
            _p.SetShader(g);
            c.DrawCircle(cx, cy, r, _p);
        }
        _p.SetShader(null);
    }

    private void DrawStars(Canvas c, float t, int w, int h, int a)
    {
        for (int i = 0; i < _x.Length; i++)
        {
            float tw = 0.5f + 0.5f * MathF.Sin(t * 1.6f * _v[i] + _ph[i]);
            _p.Color = Ui.C(Ui.P.Dark ? Ui.P.Text : Ui.P.Accent, (int)(a * tw));
            c.DrawCircle(_x[i] * w, _y[i] * h, Ui.Dp(Context!, 0.6f + 1.4f * _r[i]), _p);
        }
    }

    private void DrawWaves(Canvas c, float t, int w, int h, int a)
    {
        using var path = new Android.Graphics.Path();
        for (int k = 0; k < _x.Length; k++)
        {
            path.Reset();
            float baseY = h * (0.62f + k * 0.09f), amp = h * 0.025f * (1 + _r[k]);
            path.MoveTo(0, h);
            for (int x = 0; x <= w; x += 12)
                path.LineTo(x, baseY + amp * MathF.Sin(x / (float)w * 6.28f * (1 + k * 0.3f) + t * (0.6f + 0.2f * k) + _ph[k]));
            path.LineTo(w, h); path.Close();
            _p.Color = Ui.C(k % 2 == 0 ? Ui.P.Accent : Ui.P.Accent2, (int)(a * 0.22f));
            c.DrawPath(path, _p);
        }
    }

    private void DrawAurora(Canvas c, float t, int w, int h, int a)
    {
        for (int k = 0; k < _x.Length; k++)
        {
            float cx = w * (0.5f + 0.4f * MathF.Sin(t * 0.12f + k * 1.7f));
            float cy = h * (0.18f + 0.1f * k + 0.04f * MathF.Cos(t * 0.2f + k));
            float rx = w * 0.7f;
            uint col = k % 2 == 0 ? Ui.P.Accent : Ui.P.Accent2;
            using var g = new RadialGradient(cx, cy, rx, Ui.C(col, (int)(a * 0.35f)), Ui.C(col, 0), Shader.TileMode.Clamp!);
            _p.SetShader(g);
            c.Save(); c.Scale(1f, 0.35f, cx, cy);
            c.DrawCircle(cx, cy, rx, _p);
            c.Restore();
        }
        _p.SetShader(null);
    }

    private void DrawParticles(Canvas c, float t, int w, int h, int a)
    {
        for (int i = 0; i < _x.Length; i++)
        {
            float y = 1f - ((_y[i] + t * 0.03f * _v[i]) % 1f);
            float x = _x[i] + 0.02f * MathF.Sin(t * _v[i] + _ph[i]);
            _p.Color = Ui.C(i % 3 == 0 ? Ui.P.Accent2 : Ui.P.Accent, (int)(a * (0.3f + 0.7f * y)));
            c.DrawCircle(x * w, y * h, Ui.Dp(Context!, 1 + 2.5f * _r[i]), _p);
        }
    }

    private void DrawRain(Canvas c, float t, int w, int h, int a)
    {
        _p.StrokeWidth = Ui.Dp(Context!, 1.2f);
        float len = Ui.Dp(Context!, 14);
        for (int i = 0; i < _x.Length; i++)
        {
            float y = ((_y[i] + t * 0.45f * _v[i]) % 1.1f) * h;
            float x = _x[i] * w;
            _p.Color = Ui.C(Ui.P.Accent2, (int)(a * 0.55f));
            c.DrawLine(x, y, x - len * 0.2f, y + len * (0.6f + _r[i]), _p);
        }
    }
}
