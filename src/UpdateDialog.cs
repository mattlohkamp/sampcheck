using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SampCheck
{
    /// <summary>Looks for a newer release, says what it found, and updates if asked to.</summary>
    public class UpdateDialog : Form
    {
        // What it does to the world, so that the tests can stand in for it.
        public Func<Updates> Latest = Updates.Latest;
        public Func<Updates, Action<int>, string> Download = (u, progress) => u.Download(progress);
        public Func<string, int> Install = setup => { using (Process p = Process.Start(setup, Updates.SetupArguments())) { p.WaitForExit(); return p.ExitCode; } };
        public Action OpenPage = () => { using (Process.Start(Updates.Page)) { } };
        public bool Installed = Updates.Installed;
        public string Current = Updates.Current;

        /// <summary>Given the latest release, or null if there is none, whenever GitHub answers.</summary>
        public event Action<Updates> Checked;

        class Progress : Canvas
        {
            int percent;
            public int Percent { get { return percent; } set { percent = value; Invalidate(); } }
            protected override void OnPaint(PaintEventArgs e)
            {
                using (var b = new SolidBrush(Theme.Env)) e.Graphics.FillRectangle(b, 0, 0, ClientSize.Width * percent / 100f, ClientSize.Height);
            }
        }

        readonly Label heading = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
        readonly Label detail = new Label { AutoSize = true, Margin = new Padding(0), ForeColor = Theme.Dim };
        readonly Progress bar = new Progress { Dock = DockStyle.None, Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 6, BackColor = Theme.Field, Margin = new Padding(0, 12, 0, 0) };
        readonly Button yes = Theme.Button(""), no = Theme.Button("");
        Action onYes;
        volatile bool closed;

        public UpdateDialog()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9f);
            heading.Font = new Font("Segoe UI Semibold", 11f);
            Text = "SampCheck update";
            BackColor = Theme.Back; ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = ShowInTaskbar = ShowIcon = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 160);
            heading.MaximumSize = detail.MaximumSize = new Size(388, 0);

            var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            foreach (Button b in new[] { no, yes })
            {
                b.TabStop = true; b.Padding = new Padding(8, 1, 8, 1); b.Margin = new Padding(8, 0, 0, 0);
                b.BackColor = Theme.Field; b.ForeColor = Theme.Text;
                buttons.Controls.Add(b);
            }
            yes.TabIndex = 0; no.TabIndex = 1;
            var all = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(16, 14, 16, 14) };
            all.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 5; i++) all.RowStyles.Add(i == 3 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            all.Controls.Add(heading, 0, 0);
            all.Controls.Add(detail, 0, 1);
            all.Controls.Add(bar, 0, 2);
            all.Controls.Add(buttons, 0, 4);
            Controls.Add(all);
            CancelButton = no;
            yes.Click += delegate { onYes(); };
            no.Click += delegate { Close(); };
            FormClosed += delegate { closed = true; };
            Say("Checking for updates...", "", null, null, "Cancel");
            ResumeLayout(true);
        }

        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkTitle(this); }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Check(); }

        void Say(string head, string text, string yesText, Action action, string noText)
        {
            heading.Text = head; detail.Text = text;
            bar.Visible = false;
            onYes = action;
            yes.Visible = yesText != null; yes.Text = yesText ?? "";
            no.Visible = noText != null; no.Text = noText ?? "";
            AcceptButton = yesText != null ? yes : no;
            ActiveControl = yesText != null ? yes : no;
        }

        /// <summary>Does the slow part in the background, then the rest here, unless the dialog has been closed.</summary>
        void Work<T>(Func<T> slow, Action<T> then, Action<string> failed)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                T result = default(T); string problem = null;
                try { result = slow(); }
                catch (Exception e) { problem = e.Message.Trim(); }
                Later(() => { if (problem == null) then(result); else failed(problem); });
            });
        }

        void Later(Action action)
        {
            try { BeginInvoke((Action)(() => { if (!closed) action(); })); }
            catch (InvalidOperationException) { }
        }

        void Check()
        {
            Say("Checking for updates...", "", null, null, "Cancel");
            Work(Latest, u =>
            {
                if (Checked != null) Checked(u);
                if (u == null || !Updates.IsNewer(u.Version, Current)) Say("SampCheck is up to date", "You have version " + Current + ".", null, null, "OK");
                else if (Installed && u.Setup != null)
                    Say("Version " + u.Version + " is available", "You have version " + Current + ". SampCheck will close and open again to update, and your settings are kept.", "Update now", () => Fetch(u), "Not now");
                else Say("Version " + u.Version + " is available", "You have version " + Current + ". You can get the new one from the download page.", "Open download page", Page, "Not now");
            }, problem => Say("Can't check for updates", problem, "Try again", Check, "Close"));
        }

        void Fetch(Updates u)
        {
            Say("Downloading version " + u.Version + "...", "", null, null, "Cancel");
            bar.Percent = 0; bar.Visible = true;
            int shown = 0;
            Work(() => Download(u, percent =>
            {
                if (closed) throw new OperationCanceledException();
                if (percent != shown) { shown = percent; Later(() => bar.Percent = percent); }
            }), Run, problem => Say("Can't download the update", problem, "Open download page", Page, "Close"));
        }

        // The installer closes SampCheck once it is ready. Still being here when it ends means that it was cancelled or went wrong.
        void Run(string setup)
        {
            Say("Installing the update...", "SampCheck will close and open again.", null, null, null);
            Action<string> failed = problem => Say("The update wasn't installed", problem, "Open download page", Page, "Close");
            Work(() => Install(setup), code => failed("The installer was cancelled or couldn't finish. You still have version " + Current + "."), failed);
        }

        void Page()
        {
            try { OpenPage(); Close(); }
            catch (Exception e) { Say("Can't open the download page", e.Message.Trim(), null, null, "Close"); }
        }
    }
}
