using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SampCheck
{
    public enum Look { Windows, Light, Dark }

    /// <summary>A control or window that has colours of its own to set when the theme changes.</summary>
    public interface IThemed { void ApplyTheme(); }

    /// <summary>The colours, light or dark. Light ones are Windows' own system colours. Windows has no dark set of those for apps like this one, so the dark ones are ours,
    /// but in both the standard controls are drawn by Windows' own themes. A contrast theme wins over everything.</summary>
    public static class Theme
    {
        public static Look Choice { get; private set; }
        public static bool Dark { get; private set; }

        // Behind the controls, behind lists and pictures, and in boxes to type in. Strong stands out most, Dim is for less important text, Off for what is switched off.
        public static Color Back, Panel, Field, Text, Strong, Dim, Off, Grid, Picked, PickedText;
        public static Color Wave, Env, Loop;        // these mean something, so they are the same colours everywhere, only darker on white

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern IntPtr OpenThemeData(IntPtr h, string classes);
        [DllImport("uxtheme.dll")] static extern int CloseThemeData(IntPtr theme);
        [DllImport("uxtheme.dll")] static extern int DrawThemeBackground(IntPtr theme, IntPtr dc, int part, int state, ref Box box, IntPtr clip);
        // Windows never documented these, but Explorer and many others use them. They make the menus and file dialogs that Windows itself shows dark or light.
        [DllImport("uxtheme.dll", EntryPoint = "#135")] static extern int SetPreferredAppMode(int mode);
        [DllImport("uxtheme.dll", EntryPoint = "#136")] static extern void FlushMenuThemes();

        [StructLayout(LayoutKind.Sequential)] struct Box { public int Left, Top, Right, Bottom; }

        static string shown = "";

        static Theme() { Set(Look.Windows); }

        /// <summary>Picks the colours, and says whether any of them are different now. The windows still have to be told with Apply.</summary>
        public static bool Set(Look choice)
        {
            Choice = choice;
            bool contrast = SystemInformation.HighContrast;
            Dark = !contrast && (choice == Look.Dark || (choice == Look.Windows && WindowsIsDark()));
            if (Dark)
            {
                Back = Color.FromArgb(30, 30, 32); Panel = Color.FromArgb(22, 22, 24); Field = Color.FromArgb(44, 44, 48);
                Text = Color.FromArgb(225, 225, 225); Strong = Color.White; Dim = Color.FromArgb(150, 150, 155); Off = Color.FromArgb(105, 105, 110); Grid = Color.FromArgb(52, 52, 56);
                Picked = Color.FromArgb(62, 62, 68); PickedText = Color.White;
                Wave = Color.FromArgb(110, 200, 255); Env = Color.FromArgb(255, 180, 90); Loop = Color.FromArgb(120, 220, 140);
            }
            else
            {
                Back = SystemColors.Control; Panel = Field = SystemColors.Window;
                Text = SystemColors.ControlText; Strong = SystemColors.WindowText;
                Dim = contrast ? SystemColors.WindowText : SystemColors.GrayText;
                Off = contrast ? SystemColors.GrayText : SystemColors.ControlDark;
                Grid = contrast ? SystemColors.GrayText : SystemColors.ControlLight;
                Picked = contrast ? SystemColors.Highlight : SystemColors.ControlLight; PickedText = contrast ? SystemColors.HighlightText : SystemColors.MenuText;
                Wave = contrast ? SystemColors.WindowText : Color.FromArgb(0, 103, 192);
                Env = contrast ? SystemColors.HotTrack : Color.FromArgb(190, 90, 0);
                Loop = contrast ? SystemColors.Highlight : Color.FromArgb(16, 124, 32);
            }
            ToolStripManager.Renderer = new MenuRenderer();
            if (Environment.OSVersion.Version.Build >= 18362)
                try { SetPreferredAppMode(choice == Look.Windows ? 1 : Dark ? 2 : 3); FlushMenuThemes(); } catch (EntryPointNotFoundException) { }

            string was = shown;
            shown = Dark + " " + contrast;
            foreach (Color c in new[] { Back, Panel, Text, Dim, Off, Grid, Picked, PickedText, Env, Loop }) shown += " " + c.ToArgb();
            return shown != was;
        }

        /// <summary>Whether apps are set to dark in Windows. A test can put its own in.</summary>
        public static Func<bool> WindowsIsDark = () =>
        {
            try { return 0.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)); }
            catch (Exception) { return false; }
        };

        /// <summary>Colours a window or control and everything in it.</summary>
        public static void Apply(Control c)
        {
            var form = c as Form;
            if (form != null)
            {
                c.BackColor = Back; c.ForeColor = Text;
                int dark = Dark ? 1 : 0;
                if (form.IsHandleCreated) DwmSetWindowAttribute(form.Handle, 20, ref dark, 4);
            }
            else if (c is TextBox || c is NumericUpDown || c is ComboBox) { c.BackColor = Field; c.ForeColor = Text; }
            if (c is TextBox || c is NumericUpDown || c is ComboBox || c is ButtonBase || c is ScrollBar || c is TreeView)
            {
                c.HandleCreated -= Restyle; c.HandleCreated += Restyle;
                if (c.IsHandleCreated) Restyle(c, null);
            }
            if (c is NumericUpDown)
            {
                Control arrows = c.Controls[0];
                arrows.HandleCreated -= Restyle; arrows.HandleCreated += Restyle;
                if (arrows.IsHandleCreated) Restyle(arrows, null);
                arrows.Paint -= DrawArrows; arrows.Paint += DrawArrows;
            }
            else foreach (Control child in c.Controls) Apply(child);
            var own = c as IThemed;
            if (own != null) own.ApplyTheme();
            c.Invalidate(true);
        }

        // Windows' own themes for its controls.
        static void Restyle(object control, EventArgs e)
        {
            var c = (Control)control;
            bool box = c is ComboBox || (c is TextBox && !((TextBox)c).Multiline);
            SetWindowTheme(c.Handle, Dark ? (box ? "DarkMode_CFD" : "DarkMode_Explorer") : c is TreeView ? "Explorer" : null, null);
            if (c is TreeView) Tip(SendMessage(c.Handle, 0x1119, IntPtr.Zero, IntPtr.Zero));
        }

        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);
        static void Tip(IntPtr h) { if (h != IntPtr.Zero) SetWindowTheme(h, Dark ? "DarkMode_Explorer" : null, null); }

        /// <summary>Draws part of a standard control the way Windows does, in the theme the control has. False if Windows has none, such as with a contrast theme.</summary>
        public static bool Draw(Graphics g, Control c, string kind, int part, int state, Rectangle r)
        {
            IntPtr theme = OpenThemeData(c.Handle, kind);
            if (theme == IntPtr.Zero) return false;
            IntPtr dc = g.GetHdc();
            try
            {
                var box = new Box { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
                return DrawThemeBackground(theme, dc, part, state, ref box, IntPtr.Zero) == 0;
            }
            finally { g.ReleaseHdc(dc); CloseThemeData(theme); }
        }

        // .NET always draws a number box's arrows light, so draw them again on top.
        static void DrawArrows(object sender, PaintEventArgs e)
        {
            var c = (Control)sender;
            if (!Dark) return;
            Point m = c.PointToClient(Control.MousePosition);
            using (var back = new SolidBrush(Field)) e.Graphics.FillRectangle(back, c.ClientRectangle);
            for (int i = 0; i < 2; i++)
            {
                int half = c.Height / 2;
                var r = new Rectangle(0, i * half, c.Width, i == 0 ? half : c.Height - half);
                Draw(e.Graphics, c, "Spin", i + 1, !c.Enabled ? 4 : !r.Contains(m) ? 1 : (Control.MouseButtons & MouseButtons.Left) != 0 ? 3 : 2, r);
            }
        }

        /// <summary>A tooltip in the app's colours.</summary>
        public static ToolTip Tips()
        {
            var t = new ToolTip { OwnerDraw = true };
            t.Draw += (o, e) =>
            {
                using (var fill = new SolidBrush(Field)) e.Graphics.FillRectangle(fill, e.Bounds);
                using (var edge = new Pen(Off)) e.Graphics.DrawRectangle(edge, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
                TextRenderer.DrawText(e.Graphics, e.ToolTipText, e.Font, e.Bounds, Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
            return t;
        }

        class MenuRenderer : ToolStripProfessionalRenderer
        {
            public MenuRenderer() : base(new MenuColours()) { RoundedEdges = false; }

            static Color Ink(ToolStripItem i) { return !i.Enabled ? Dark ? Off : SystemColors.GrayText : i.Selected ? PickedText : Text; }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = Ink(e.Item); base.OnRenderItemText(e); }
            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Ink(e.Item); base.OnRenderArrow(e); }
            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                using (var font = new Font("Segoe MDL2 Assets", 9f))
                    TextRenderer.DrawText(e.Graphics, "\uE73E", font, e.ImageRectangle, Ink(e.Item), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        class MenuColours : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Panel; } }
            public override Color ImageMarginGradientBegin { get { return Panel; } }
            public override Color ImageMarginGradientMiddle { get { return Panel; } }
            public override Color ImageMarginGradientEnd { get { return Panel; } }
            public override Color MenuBorder { get { return Off; } }
            public override Color MenuItemBorder { get { return Picked; } }
            public override Color MenuItemSelected { get { return Picked; } }
            public override Color SeparatorDark { get { return Grid; } }
            public override Color SeparatorLight { get { return Panel; } }
        }

        public static Button Button(string text)
        {
            return new ThemedButton { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.Left, Margin = new Padding(4, 1, 0, 1), Padding = new Padding(3, 1, 3, 1), TabStop = false };
        }
    }

    /// <summary>Windows' own button, except that its text can be any colour. The dark one would be light otherwise.</summary>
    public class ThemedButton : Button
    {
        bool faded;
        /// <summary>Looks disabled, but still says why when pointed at.</summary>
        public bool Faded { get { return faded; } set { if (faded != value) { faded = value; Invalidate(); } } }

        bool over;
        protected override void OnMouseEnter(EventArgs e) { over = true; base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { over = false; base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (var back = new SolidBrush(Parent == null ? Theme.Back : Parent.BackColor)) g.FillRectangle(back, ClientRectangle);
            bool pressed = over && Capture && (MouseButtons & MouseButtons.Left) != 0;
            if (!Theme.Draw(g, this, "Button", 1, !Enabled || faded ? 4 : pressed ? 3 : over ? 2 : IsDefault ? 5 : 1, ClientRectangle))
                ControlPaint.DrawButton(g, ClientRectangle, !Enabled || faded ? ButtonState.Inactive : pressed ? ButtonState.Pushed : ButtonState.Normal);
            Rectangle area = ClientRectangle;
            if (Image != null)      // left of the text, and centred together with it
            {
                int gap = Image.Width / 4, wide = Image.Width + gap + TextRenderer.MeasureText(g, Text, Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                int x = (Width - wide) / 2;
                g.DrawImage(Image, x, (Height - Image.Height) / 2, Image.Width, Image.Height);
                area = new Rectangle(x + Image.Width + gap, 0, wide - Image.Width - gap, Height);
            }
            TextRenderer.DrawText(g, Text, Font, area, Enabled && !faded ? ForeColor : Theme.Off, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | (Image == null ? 0 : TextFormatFlags.NoPadding));
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -3, -3), ForeColor, Theme.Field);
        }
    }

    /// <summary>Windows' own checkbox, with text of any colour.</summary>
    public class ThemedCheck : CheckBox
    {
        bool over;
        protected override void OnMouseEnter(EventArgs e) { over = true; base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { over = false; base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (var back = new SolidBrush(BackColor)) g.FillRectangle(back, ClientRectangle);
            int size = CheckBoxRenderer.GetGlyphSize(g, System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedNormal).Width;
            var box = new Rectangle(0, (Height - size) / 2, size, size);
            bool pressed = over && Capture && (MouseButtons & MouseButtons.Left) != 0;
            if (!Theme.Draw(g, this, "Button", 3, (Checked ? 4 : 0) + (!Enabled ? 4 : pressed ? 3 : over ? 2 : 1), box))
                ControlPaint.DrawCheckBox(g, box, (Checked ? ButtonState.Checked : 0) | (Enabled ? 0 : ButtonState.Inactive));
            var area = new Rectangle(size + 1, 0, Width - size - 1, Height);
            TextRenderer.DrawText(g, Text, Font, area, Enabled ? ForeColor : Theme.Off, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, area, ForeColor, BackColor);
        }
    }
}
