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

internal enum ButtonKind
{
	Primary,
	Outline,
	Quiet,
	Danger
}

// A flat button with hover and pressed states, drawn by hand so it also looks right when disabled.
internal sealed class ThemedButton : Button
{
	private bool _hover;
	private bool _down;

	public ButtonKind Kind { get; set; } = ButtonKind.Quiet;

	public ThemedButton()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		FlatStyle = FlatStyle.Flat;
		Cursor = Cursors.Hand;
		UseVisualStyleBackColor = false;
	}

	protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }

	protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }

	protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }

	protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

	protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

	protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }

	protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		g.Clear(Parent?.BackColor ?? Theme.Background);
		g.SmoothingMode = SmoothingMode.AntiAlias;
		Rectangle box = new Rectangle(0, 0, Width - 1, Height - 1);
		Color fill, border, text;
		bool on = Enabled;
		switch (Kind)
		{
			case ButtonKind.Primary:
				fill = !on ? Theme.PanelRaised : _down ? Theme.GoldPressed : _hover ? Theme.GoldHover : Theme.Gold;
				border = !on ? Theme.Border : fill;
				text = on ? Theme.OnGold : Theme.Disabled;
				break;
			case ButtonKind.Outline:
				fill = !on ? Theme.Panel : _down ? Theme.GoldPressed : _hover ? Theme.PanelRaised : Theme.Panel;
				border = on ? Theme.Gold : Theme.Border;
				text = !on ? Theme.Disabled : _down ? Theme.OnGold : Theme.Gold;
				break;
			case ButtonKind.Danger:
				fill = on && _hover ? Theme.PanelRaised : Theme.Panel;
				border = on && _hover ? Theme.Problem : Theme.Border;
				text = on ? Theme.Problem : Theme.Disabled;
				break;
			default:
				fill = !on ? Theme.Panel : _down ? Theme.Border : _hover ? Theme.PanelRaised : Theme.Panel;
				border = on && _hover ? Theme.Muted : Theme.Border;
				text = on ? Theme.Text : Theme.Disabled;
				break;
		}
		int radius = Math.Max(4, Height / 9);
		using (GraphicsPath path = Rounded(box, radius))
		using (var brush = new SolidBrush(fill))
		using (var pen = new Pen(border))
		{
			g.FillPath(brush, path);
			g.DrawPath(pen, path);
		}
		if (Focused && ShowFocusCues && on)
		{
			using var focus = new Pen(Theme.Text) { DashStyle = DashStyle.Dot };
			using GraphicsPath inner = Rounded(Rectangle.Inflate(box, -3, -3), Math.Max(2, radius - 2));
			g.DrawPath(focus, inner);
		}
		TextRenderer.DrawText(g, Text, Font, ClientRectangle, text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
	}

	internal static GraphicsPath Rounded(Rectangle r, int radius)
	{
		int d = radius * 2;
		var path = new GraphicsPath();
		path.AddArc(r.X, r.Y, d, d, 180, 90);
		path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
		path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
		path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
		path.CloseFigure();
		return path;
	}
}

// A gold progress bar; Style Marquee runs a band to and fro.
internal sealed class GoldProgress : Control
{
	private readonly System.Windows.Forms.Timer _tick = new System.Windows.Forms.Timer { Interval = 25 };
	private int _value;
	private ProgressBarStyle _style = ProgressBarStyle.Blocks;
	private double _phase;

	public GoldProgress()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
		_tick.Tick += (_, _) => { _phase = (_phase + 0.018) % 2; Invalidate(); };
	}

	// 0 to 1000.
	public int Value
	{
		get => _value;
		set { _value = Math.Clamp(value, 0, 1000); Invalidate(); }
	}

	public ProgressBarStyle Style
	{
		get => _style;
		set
		{
			_style = value;
			_tick.Enabled = value == ProgressBarStyle.Marquee && !DesignMode;
			Invalidate();
		}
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
		int width;
		int left = 0;
		if (_style == ProgressBarStyle.Marquee)
		{
			width = Width / 4;
			double t = _phase <= 1 ? _phase : 2 - _phase;
			left = (int)((Width - width) * t);
		}
		else
		{
			width = (int)((Width - 1) * (_value / 1000.0));
		}
		if (width > 1)
		{
			var fill = new Rectangle(left, 0, Math.Min(width, Width - 1 - left), Height - 1);
			using GraphicsPath path = ThemedButton.Rounded(fill, radius);
			using var brush = new LinearGradientBrush(fill, Theme.GoldHover, Theme.GoldPressed, LinearGradientMode.Vertical);
			g.FillPath(brush, path);
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_tick.Dispose();
		}
		base.Dispose(disposing);
	}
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
