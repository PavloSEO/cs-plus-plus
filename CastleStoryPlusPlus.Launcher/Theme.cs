using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace CastleStoryPlusPlus.Launcher;

// The launcher's look: Castle Story's dark slate and the golden yellow of its buttons.
internal static class Theme
{
	public static readonly Color Background = Color.FromArgb(0x1b, 0x24, 0x30);
	public static readonly Color Header = Color.FromArgb(0x14, 0x1b, 0x25);
	public static readonly Color Panel = Color.FromArgb(0x24, 0x30, 0x41);
	public static readonly Color PanelRaised = Color.FromArgb(0x2e, 0x3c, 0x51);
	public static readonly Color Border = Color.FromArgb(0x3a, 0x4a, 0x62);
	public static readonly Color Gold = Color.FromArgb(0xf2, 0xb7, 0x05);
	public static readonly Color GoldHover = Color.FromArgb(0xff, 0xcc, 0x3a);
	public static readonly Color GoldPressed = Color.FromArgb(0xc9, 0x96, 0x00);
	public static readonly Color OnGold = Color.FromArgb(0x2a, 0x1d, 0x00);
	public static readonly Color Text = Color.FromArgb(0xee, 0xf1, 0xf5);
	public static readonly Color Muted = Color.FromArgb(0x98, 0xa4, 0xb5);
	public static readonly Color Disabled = Color.FromArgb(0x5d, 0x6a, 0x7c);
	public static readonly Color Problem = Color.FromArgb(0xff, 0x8a, 0x7a);

	public const string FontName = "Segoe UI";

	[DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
	private static extern int SetWindowTheme(IntPtr window, string subAppName, string? subIdList);

	// Dark scroll bars on a text box.
	public static void DarkScrollBars(Control control)
	{
		void Apply() => SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
		if (control.IsHandleCreated)
		{
			Apply();
		}
		else
		{
			control.HandleCreated += (_, _) => Apply();
		}
	}
}

// Every moving part of the window is driven by one timer: a control hands in a step (given the seconds since the last
// one, it answers whether it is still moving), and the timer stops when nothing moves. With Enabled off (the --screenshot
// pictures) everything is drawn in its final state at once.
internal static class Animator
{
	public static bool Enabled = true;

	private static readonly System.Windows.Forms.Timer Timer = new System.Windows.Forms.Timer { Interval = 15 };
	private static readonly List<Func<double, bool>> Steps = new List<Func<double, bool>>();
	private static long _last;

	static Animator()
	{
		Timer.Tick += (_, _) => Advance();
	}

	public static void Run(Func<double, bool> step)
	{
		if (!Enabled || Steps.Contains(step))
		{
			return;
		}
		Steps.Add(step);
		if (!Timer.Enabled)
		{
			_last = Stopwatch.GetTimestamp();
			Timer.Start();
		}
	}

	private static void Advance()
	{
		long now = Stopwatch.GetTimestamp();
		// A long pause (the window was busy) does not make things jump.
		double seconds = Math.Min(0.1, (now - _last) / (double)Stopwatch.Frequency);
		_last = now;
		for (int i = Steps.Count - 1; i >= 0; i--)
		{
			if (!Steps[i](seconds))
			{
				Steps.RemoveAt(i);
			}
		}
		if (Steps.Count == 0)
		{
			Timer.Stop();
		}
	}

	// Fast at first, slow at the end.
	public static double Ease(double t)
	{
		t = Math.Clamp(t, 0, 1);
		return 1 - Math.Pow(1 - t, 3);
	}

	public static Color Mix(Color from, Color to, double t)
	{
		t = Math.Clamp(t, 0, 1);
		return Color.FromArgb(
			(int)Math.Round(from.R + (to.R - from.R) * t),
			(int)Math.Round(from.G + (to.G - from.G) * t),
			(int)Math.Round(from.B + (to.B - from.B) * t));
	}
}

internal enum ButtonKind
{
	Primary,
	Outline,
	Quiet,
	Danger
}

// A flat button with hover and pressed states, drawn by hand so it also looks right when disabled. The hover colour
// fades in and out instead of switching.
internal sealed class ThemedButton : Button
{
	private const double FadeSeconds = 0.14;

	private readonly Func<double, bool> _step;
	private bool _hover;
	private bool _down;
	private double _glow;

	public ButtonKind Kind { get; set; } = ButtonKind.Quiet;

	public ThemedButton()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		FlatStyle = FlatStyle.Flat;
		Cursor = Cursors.Hand;
		UseVisualStyleBackColor = false;
		_step = Fade;
	}

	private bool Fade(double seconds)
	{
		if (IsDisposed)
		{
			return false;
		}
		double goal = _hover && Enabled ? 1 : 0;
		_glow = goal > _glow ? Math.Min(goal, _glow + seconds / FadeSeconds) : Math.Max(goal, _glow - seconds / FadeSeconds);
		Invalidate();
		return _glow != goal;
	}

	private void SetHover(bool hover)
	{
		_hover = hover;
		if (Animator.Enabled)
		{
			Animator.Run(_step);
		}
		else
		{
			_glow = hover ? 1 : 0;
		}
		Invalidate();
	}

	protected override void OnMouseEnter(EventArgs e) { SetHover(true); base.OnMouseEnter(e); }

	protected override void OnMouseLeave(EventArgs e) { _down = false; SetHover(false); base.OnMouseLeave(e); }

	protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }

	protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

	protected override void OnEnabledChanged(EventArgs e) { SetHover(_hover); base.OnEnabledChanged(e); }

	protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

	protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

	private (Color Fill, Color Border, Color Text) Colors(bool hover)
	{
		bool on = Enabled;
		switch (Kind)
		{
			case ButtonKind.Primary:
			{
				Color fill = !on ? Theme.PanelRaised : hover ? Theme.GoldHover : Theme.Gold;
				return (fill, on ? fill : Theme.Border, on ? Theme.OnGold : Theme.Disabled);
			}
			case ButtonKind.Outline:
				return (on && hover ? Theme.PanelRaised : Theme.Panel, on ? (hover ? Theme.GoldHover : Theme.Gold) : Theme.Border, !on ? Theme.Disabled : hover ? Theme.GoldHover : Theme.Gold);
			case ButtonKind.Danger:
				return (on && hover ? Theme.PanelRaised : Theme.Panel, on && hover ? Theme.Problem : Theme.Border, on ? Theme.Problem : Theme.Disabled);
			default:
				return (on && hover ? Theme.PanelRaised : Theme.Panel, on && hover ? Theme.Muted : Theme.Border, on ? Theme.Text : Theme.Disabled);
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		g.Clear(Parent?.BackColor ?? Theme.Background);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
		(Color Fill, Color Border, Color Text) rest = Colors(false);
		(Color Fill, Color Border, Color Text) lit = Colors(true);
		double t = Animator.Ease(_glow);
		Color fill = Animator.Mix(rest.Fill, lit.Fill, t);
		Color border = Animator.Mix(rest.Border, lit.Border, t);
		Color text = Animator.Mix(rest.Text, lit.Text, t);
		if (_down && Enabled)
		{
			switch (Kind)
			{
				case ButtonKind.Primary:
					fill = border = Theme.GoldPressed;
					break;
				case ButtonKind.Outline:
					fill = Theme.GoldPressed;
					text = Theme.OnGold;
					break;
				case ButtonKind.Quiet:
					fill = Theme.Border;
					break;
			}
		}
		int radius = Math.Max(4, Height / 9);
		using (GraphicsPath path = Rounded(box, radius))
		using (var brush = new SolidBrush(fill))
		using (var pen = new Pen(border))
		{
			g.FillPath(brush, path);
			g.DrawPath(pen, path);
		}
		if (Focused && ShowFocusCues && Enabled)
		{
			using var focus = new Pen(Theme.Text) { DashStyle = DashStyle.Dot };
			using GraphicsPath inner = Rounded(Rectangle.Inflate(box, -3, -3), Math.Max(2, radius - 2));
			g.DrawPath(focus, inner);
		}
		TextRenderer.DrawText(g, Text, Font, ClientRectangle, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
	}

	internal static GraphicsPath Rounded(Rectangle r, int radius)
	{
		int d = Math.Max(2, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
		var path = new GraphicsPath();
		path.AddArc(r.X, r.Y, d, d, 180, 90);
		path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
		path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
		path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
		path.CloseFigure();
		return path;
	}
}

// A gold progress bar. The fill glides to its value instead of jumping, a light band runs over it while it grows, and
// Style Marquee swings a band to and fro (something is going on, how far is not known).
internal sealed class GoldProgress : Control
{
	private readonly Func<double, bool> _step;
	private int _value;
	private double _shown;
	private ProgressBarStyle _style = ProgressBarStyle.Blocks;
	private double _phase;

	public GoldProgress()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		_step = Advance;
	}

	// 0 to 1000.
	public int Value
	{
		get => _value;
		set
		{
			_value = Math.Clamp(value, 0, 1000);
			// Back to the start (a new step, or done) at once: only growth glides.
			if (_value < _shown || !Animator.Enabled)
			{
				_shown = _value;
			}
			Animator.Run(_step);
			Invalidate();
		}
	}

	public ProgressBarStyle Style
	{
		get => _style;
		set
		{
			_style = value;
			if (!DesignMode)
			{
				Animator.Run(_step);
			}
			Invalidate();
		}
	}

	private bool Working => _style == ProgressBarStyle.Marquee || (_value > 0 && _value < 1000);

	private bool Advance(double seconds)
	{
		if (IsDisposed)
		{
			return false;
		}
		_phase = (_phase + seconds * 0.7) % 2;
		// A tenth of the way left takes about a quarter of a second.
		_shown += (_value - _shown) * (1 - Math.Exp(-seconds * 9));
		if (Math.Abs(_value - _shown) < 0.5)
		{
			_shown = _value;
		}
		Invalidate();
		return Working || _shown != _value;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		g.Clear(Parent?.BackColor ?? Theme.Background);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		var track = new Rectangle(0, 0, Width - 1, Height - 1);
		int radius = Math.Max(2, Height / 2);
		using (GraphicsPath path = ThemedButton.Rounded(track, radius))
		using (var brush = new SolidBrush(Theme.Panel))
		using (var pen = new Pen(Theme.Border))
		{
			g.FillPath(brush, path);
			g.DrawPath(pen, path);
		}
		// 0 to 1 and back, slow at both ends.
		double swing = (1 - Math.Cos(Math.Min(_phase, 2 - _phase) * Math.PI)) / 2;
		int width;
		int left = 0;
		if (_style == ProgressBarStyle.Marquee)
		{
			width = Width / 4;
			left = (int)((Width - width) * swing);
		}
		else
		{
			width = (int)((Width - 1) * (_shown / 1000.0));
		}
		if (width <= 1)
		{
			return;
		}
		var fill = new Rectangle(left, 0, Math.Max(Height, Math.Min(width, Width - 1 - left)), Height - 1);
		using GraphicsPath shape = ThemedButton.Rounded(fill, radius);
		using (var brush = new LinearGradientBrush(fill, Theme.GoldHover, Theme.GoldPressed, LinearGradientMode.Vertical))
		{
			g.FillPath(brush, shape);
		}
		if (_style != ProgressBarStyle.Marquee && Working && Animator.Enabled)
		{
			// The light band: from left of the fill to right of it, once per phase.
			int band = Math.Max(Height * 3, Width / 6);
			var light = new Rectangle(fill.Left - band + (int)((fill.Width + band) * (_phase % 1)), 0, band, Height);
			using var shine = new LinearGradientBrush(light, Color.Transparent, Color.Transparent, LinearGradientMode.Horizontal)
			{
				InterpolationColors = new ColorBlend
				{
					Colors = new[] { Color.FromArgb(0, Color.White), Color.FromArgb(110, Color.White), Color.FromArgb(0, Color.White) },
					Positions = new[] { 0f, 0.5f, 1f }
				}
			};
			GraphicsState before = g.Save();
			g.SetClip(shape, CombineMode.Intersect);
			g.FillRectangle(shine, light);
			g.Restore(before);
		}
	}
}

internal enum StatusKind
{
	Info,
	Busy,
	Ok,
	Offer,
	Problem
}

// The status card: a sign of what is going on (a turning ring while the launcher works, a tick, an arrow for an update,
// an exclamation mark for a problem), the status in words and a smaller line under it (how far a download is). New
// words slide in from below while the old ones fade out; the small line changes in place, as it does many times a second.
internal sealed class StatusPanel : Control
{
	private const double SlideSeconds = 0.22;

	private readonly Func<double, bool> _step;
	private string _text = "";
	private string _oldText = "";
	private StatusKind _kind = StatusKind.Info;
	private StatusKind _oldKind = StatusKind.Info;
	private string _detail = "";
	private double _slide = 1;
	private double _turn;

	public StatusPanel()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		_step = Advance;
	}

	public StatusKind Kind => _kind;

	public string Status => _text;

	public void Show(StatusKind kind, string text, string detail = "")
	{
		_detail = detail;
		if (text != _text || kind != _kind)
		{
			_oldText = _text;
			_oldKind = _kind;
			_text = text;
			_kind = kind;
			_slide = Animator.Enabled && _oldText.Length > 0 ? 0 : 1;
			Animator.Run(_step);
		}
		Invalidate();
	}

	private bool Advance(double seconds)
	{
		if (IsDisposed)
		{
			return false;
		}
		_slide = Math.Min(1, _slide + seconds / SlideSeconds);
		_turn = (_turn + seconds * 300) % 360;
		Invalidate();
		return _slide < 1 || _kind == StatusKind.Busy;
	}

	private static Color ColorOf(StatusKind kind)
	{
		return kind == StatusKind.Problem ? Theme.Problem : Theme.Text;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		Color back = Parent?.BackColor ?? Theme.Panel;
		g.Clear(back);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		float scale = DeviceDpi / 96f;
		int sign = (int)(22 * scale);
		int gap = (int)(12 * scale);
		double t = Animator.Ease(_slide);

		using var detailFont = new Font(Theme.FontName, 9f);
		int detailHeight = _detail.Length > 0 ? TextRenderer.MeasureText(g, "Ag", detailFont).Height + (int)(2 * scale) : 0;
		var words = new Rectangle(sign + gap, 0, Math.Max(1, Width - sign - gap), Math.Max(1, Height - detailHeight));
		const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl | TextFormatFlags.PreserveGraphicsClipping;
		int shift = (int)(8 * scale);

		// Words of several lines are not centred by the text drawing itself: the box is, by their measured height.
		Rectangle Place(string text, int offset)
		{
			int height = Math.Min(words.Height, TextRenderer.MeasureText(g, text, Font, new Size(words.Width, int.MaxValue), flags).Height);
			return new Rectangle(words.Left, (words.Height - height) / 2 + offset, words.Width, height);
		}

		g.SetClip(new Rectangle(0, 0, Width, words.Height));
		if (t < 1 && _oldText.Length > 0)
		{
			TextRenderer.DrawText(g, _oldText, Font, Place(_oldText, -(int)(shift * t)), Animator.Mix(ColorOf(_oldKind), back, t), flags);
		}
		TextRenderer.DrawText(g, _text, Font, Place(_text, (int)(shift * (1 - t))), Animator.Mix(back, ColorOf(_kind), t), flags);
		g.ResetClip();

		if (_detail.Length > 0)
		{
			var line = new Rectangle(words.Left, Height - detailHeight, words.Width, detailHeight);
			TextRenderer.DrawText(g, _detail, detailFont, line, Theme.Muted, TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
		}

		DrawSign(g, new RectangleF(0.5f, (words.Height - sign) / 2f, sign - 1, sign - 1), scale, back, t);
	}

	private void DrawSign(Graphics g, RectangleF box, float scale, Color back, double appear)
	{
		float stroke = Math.Max(2f, 2.2f * scale);
		float cx = box.Left + box.Width / 2;
		float cy = box.Top + box.Height / 2;
		float r = box.Width / 2;
		RectangleF ring = RectangleF.Inflate(box, -stroke / 2, -stroke / 2);
		if (_kind == StatusKind.Busy)
		{
			using var rest = new Pen(Theme.Border, stroke);
			using var arc = new Pen(Theme.Gold, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round };
			g.DrawEllipse(rest, ring);
			g.DrawArc(arc, ring, (float)_turn, 100);
			return;
		}
		// The other signs come in with the words.
		Color color = Animator.Mix(back, _kind == StatusKind.Problem ? Theme.Problem : _kind == StatusKind.Info ? Theme.Muted : Theme.Gold, appear);
		using var pen = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
		g.DrawEllipse(pen, ring);
		switch (_kind)
		{
			case StatusKind.Ok:
				g.DrawLines(pen, new[] { new PointF(cx - r * 0.42f, cy + r * 0.02f), new PointF(cx - r * 0.1f, cy + r * 0.34f), new PointF(cx + r * 0.44f, cy - r * 0.28f) });
				break;
			case StatusKind.Offer:
				g.DrawLine(pen, cx, cy - r * 0.45f, cx, cy + r * 0.4f);
				g.DrawLines(pen, new[] { new PointF(cx - r * 0.34f, cy + r * 0.08f), new PointF(cx, cy + r * 0.42f), new PointF(cx + r * 0.34f, cy + r * 0.08f) });
				break;
			case StatusKind.Problem:
				g.DrawLine(pen, cx, cy - r * 0.48f, cx, cy + r * 0.08f);
				g.DrawLine(pen, cx, cy + r * 0.42f, cx, cy + r * 0.43f);
				break;
			default:
				g.DrawLine(pen, cx, cy - r * 0.42f, cx, cy - r * 0.41f);
				g.DrawLine(pen, cx, cy - r * 0.08f, cx, cy + r * 0.45f);
				break;
		}
	}
}

// The colours of the drop-down menu (the download source).
internal sealed class DarkMenuColors : ProfessionalColorTable
{
	public override Color ToolStripDropDownBackground => Theme.Panel;

	public override Color MenuBorder => Theme.Border;

	public override Color MenuItemBorder => Theme.Border;

	public override Color MenuItemSelected => Theme.PanelRaised;

	public override Color ImageMarginGradientBegin => Theme.Panel;

	public override Color ImageMarginGradientMiddle => Theme.Panel;

	public override Color ImageMarginGradientEnd => Theme.Panel;
}

// The top of the window: the CASTLE STORY++ logo, the launcher's version and a battlement of gold.
internal sealed class HeaderBar : Control
{
	public string VersionText { get; set; } = "";

	public string Tagline { get; set; } = "";

	public HeaderBar()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		g.Clear(Theme.Header);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		float scale = DeviceDpi / 96f;
		int pad = (int)(24 * scale);

		using var logoFont = new Font("Segoe UI Black", 24f, FontStyle.Regular);
		using var smallFont = new Font(Theme.FontName, 9f);
		const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.Left | TextFormatFlags.Top;
		Size castle = TextRenderer.MeasureText(g, "CASTLE STORY", logoFont, new Size(int.MaxValue, int.MaxValue), flags);
		int top = (int)(10 * scale);
		int shadow = (int)Math.Ceiling(2 * scale);
		// A dark shadow under the white letters gives them the game's chunky look.
		TextRenderer.DrawText(g, "CASTLE STORY", logoFont, new Point(pad + shadow, top + shadow), Color.FromArgb(0x0a, 0x0f, 0x16), flags);
		TextRenderer.DrawText(g, "CASTLE STORY", logoFont, new Point(pad, top), Theme.Text, flags);
		TextRenderer.DrawText(g, "++", logoFont, new Point(pad + castle.Width + (int)(4 * scale), top), Theme.Gold, flags);
		TextRenderer.DrawText(g, Tagline, smallFont, new Point(pad + 2, top + castle.Height), Theme.Muted, flags);

		if (VersionText.Length > 0)
		{
			using var versionFont = new Font(Theme.FontName, 10f, FontStyle.Bold);
			Size size = TextRenderer.MeasureText(g, VersionText, versionFont, new Size(int.MaxValue, int.MaxValue), flags);
			int chipWidth = size.Width + (int)(24 * scale);
			var chip = new Rectangle(Width - pad - chipWidth, top + (int)(10 * scale), chipWidth, size.Height + (int)(10 * scale));
			using (GraphicsPath path = ThemedButton.Rounded(chip, chip.Height / 2))
			using (var pen = new Pen(Theme.Gold))
			{
				g.DrawPath(pen, path);
			}
			TextRenderer.DrawText(g, VersionText, versionFont, chip, Theme.Gold, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
		}

		// The battlement along the bottom edge.
		int tooth = (int)(14 * scale);
		int height = (int)(6 * scale);
		using var gold = new SolidBrush(Theme.Gold);
		g.SmoothingMode = SmoothingMode.None;
		g.FillRectangle(gold, 0, Height - height, Width, Math.Max(2, height / 3));
		for (int x = 0; x < Width; x += tooth * 2)
		{
			g.FillRectangle(gold, x, Height - height - (int)(4 * scale), tooth, (int)(4 * scale) + height / 3);
		}
	}
}
