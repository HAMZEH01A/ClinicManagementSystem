using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using ClinicManagementSystem.Models;

namespace ClinicManagementSystem.UI
{
    /// <summary>
    /// One place for the app's look: colour palette, fonts and small helpers that style
    /// standard WinForms controls at runtime (no third-party UI libraries).
    /// Styling only: nothing here touches data, validation, roles or event logic.
    /// </summary>
    public static class Theme
    {
        // ── Palette (slate + teal) ───────────────────────────────────────────
        public static readonly Color Sidebar      = Color.FromArgb(15, 23, 42);
        public static readonly Color SidebarHover = Color.FromArgb(30, 41, 59);
        public static readonly Color SidebarText  = Color.FromArgb(203, 213, 225);
        public static readonly Color Primary      = Color.FromArgb(13, 148, 136);
        public static readonly Color PrimaryHover = Color.FromArgb(15, 118, 110);
        public static readonly Color Background   = Color.FromArgb(248, 250, 252);
        public static readonly Color Surface      = Color.FromArgb(255, 255, 255);
        public static readonly Color Border       = Color.FromArgb(226, 232, 240);
        public static readonly Color TextPrimary  = Color.FromArgb(15, 23, 42);
        public static readonly Color TextMuted    = Color.FromArgb(100, 116, 139);
        public static readonly Color Danger       = Color.FromArgb(220, 38, 38);
        public static readonly Color Warning      = Color.FromArgb(217, 119, 6);
        public static readonly Color Success      = Color.FromArgb(22, 163, 74);
        public static readonly Color Info         = Color.FromArgb(37, 99, 235);
        public static readonly Color ReadOnlyBg   = Color.FromArgb(241, 245, 249);

        // Derived tints used for selection, hover and pills
        public static readonly Color PrimaryTint  = Color.FromArgb(204, 251, 241);
        public static readonly Color DangerHover  = Color.FromArgb(185, 28, 28);
        public static readonly Color DangerTint   = Color.FromArgb(254, 226, 226);
        public static readonly Color SuccessTint  = Color.FromArgb(220, 252, 231);
        public static readonly Color DividerDark  = Color.FromArgb(30, 41, 59);
        public static readonly Color SidebarMuted = Color.FromArgb(148, 163, 184);

        /// <summary>Chart series colours, all taken from (or shades of) the palette.</summary>
        public static readonly Color[] ChartColors =
        {
            Primary, Info, Warning, Success, Danger, PrimaryHover, Color.FromArgb(29, 78, 216), TextMuted
        };

        // ── Fonts (created once, live for the whole app) ─────────────────────
        public static readonly Font Body          = new Font("Segoe UI", 10F);
        public static readonly Font BodySemibold  = new Font("Segoe UI Semibold", 10F);
        public static readonly Font PageTitle     = new Font("Segoe UI Semibold", 18F);
        public static readonly Font Greeting      = new Font("Segoe UI Semibold", 20F);
        public static readonly Font SectionTitle  = new Font("Segoe UI Semibold", 11F);
        public static readonly Font HeaderTitle   = new Font("Segoe UI Semibold", 13F);
        public static readonly Font FieldLabel    = new Font("Segoe UI Semibold", 9F);
        public static readonly Font Small         = new Font("Segoe UI", 9F);
        public static readonly Font Caption       = new Font("Segoe UI Semibold", 7.5F);
        public static readonly Font ButtonFont    = new Font("Segoe UI Semibold", 10F);
        public static readonly Font ButtonSmall   = new Font("Segoe UI Semibold", 9.5F);
        public static readonly Font GridHeader    = new Font("Segoe UI Semibold", 9.5F);
        public static readonly Font GridCell      = new Font("Segoe UI", 9.5F);
        public static readonly Font GridCellBold  = new Font("Segoe UI Semibold", 9.5F);
        public static readonly Font PillFont      = new Font("Segoe UI Semibold", 8.5F);
        public static readonly Font KpiTitle      = new Font("Segoe UI Semibold", 8.5F);

        private static readonly Dictionary<float, Font> KpiValueFonts = new Dictionary<float, Font>();

        /// <summary>Scales a logical (96-dpi) pixel value to the control's DPI.</summary>
        public static int S(Control c, int px) => (int)Math.Round(px * (c?.DeviceDpi ?? 96) / 96f);

        // ── Status colours (Appointments, Dashboard, Waiting Queue) ──────────
        public static Color StatusColor(string status)
        {
            switch (status)
            {
                case Appointment.StatusScheduled:      return Info;
                case Appointment.StatusWaiting:        return Warning;
                case Appointment.StatusInConsultation: return Primary;
                case Appointment.StatusCompleted:      return Success;
                case Appointment.StatusCancelled:      return Danger;
                default:                               return TextPrimary;
            }
        }

        /// <summary>Mixes <paramref name="color"/> into <paramref name="background"/> (amount 0..1).</summary>
        public static Color Blend(Color color, Color background, double amount)
        {
            int Mix(int a, int b) => (int)Math.Round(b + (a - b) * amount);
            return Color.FromArgb(Mix(color.R, background.R), Mix(color.G, background.G), Mix(color.B, background.B));
        }

        // ── Low-level helpers ────────────────────────────────────────────────
        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Max(1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>Turns on double buffering (and repaint-on-resize) for a control that repaints often.</summary>
        public static void EnableDoubleBuffer(Control c)
        {
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                           ?.SetValue(c, true);
            typeof(Control).GetMethod("SetStyle", BindingFlags.Instance | BindingFlags.NonPublic)
                           ?.Invoke(c, new object[] { ControlStyles.ResizeRedraw, true });
        }

        /// <summary>
        /// Runs a styling pass with layout suspended on the given hosts (the form and its main panels),
        /// then resumes them innermost-first with one real layout each, so the screen is arranged once
        /// instead of after every property change.
        /// </summary>
        public static void BatchLayout(Action apply, params Control[] hosts)
        {
            foreach (Control h in hosts) h?.SuspendLayout();
            try { apply(); }
            finally
            {
                for (int i = hosts.Length - 1; i >= 0; i--) hosts[i]?.ResumeLayout(true);
            }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr region, uint flags);

        /// <summary>
        /// Freezes (false) or releases (true) all drawing of a control and everything inside it
        /// (WM_SETREDRAW). While frozen the old picture stays on screen; on release the whole area
        /// is repainted once, so a screen switch never shows half-drawn controls.
        /// </summary>
        public static void SetRedraw(Control c, bool on)
        {
            if (!c.IsHandleCreated) return;
            SendMessage(c.Handle, 0x000B /* WM_SETREDRAW */, (IntPtr)(on ? 1 : 0), IntPtr.Zero);
            if (on)
                RedrawWindow(c.Handle, IntPtr.Zero, IntPtr.Zero,
                    0x0001 | 0x0004 | 0x0080 | 0x0400);   // RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_FRAME
        }

        /// <summary>Clips a control to a rounded rectangle, kept in sync with its size.</summary>
        public static void RoundCorners(Control c, int radius)
        {
            void Apply()
            {
                if (c.Width <= 0 || c.Height <= 0) return;
                using (GraphicsPath p = RoundedRect(new RectangleF(0, 0, c.Width, c.Height), S(c, radius)))
                {
                    Region old = c.Region;
                    c.Region = new Region(p);
                    old?.Dispose();
                }
            }
            c.SizeChanged += (s, e) => Apply();
            Apply();
        }

        /// <summary>Draws a 1px <see cref="Border"/> outline on top of whatever the control painted.</summary>
        public static void AddBorder(Control c)
        {
            c.Paint += (s, e) =>
            {
                using (var pen = new Pen(Border))
                    e.Graphics.DrawRectangle(pen, 0, 0, c.ClientSize.Width - 1, c.ClientSize.Height - 1);
            };
        }

        // ── Text ─────────────────────────────────────────────────────────────
        public static void StyleTitle(Label l)
        {
            l.Font = PageTitle;
            l.ForeColor = TextPrimary;
        }

        public static void StyleSectionTitle(Label l)
        {
            l.Font = SectionTitle;
            l.ForeColor = TextPrimary;
        }

        public static void StyleLabelMuted(Label l)
        {
            l.Font = Small;
            l.ForeColor = TextMuted;
        }

        /// <summary>Label shown above an input.</summary>
        public static void StyleFieldLabel(Control l)
        {
            l.Font = FieldLabel;
            l.ForeColor = TextMuted;
        }

        /// <summary>Spreads the letters of a short caption ("MAIN MODULES") with thin spaces.</summary>
        public static string LetterSpaced(string text) =>
            string.Join(" ", (text ?? "").ToCharArray());

        /// <summary>Small rounded label ("pill"), resized to its text.</summary>
        public static void MakePill(Label l, Color back, Color fore)
        {
            l.AutoSize = false;
            l.BackColor = back;
            l.ForeColor = fore;
            l.Font = PillFont;
            l.TextAlign = ContentAlignment.MiddleCenter;
            void Fit()
            {
                Size sz = TextRenderer.MeasureText(l.Text, l.Font);
                l.Size = new Size(sz.Width + S(l, 20), Math.Max(S(l, 24), sz.Height + S(l, 6)));
            }
            l.TextChanged += (s, e) => Fit();
            Fit();
            RoundCorners(l, 12);
        }

        // ── Buttons ──────────────────────────────────────────────────────────
        private static void StyleButton(Button b, Color back, Color fore, Color hover, Color? border, Font font = null)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.UseVisualStyleBackColor = false;
            b.ForeColor = fore;
            b.Font = font ?? ButtonFont;
            b.Cursor = Cursors.Hand;
            b.TextAlign = ContentAlignment.MiddleCenter;
            b.FlatAppearance.BorderSize = border.HasValue ? 1 : 0;
            if (border.HasValue) b.FlatAppearance.BorderColor = border.Value;
            b.FlatAppearance.MouseOverBackColor = hover;
            b.FlatAppearance.MouseDownBackColor = Blend(hover, Color.Black, 0.92);

            // Disabled filled buttons fade towards the surface so they clearly look inactive.
            Color disabled = border.HasValue ? back : Blend(back, Surface, 0.45);
            void Sync() => b.BackColor = b.Enabled ? back : disabled;
            b.EnabledChanged += (s, e) => Sync();
            Sync();
        }

        public static void StylePrimaryButton(Button b) =>
            StyleButton(b, Primary, Color.White, PrimaryHover, null);

        public static void StyleSecondaryButton(Button b) =>
            StyleButton(b, Surface, TextPrimary, ReadOnlyBg, Border);

        public static void StyleDangerButton(Button b) =>
            StyleButton(b, Danger, Color.White, DangerHover, null);

        /// <summary>Filled button in any palette colour (e.g. Success for "Complete").</summary>
        public static void StyleFilledButton(Button b, Color back) =>
            StyleButton(b, back, Color.White, Blend(back, Color.Black, 0.85), null);

        /// <summary>Quiet outline button (red text) that fills on hover: Logout.</summary>
        public static void StyleOutlineButton(Button b, Color back, Color fore, Color border, Color hoverBack, Color hoverFore)
        {
            StyleButton(b, back, fore, hoverBack, border);
            b.MouseEnter += (s, e) => b.ForeColor = hoverFore;
            b.MouseLeave += (s, e) => b.ForeColor = fore;
        }

        /// <summary>Sets the standard button height and a width that fits the text.</summary>
        public static void SizeButtonToText(Button b, int minWidth = 72)
        {
            Size sz = TextRenderer.MeasureText(b.Text, b.Font);
            b.Size = new Size(Math.Max(S(b, minWidth), sz.Width + S(b, 28)), S(b, 36));
        }

        // ── Inputs ───────────────────────────────────────────────────────────
        // Text boxes have no border of their own; the parent paints a padded, rounded box around them
        // (light grey, teal when focused). Combo boxes get the same outline drawn 1px outside them.
        private static readonly Dictionary<Control, List<Control>> OutlinedInputs = new Dictionary<Control, List<Control>>();

        /// <summary>Extra space the painted input box takes around the control itself.</summary>
        public static Padding InputPad(Control c)
        {
            if (c is TextBox t && t.BorderStyle == BorderStyle.None && IsOutlined(c))
                return new Padding(S(c, 8), S(c, 6), S(c, 8), S(c, 6));
            if (c is ComboBox && IsOutlined(c)) return new Padding(1);
            return Padding.Empty;
        }

        private static bool IsOutlined(Control c) =>
            c.Parent != null && OutlinedInputs.TryGetValue(c.Parent, out List<Control> list) && list.Contains(c);

        private static void Outline(Control c)
        {
            Control parent = c.Parent;
            if (parent == null) return;
            if (!OutlinedInputs.TryGetValue(parent, out List<Control> list))
            {
                list = new List<Control>();
                OutlinedInputs[parent] = list;
                parent.Paint += (s, e) => PaintOutlines(parent, e.Graphics);
                parent.Disposed += (s, e) => OutlinedInputs.Remove(parent);
            }
            if (list.Contains(c)) return;
            list.Add(c);

            void Repaint() => parent.Invalidate();
            c.LocationChanged += (s, e) => Repaint();
            c.SizeChanged += (s, e) => Repaint();
            c.VisibleChanged += (s, e) => Repaint();
            c.BackColorChanged += (s, e) => Repaint();
            c.EnabledChanged += (s, e) => Repaint();
            c.Enter += (s, e) => Repaint();
            c.Leave += (s, e) => Repaint();
        }

        private static void PaintOutlines(Control parent, Graphics g)
        {
            if (!OutlinedInputs.TryGetValue(parent, out List<Control> list)) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (Control c in list)
            {
                if (!c.Visible) continue;
                Padding pad = InputPad(c);
                var r = new RectangleF(c.Left - pad.Left + 0.5f, c.Top - pad.Top + 0.5f,
                                       c.Width + pad.Horizontal - 1f, c.Height + pad.Vertical - 1f);
                using (GraphicsPath path = RoundedRect(r, S(c, c is TextBox ? 6 : 3)))
                {
                    using (var fill = new SolidBrush(c.BackColor))
                        g.FillPath(fill, path);
                    using (var pen = new Pen(c.Focused ? Primary : Border, c.Focused ? 1.5f : 1f))
                        g.DrawPath(pen, path);
                }
            }
        }

        public static void StyleInput(params Control[] inputs)
        {
            foreach (Control c in inputs)
            {
                c.Font = Body;
                c.ForeColor = TextPrimary;
                switch (c)
                {
                    case TextBox t:
                        t.BorderStyle = BorderStyle.None;
                        void SyncText() => t.BackColor = t.ReadOnly || !t.Enabled ? ReadOnlyBg : Surface;
                        t.ReadOnlyChanged += (s, e) => SyncText();
                        t.EnabledChanged += (s, e) => SyncText();
                        SyncText();
                        Outline(t);
                        break;
                    case ComboBox cb:
                        cb.FlatStyle = FlatStyle.Flat;
                        void SyncCombo() => cb.BackColor = cb.Enabled ? Surface : ReadOnlyBg;
                        cb.EnabledChanged += (s, e) => SyncCombo();
                        SyncCombo();
                        Outline(cb);
                        break;
                    case DateTimePicker dtp:
                        dtp.CalendarTitleBackColor = Primary;
                        dtp.CalendarTitleForeColor = Color.White;
                        break;
                    case CheckBox chk:
                        chk.Font = Small;
                        chk.ForeColor = TextMuted;
                        break;
                }
            }
        }

        // ── Grids ────────────────────────────────────────────────────────────
        /// <summary>Flat, roomy DataGridView. ReadOnly / AllowUserToAddRows are left exactly as they are.</summary>
        public static void StyleGrid(DataGridView g)
        {
            g.BorderStyle = BorderStyle.None;
            g.BackgroundColor = Surface;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.GridColor = Border;
            g.RowHeadersVisible = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.AllowUserToResizeRows = false;

            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = S(g, 40);
            DataGridViewCellStyle h = g.ColumnHeadersDefaultCellStyle;
            h.BackColor = Surface;
            h.ForeColor = TextMuted;
            h.SelectionBackColor = Surface;
            h.SelectionForeColor = TextMuted;
            h.Font = GridHeader;
            h.Padding = new Padding(S(g, 8), 0, S(g, 8), 0);
            h.WrapMode = DataGridViewTriState.False;

            DataGridViewCellStyle c = g.DefaultCellStyle;
            c.BackColor = Surface;
            c.ForeColor = TextPrimary;
            c.Font = GridCell;
            c.SelectionBackColor = PrimaryTint;
            c.SelectionForeColor = TextPrimary;
            c.Padding = new Padding(S(g, 8), 0, S(g, 8), 0);
            c.WrapMode = DataGridViewTriState.False;

            g.AlternatingRowsDefaultCellStyle.BackColor = Background;
            g.AlternatingRowsDefaultCellStyle.SelectionBackColor = PrimaryTint;
            g.AlternatingRowsDefaultCellStyle.SelectionForeColor = TextPrimary;
            g.RowTemplate.Height = S(g, 38);

            // Thin divider under the header row, and a 1px outline around the whole grid.
            g.CellPainting += (s, e) =>
            {
                if (e.RowIndex != -1) return;
                e.Paint(e.CellBounds, DataGridViewPaintParts.All);
                using (var pen = new Pen(Border))
                    e.Graphics.DrawLine(pen, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);
                e.Handled = true;
            };
            AddBorder(g);
            EnableDoubleBuffer(g);
        }

        /// <summary>
        /// Column sizing that adapts to the screen: <paramref name="compact"/> columns (IDs, dates, times,
        /// fees, status) take the width of their content; every other column shares the rest by its
        /// FillWeight. Headers are never cut: when the one-line headers don't fit, they wrap at word
        /// breaks onto two lines; only if that still doesn't fit does the grid scroll sideways.
        /// Re-measured whenever the data or the grid size changes.
        /// </summary>
        public static Action UseCompactColumns(DataGridView g, params DataGridViewColumn[] compact)
        {
            // Widths are computed here instead of by the grid's Fill mode: Fill rewrites FillWeight
            // (even to negative values) whenever columns hit their minimum width during a resize.
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            List<DataGridViewColumn> flexible = g.Columns.Cast<DataGridViewColumn>().Where(c => !compact.Contains(c)).ToList();
            Dictionary<DataGridViewColumn, float> weights = flexible.ToDictionary(c => c, c => Math.Max(1f, c.FillWeight));
            foreach (DataGridViewColumn c in g.Columns)
            {
                c.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                c.MinimumWidth = 2;   // limits are applied below
            }

            // Header room: cell padding (both sides) + the sort-arrow area + a little air.
            int HeaderWidth(string text)
            {
                Padding p = g.ColumnHeadersDefaultCellStyle.Padding;
                return TextRenderer.MeasureText(text, GridHeader).Width + p.Horizontal + S(g, 18);
            }
            int OneLine(DataGridViewColumn c) => HeaderWidth(c.HeaderText);
            int LongestWord(DataGridViewColumn c) =>
                c.HeaderText.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(HeaderWidth).DefaultIfEmpty(0).Max();
            int Content(DataGridViewColumn c) =>
                c.GetPreferredWidth(DataGridViewAutoSizeColumnMode.AllCellsExceptHeader, true) + S(g, 4);

            bool busy = false;
            void Fit()
            {
                if (busy || g.Columns.Count == 0) return;
                busy = true;
#if PERF_TRACE
                var perf = System.Diagnostics.Stopwatch.StartNew();
#endif
                try
                {
                    int avail = g.ClientSize.Width - (g.RowHeadersVisible ? g.RowHeadersWidth : 0) - S(g, 3);
                    VScrollBar vs = g.Controls.OfType<VScrollBar>().FirstOrDefault();
                    if (vs != null && vs.Visible) avail -= vs.Width;

                    List<DataGridViewColumn> fixedCols = compact.Where(c => c.Visible).ToList();
                    List<DataGridViewColumn> shared = flexible.Where(c => c.Visible).ToList();

                    // One-line headers if everything fits, otherwise allow two-line headers.
                    bool wrap = fixedCols.Sum(c => Math.Max(Content(c), OneLine(c))) + shared.Sum(OneLine) > avail;
                    g.ColumnHeadersDefaultCellStyle.WrapMode = wrap ? DataGridViewTriState.True : DataGridViewTriState.False;
                    Func<DataGridViewColumn, int> headerMin = wrap ? LongestWord : OneLine;

                    foreach (DataGridViewColumn c in fixedCols)
                    {
                        c.Width = Math.Max(Content(c), headerMin(c));
                        avail -= c.Width;
                    }

                    // The rest share what is left by weight, never below their header (the grid scrolls if it must).
                    // Columns whose share would be below their minimum are pinned at the minimum first,
                    // then the others split what remains, so the total never overshoots the space.
                    List<DataGridViewColumn> open = new List<DataGridViewColumn>(shared);
                    int space = avail;
                    bool pinned = true;
                    while (pinned && open.Count > 0)
                    {
                        pinned = false;
                        float total = open.Sum(c => weights[c]);
                        foreach (DataGridViewColumn c in open.ToList())
                        {
                            if (space * weights[c] / total < headerMin(c))
                            {
                                c.Width = headerMin(c);
                                space -= c.Width;
                                open.Remove(c);
                                pinned = true;
                            }
                        }
                    }
                    if (open.Count > 0)
                    {
                        float total = open.Sum(c => weights[c]);
                        int remaining = space;
                        for (int i = 0; i < open.Count; i++)
                        {
                            DataGridViewColumn c = open[i];
                            int w = i == open.Count - 1 ? remaining : (int)(space * weights[c] / total);
                            c.Width = Math.Max(headerMin(c), w);
                            remaining -= c.Width;
                        }
                    }
                }
                finally
                {
                    busy = false;
#if PERF_TRACE
                    PerfLog.Add("grid column fit", perf.Elapsed.TotalMilliseconds);
#endif
                }
            }
            g.DataBindingComplete += (s, e) => Fit();
            g.RowsAdded += (s, e) => Fit();
            g.RowsRemoved += (s, e) => Fit();
            g.SizeChanged += (s, e) => Fit();
            VScrollBar bar = g.Controls.OfType<VScrollBar>().FirstOrDefault();
            if (bar != null) bar.VisibleChanged += (s, e) => Fit();
            Fit();
            return Fit;
        }

        // ── Grid empty / loading message ─────────────────────────────────────
        private sealed class GridMessage
        {
            public Label Label;
            public string EmptyText;
            public bool Loading;
            public bool LoadedOnce;
        }
        private static readonly Dictionary<DataGridView, GridMessage> GridMessages = new Dictionary<DataGridView, GridMessage>();

        /// <summary>
        /// A small centred note inside the grid: "Loading…" while a load runs and the grid is empty,
        /// <paramref name="emptyText"/> when a finished load returned no rows, hidden when rows exist.
        /// </summary>
        public static void AttachGridMessage(DataGridView g, string emptyText = "No records found")
        {
            var gm = new GridMessage
            {
                EmptyText = emptyText,
                Label = new Label
                {
                    AutoSize = true,
                    Font = Body,
                    ForeColor = TextMuted,
                    BackColor = g.BackgroundColor,
                    Visible = false
                }
            };
            g.Controls.Add(gm.Label);
            GridMessages[g] = gm;
            g.RowsAdded += (s, e) => UpdateGridMessage(g);
            g.RowsRemoved += (s, e) => UpdateGridMessage(g);
            g.DataBindingComplete += (s, e) => UpdateGridMessage(g);
            g.SizeChanged += (s, e) => UpdateGridMessage(g);
            g.Disposed += (s, e) => GridMessages.Remove(g);
        }

        /// <summary>Tells the grid's message whether a load is in progress.</summary>
        public static void SetGridLoading(DataGridView g, bool loading)
        {
            if (!GridMessages.TryGetValue(g, out GridMessage gm)) return;
            gm.Loading = loading;
            if (!loading) gm.LoadedOnce = true;
            UpdateGridMessage(g);
        }

        private static void UpdateGridMessage(DataGridView g)
        {
            if (!GridMessages.TryGetValue(g, out GridMessage gm)) return;
            string text = null;
            if (g.Rows.Count == 0)
            {
                if (gm.Loading) text = "Loading…";
                else if (gm.LoadedOnce || g.DataSource != null) text = gm.EmptyText;
            }
            if (text == null) { gm.Label.Visible = false; return; }

            gm.Label.Text = text;
            int top = g.ColumnHeadersVisible ? g.ColumnHeadersHeight : 0;
            gm.Label.Location = new Point(Math.Max(0, (g.ClientSize.Width - gm.Label.Width) / 2),
                                          top + Math.Max(0, (g.ClientSize.Height - top - gm.Label.Height) / 2));
            gm.Label.Visible = true;
            gm.Label.BringToFront();
        }

        /// <summary>Draws the given status column as small coloured pills. Display only: the cell value is untouched.</summary>
        public static void AttachStatusPills(DataGridView g, string columnName)
        {
            g.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || g.Columns[e.ColumnIndex].Name != columnName) return;
                string text = e.FormattedValue?.ToString();
                if (string.IsNullOrEmpty(text)) return;

                e.Paint(e.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border
                                      | DataGridViewPaintParts.SelectionBackground);
                Color color = StatusColor(text);
                Graphics gr = e.Graphics;
                // The grid shares this Graphics with every other cell: restore its state afterwards,
                // otherwise the anti-aliasing leaks into the grid's own border drawing.
                GraphicsState state = gr.Save();
                try
                {
                    gr.SmoothingMode = SmoothingMode.AntiAlias;
                    Size sz = TextRenderer.MeasureText(text, PillFont);
                    int h = S(g, 22);
                    int w = Math.Min(sz.Width + S(g, 18), e.CellBounds.Width - S(g, 12));
                    var pill = new Rectangle(e.CellBounds.X + S(g, 8), e.CellBounds.Y + (e.CellBounds.Height - h) / 2, w, h);
                    using (GraphicsPath path = RoundedRect(pill, h / 2f))
                    using (var bg = new SolidBrush(Blend(color, Surface, 0.14)))
                        gr.FillPath(bg, path);
                    TextRenderer.DrawText(gr, text, PillFont, pill, Blend(color, Color.Black, 0.85),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
                finally { gr.Restore(state); }
                e.Handled = true;
            };
        }

        // ── Cards ────────────────────────────────────────────────────────────
        /// <summary>
        /// White card with a 1px border and rounded corners. <paramref name="gutterLeft"/> leaves a strip of
        /// page background on the left, so a card docked next to a grid gets breathing room without
        /// moving any control to another container.
        /// </summary>
        public static void MakeCard(Panel p, int gutterLeft = 0, int radius = 8)
        {
            p.BackColor = Surface;
            EnableDoubleBuffer(p);
            p.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color outside = p.Parent?.BackColor ?? Background;
                var rect = new RectangleF(gutterLeft + 0.5f, 0.5f, p.ClientSize.Width - gutterLeft - 1.5f, p.ClientSize.Height - 1.5f);
                if (rect.Width <= 2 || rect.Height <= 2) return;
                using (GraphicsPath path = RoundedRect(rect, S(p, radius)))
                {
                    using (var region = new Region(p.ClientRectangle))
                    using (var bg = new SolidBrush(outside))
                    {
                        region.Exclude(path);
                        g.FillRegion(bg, region);
                    }
                    using (var pen = new Pen(Border))
                        g.DrawPath(pen, path);
                }
            };
            p.Scroll += (s, e) => p.Invalidate();
            p.Layout += (s, e) => p.Invalidate();
        }

        /// <summary>
        /// KPI card: muted caption on top, big semibold number, thin coloured accent bar on the left.
        /// Decorative extras from the old design (text icons, stripes) are hidden, not removed.
        /// </summary>
        public static void StyleKpiCard(Panel card, Label title, Label value, Color accent, params Control[] hide)
        {
            foreach (Control c in hide) if (c != null) c.Visible = false;
            MakeCard(card);
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var bar = new RectangleF(S(card, 14), S(card, 16), S(card, 4), Math.Max(4, card.ClientSize.Height - S(card, 32)));
                using (GraphicsPath path = RoundedRect(bar, S(card, 2)))
                using (var b = new SolidBrush(accent))
                    e.Graphics.FillPath(b, path);
            };

            const AnchorStyles stretch = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            int left = S(card, 28);
            title.Font = KpiTitle;
            title.ForeColor = TextMuted;
            title.AutoSize = false;
            title.AutoEllipsis = true;
            title.TextAlign = ContentAlignment.TopLeft;
            title.SetBounds(left, S(card, 14), Math.Max(10, card.ClientSize.Width - left - S(card, 12)), S(card, 18));
            title.Anchor = stretch;

            value.ForeColor = TextPrimary;
            value.AutoSize = false;
            value.AutoEllipsis = true;
            value.TextAlign = ContentAlignment.MiddleLeft;
            value.SetBounds(left - S(card, 2), title.Bottom + S(card, 2), Math.Max(10, card.ClientSize.Width - left - S(card, 8)), S(card, 40));
            value.Anchor = stretch;
            FitValueFont(value, 20F, 10F);
        }

        /// <summary>Keeps a KPI value on one line: shrinks the font until the text fits the label.</summary>
        public static void FitValueFont(Label l, float max, float min)
        {
            void Fit()
            {
                if (l.Width <= 0) return;
                for (float size = max; size >= min; size -= 1F)
                {
                    Font f = KpiValueFont(size);
                    if (TextRenderer.MeasureText(l.Text, f).Width <= l.Width || size - 1F < min)
                    {
                        if (!ReferenceEquals(l.Font, f)) l.Font = f;
                        return;
                    }
                }
            }
            l.TextChanged += (s, e) => Fit();
            l.SizeChanged += (s, e) => Fit();
            Fit();
        }

        private static Font KpiValueFont(float size)
        {
            if (!KpiValueFonts.TryGetValue(size, out Font f))
            {
                f = new Font("Segoe UI Semibold", size);
                KpiValueFonts[size] = f;
            }
            return f;
        }

        /// <summary>Even gaps between the cards of a one-row KPI strip, flush with the page edges.</summary>
        public static void StyleKpiStrip(TableLayoutPanel strip, int height)
        {
            strip.BackColor = Background;
            strip.Padding = new Padding(0, S(strip, 4), 0, S(strip, 12));
            strip.Height = S(strip, height);
            int last = strip.ColumnCount - 1;
            foreach (Control c in strip.Controls)
            {
                int col = strip.GetColumn(c);
                c.Margin = new Padding(col == 0 ? 0 : S(strip, 6), 0, col == last ? 0 : S(strip, 6), 0);
            }
        }

        // ── Layout helpers ───────────────────────────────────────────────────
        /// <summary>One toolbar entry: an input with an optional caption above it, or a button/checkbox.</summary>
        public sealed class ToolItem
        {
            public Control Caption;
            public Control Control;
            public int Width;   // logical px; 0 = keep / size to text
        }

        public static ToolItem Field(Control caption, Control input, int width) =>
            new ToolItem { Caption = caption, Control = input, Width = width };

        public static ToolItem Item(Control c, int width = 0) => new ToolItem { Control = c, Width = width };

        /// <summary>
        /// Page header: title (and an optional info label on the right) on the first row, then search,
        /// filters and buttons flowing left-to-right on the next row with equal gaps (wrapping if narrow).
        /// Hidden controls (role rules) are skipped, so they never leave holes.
        /// </summary>
        public static void UseToolbarLayout(Panel bar, Label title, Label info, params ToolItem[] items)
        {
            bar.BackColor = Background;
            StyleTitle(title);
            title.AutoSize = true;
            if (info != null)
            {
                info.AutoSize = true;
                info.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                info.Font = FieldLabel;
                info.ForeColor = TextMuted;
            }
            foreach (ToolItem it in items)
            {
                it.Control.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                if (it.Caption != null)
                {
                    it.Caption.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                    if (it.Caption is Label cl) cl.AutoSize = true;
                    if (it.Caption is CheckBox cc) cc.AutoSize = true;
                    StyleFieldLabel(it.Caption);
                }
            }

            // Everything the arrangement depends on; when none of it changed, a layout pass is skipped.
            string Inputs()
            {
                var sb = new System.Text.StringBuilder();
                sb.Append(bar.ClientSize.Width).Append('x').Append(bar.ClientSize.Height)
                  .Append('|').Append(title.Text).Append('|').Append(info?.Text);
                foreach (ToolItem it in items)
                {
                    sb.Append('|').Append(it.Control.Visible ? '1' : '0');
                    if (it.Control is Button) sb.Append(it.Control.Text);
                }
                return sb.ToString();
            }

            bool busy = false;
            string lastInputs = null;
            void DoLayout()
            {
                if (busy || !bar.Visible) return;
                string inputs = Inputs();
                if (inputs == lastInputs) return;
#if PERF_TRACE
                var perf = System.Diagnostics.Stopwatch.StartNew();
                try { DoLayoutCore(inputs); } finally { PerfLog.Add("toolbar layout", perf.Elapsed.TotalMilliseconds); }
            }
            void DoLayoutCore(string inputs)
            {
#endif
                busy = true;
                lastInputs = inputs;
                bar.SuspendLayout();   // we place every child ourselves: no layout-engine pass per SetBounds
                try
                {
                    int gap = S(bar, 10);
                    int top = S(bar, 14);
                    title.Location = new Point(0, top);
                    if (info != null)
                        info.Location = new Point(bar.ClientSize.Width - info.Width,
                                                  title.Top + (title.Height - info.Height) / 2);

                    int rowH = S(bar, 36);
                    int capH = items.Where(i => i.Caption != null).Select(i => i.Caption.Height).DefaultIfEmpty(0).Max();
                    int rowTop = title.Bottom + S(bar, 12) + capH + S(bar, 4);
                    int x = 0;
                    foreach (ToolItem it in items)
                    {
                        Control c = it.Control;
                        if (!c.Visible) continue;
                        Padding pad = InputPad(c);
                        if (c is Button b) SizeButtonToText(b);
                        else if (it.Width > 0) c.Width = S(bar, it.Width) - pad.Horizontal;
                        int w = Math.Max(c.Width + pad.Horizontal, it.Caption?.Width ?? 0);
                        if (x > 0 && x + w > bar.ClientSize.Width)
                        {
                            x = 0;
                            rowTop += rowH + capH + S(bar, 14);
                        }
                        int boxH = c.Height + pad.Vertical;
                        c.Location = new Point(x + pad.Left, rowTop + (rowH - boxH) / 2 + pad.Top);
                        if (it.Caption != null)
                            it.Caption.Location = new Point(x, rowTop - capH - S(bar, 4));
                        x += w + gap;
                    }
                    int height = rowTop + rowH + S(bar, 16);
                    if (bar.Height != height) bar.Height = height;
                }
                finally { bar.ResumeLayout(false); busy = false; }
            }

            bar.Layout += (s, e) => DoLayout();
            foreach (ToolItem it in items)
            {
                it.Control.TextChanged += (s, e) => { if (it.Control is Button) bar.PerformLayout(); };
                it.Control.VisibleChanged += (s, e) => bar.PerformLayout();
            }
            if (info != null) info.TextChanged += (s, e) => bar.PerformLayout();
            HookShown(bar);
        }

        /// <summary>
        /// Details card: title, then each label above its input at full width, then a row of buttons
        /// (the first stretches, the rest fit their text), then any trailing controls.
        /// </summary>
        public static void UseStackLayout(Panel card, int gutterLeft, Label title, Control[] fields,
                                          Button[] buttons, params Control[] trailing)
        {
            StyleSectionTitle(title);
            title.AutoSize = false;
            title.AutoEllipsis = true;
            foreach (Control f in fields)
            {
                f.Anchor = AnchorStyles.Top | AnchorStyles.Left;
                if (f is Label l) { StyleFieldLabel(l); l.AutoSize = false; l.AutoEllipsis = true; }
            }

            // Multi-line inputs (notes) keep their designed height unless the card is short on space.
            var tallInputs = fields.OfType<TextBox>().Where(t => t.Multiline).ToDictionary(t => t, t => t.Height);

            // Everything the arrangement depends on; when none of it changed, a layout pass is skipped.
            string Inputs()
            {
                var sb = new System.Text.StringBuilder();
                sb.Append(card.ClientSize.Width).Append('x').Append(card.ClientSize.Height)
                  .Append('@').Append(card.AutoScrollPosition.Y).Append('|');
                foreach (Control f in fields) sb.Append(f.Visible ? '1' : '0');
                foreach (Button b in buttons) sb.Append('|').Append(b.Visible ? '1' : '0').Append(b.Text);
                foreach (Control t in trailing) if (t != null) sb.Append(t.Visible ? '1' : '0');
                return sb.ToString();
            }

            bool busy = false;
            string lastInputs = null;
            void DoLayout()
            {
                if (busy || !card.Visible) return;
                string inputs = Inputs();
                if (inputs == lastInputs) return;
#if PERF_TRACE
                var perf = System.Diagnostics.Stopwatch.StartNew();
                try { DoLayoutCore(); } finally { PerfLog.Add("card layout", perf.Elapsed.TotalMilliseconds); }
            }
            void DoLayoutCore()
            {
#endif
                busy = true;
                card.SuspendLayout();   // we place every child ourselves: no layout-engine pass per SetBounds
                try
                {
                    // Normal spacing first; if the content would need scrolling, lay it out again tighter.
                    int bottom = Place(dense: false);
                    if (bottom > card.ClientSize.Height) Place(dense: true);
                }
                finally { card.ResumeLayout(false); busy = false; }
                lastInputs = Inputs();   // after placing (scroll position may have settled)
            }

            // Returns the bottom of the content (independent of the scroll position).
            int Place(bool dense)
            {
                    int fieldGap = S(card, dense ? 6 : 12), labelGap = S(card, dense ? 2 : 4);
                    foreach (var kv in tallInputs)
                        kv.Key.Height = dense ? Math.Min(kv.Value, S(card, 40)) : kv.Value;

                    int left = gutterLeft + S(card, 20);
                    int width = Math.Max(S(card, 120), card.ClientSize.Width - left - S(card, 30));   // room for error icons
                    int y = S(card, dense ? 8 : 18) + card.AutoScrollPosition.Y;

                    title.SetBounds(left, y, width, title.Font.Height + S(card, 6));
                    y = title.Bottom + S(card, dense ? 6 : 12);

                    foreach (Control f in fields)
                    {
                        if (!f.Visible) continue;
                        if (f is Label l)
                        {
                            l.SetBounds(left, y, width, l.Font.Height + S(card, 2));
                            y = l.Bottom + labelGap;
                        }
                        else
                        {
                            Padding pad = InputPad(f);
                            f.SetBounds(left + pad.Left, y + pad.Top, width - pad.Horizontal, f.Height);
                            y = f.Bottom + pad.Bottom + fieldGap;
                        }
                    }

                    List<Button> visible = buttons.Where(b => b.Visible).ToList();
                    if (visible.Count > 0)
                    {
                        y += S(card, dense ? 2 : 4);
                        int gap = S(card, dense ? 6 : 8);
                        foreach (Button b in visible) SizeButtonToText(b, 64);
                        int rest = visible.Skip(1).Sum(b => b.Width + gap);
                        if (visible[0].Width > width - rest)
                        {
                            // Try once more with tighter side padding before giving the main action its own row.
                            foreach (Button b in visible)
                                b.Width = TextRenderer.MeasureText(b.Text, b.Font).Width + S(card, 18);
                            rest = visible.Skip(1).Sum(b => b.Width + gap);
                        }
                        if (visible[0].Width <= width - rest)
                        {
                            // One row: the main action stretches, the others fit their text.
                            visible[0].Width = width - rest;
                            int x = left;
                            foreach (Button b in visible)
                            {
                                b.Location = new Point(x, y);
                                x += b.Width + gap;
                            }
                            y += visible[0].Height + fieldGap;
                        }
                        else
                        {
                            // Long label ("Update Appointment"): main action on its own row, the rest share the next.
                            visible[0].SetBounds(left, y, width, visible[0].Height);
                            y = visible[0].Bottom + gap;
                            List<Button> others = visible.Skip(1).ToList();
                            if (others.Count > 0)
                            {
                                int each = (width - gap * (others.Count - 1)) / others.Count;
                                int x = left;
                                foreach (Button b in others)
                                {
                                    b.SetBounds(x, y, each, b.Height);
                                    x += each + gap;
                                }
                                y += others[0].Height;
                            }
                            y += fieldGap;
                        }
                    }

                    foreach (Control t in trailing)
                    {
                        if (t == null || !t.Visible) continue;
                        t.SetBounds(left, y, width, t.Height);
                        y = t.Bottom + S(card, 8);
                    }
                    return y - card.AutoScrollPosition.Y;
            }

            card.Layout += (s, e) => DoLayout();
            foreach (Button b in buttons)
            {
                b.TextChanged += (s, e) => card.PerformLayout();
                b.VisibleChanged += (s, e) => card.PerformLayout();
            }
            HookShown(card);
        }

        /// <summary>
        /// Control.Visible is only meaningful once the form is on screen, so re-run the layout when
        /// the owning form becomes visible.
        /// </summary>
        private static void HookShown(Control host)
        {
            Form f = host.FindForm();
            if (f != null)
                f.VisibleChanged += (s, e) => { if (f.Visible) host.PerformLayout(); };
        }
    }
}
