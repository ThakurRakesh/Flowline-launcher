using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;

namespace Flowline.UI;

/// <summary>
/// Niagara-style "wave" alphabet on the screen edge. Dragging a thumb over it makes the letters
/// bulge out in a wave around the finger; the letter under the finger is reported for scrolling.
/// </summary>
public sealed class WaveAlphabetView : View
{
    private readonly Paint _p = new(PaintFlags.AntiAlias) { TextAlign = Paint.Align.Center };
    private readonly Paint _bubble = new(PaintFlags.AntiAlias);
    private string[] _letters = "#ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(c => c.ToString()).ToArray();
    private float _touchY = -1, _wave; // 0..1 animated
    private int _current = -1;
    public event Action<string>? LetterSelected;
    public event Action? DragStarted, DragEnded;

    public WaveAlphabetView(Context c) : base(c) { Ui.Hand(this); }

    public void SetLetters(IEnumerable<char> available)
    {
        var set = available.Distinct().OrderBy(ch => ch == '#' ? ' ' : ch).Select(ch => ch.ToString()).ToArray();
        _letters = set.Length > 0 ? set : _letters;
        Invalidate();
    }

    private float Step => (Height - PaddingTop - PaddingBottom) / (float)Math.Max(1, _letters.Length);

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        float step = Step, baseX = Width - Ui.Dp(Context!, 14);
        float range = step * 5;
        _p.SetTypeface(Ui.Font(Context!, medium: true));
        for (int i = 0; i < _letters.Length; i++)
        {
            float y = PaddingTop + step * (i + 0.5f);
            float d = _touchY < 0 ? 1 : Math.Min(1, Math.Abs(y - _touchY) / range);
            float bulge = _wave * (1 - d * d);                       // smooth bell around the finger
            float x = baseX - bulge * Ui.Dp(Context!, 56);
            _p.TextSize = Ui.Dp(Context!, 11 + 9 * bulge);
            bool sel = i == _current && _wave > 0.1f;
            _p.Color = Ui.C(sel ? Ui.P.Accent : Ui.P.Muted, (int)(160 + 95 * bulge));
            if (sel)
            {
                _bubble.Color = Ui.C(Ui.P.Accent, 40);
                canvas.DrawCircle(x, y - _p.TextSize * 0.35f, Ui.Dp(Context!, 18), _bubble);
            }
            canvas.DrawText(_letters[i], x, y + _p.TextSize * 0.35f, _p);
        }
    }

    public override bool OnTouchEvent(MotionEvent? e)
    {
        if (e is null) return false;
        switch (e.ActionMasked)
        {
            case MotionEventActions.Down:
                Parent?.RequestDisallowInterceptTouchEvent(true);
                DragStarted?.Invoke();
                Animate(1);
                Track(e.GetY());
                return true;
            case MotionEventActions.Move:
                Track(e.GetY());
                return true;
            case MotionEventActions.Up:
            case MotionEventActions.Cancel:
                Animate(0);
                _touchY = -1;
                DragEnded?.Invoke();
                PerformClick();
                return true;
        }
        return base.OnTouchEvent(e);
    }

    public override bool PerformClick() => base.PerformClick();

    private void Track(float y)
    {
        _touchY = y;
        int i = Math.Clamp((int)((y - PaddingTop) / Step), 0, _letters.Length - 1);
        if (i != _current)
        {
            _current = i;
            PerformHapticFeedback(Build.VERSION.SdkInt >= BuildVersionCodes.OMr1 ? FeedbackConstants.TextHandleMove : FeedbackConstants.ClockTick);
            LetterSelected?.Invoke(_letters[i]);
        }
        Invalidate();
    }

    private void Animate(float to)
    {
        var va = Android.Animation.ValueAnimator.OfFloat(_wave, to)!;
        va.SetDuration(FlowApp.Instance.Settings.Theme.ReduceMotion ? 0 : 180);
        va.Update += (_, a) => { _wave = (float)a.Animation.AnimatedValue!; Invalidate(); };
        va.Start();
    }
}
