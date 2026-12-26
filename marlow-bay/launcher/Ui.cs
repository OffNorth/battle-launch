using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net;
using System.Windows.Forms;

namespace MarlowLauncher
{
    /// <summary>Textes : langue choisie, sinon français si Windows est en français, anglais sinon.</summary>
    static class T
    {
        public static bool Fr; public static void Set(string lang) { Fr = lang == "fr" || lang != "en" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "fr"; } public static string S(string en, string fr) { return Fr ? fr : en; }
        public static string Error(Exception e)
        {
            if (e is LauncherException) switch (e.Message)
            {
                case "space": return S("Not enough free space on this disk.", "Pas assez de place libre sur ce disque."); case "hash": return S("The download was damaged. Try again.", "Le fichier reçu est abîmé. Réessaie."); case "running": return S("Close Marlow Bay first, then try again.", "Ferme d'abord Marlow Bay, puis réessaie."); case "nosave": return S("No saved game on this PC yet.", "Aucune partie sauvegardée sur ce PC pour l'instant.");
                case "cut": return S("The connection dropped. Try again: it resumes where it stopped.", "La connexion a coupé. Réessaie : ça reprend où ça s'est arrêté."); case "content": return S("This package is not complete. Try again later.", "Ce paquet est incomplet. Réessaie plus tard."); default: return S("The version list cannot be read right now.", "La liste des versions est illisible pour l'instant.");
            }
            if (e is OperationCanceledException) return S("Paused. The download will resume where it stopped.", "En pause. Le téléchargement reprendra où il s'est arrêté."); if (e is WebException) return S("No connection to the download server.", "Pas de connexion au serveur de téléchargement."); return S("Something went wrong: ", "Un problème est survenu : ") + e.Message;
        }
    }

    /// <summary>Couleurs, polices et tailles communes. K : agrandissement choisi dans Windows.</summary>
    static class Look
    {
        public static float K = 1; public static readonly Color Night = Color.FromArgb(11, 26, 33), Rail = Color.FromArgb(8, 19, 25), Raised = Color.FromArgb(22, 45, 56), Over = Color.FromArgb(33, 62, 76), Line = Color.FromArgb(38, 66, 78), Text = Color.FromArgb(233, 241, 243), Soft = Color.FromArgb(169, 192, 199), Sun = Color.FromArgb(255, 176, 48), Glow = Color.FromArgb(255, 200, 92), Ink = Color.FromArgb(20, 28, 32);
        public static int I(float v) { return (int)Math.Round(v * K); } public static Font F(float size, bool bold = false) { return new Font("Segoe UI", size * K, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); }
        public static void Fine(Graphics g) { g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; }
        public static GraphicsPath Round(RectangleF r, float d) { var p = new GraphicsPath(); d *= 2; p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
        public static void Fill(Graphics g, RectangleF r, float d, Color c) { using (var p = Round(r, d)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
        /// <summary>Écrit dans une largeur donnée et rend la hauteur prise.</summary>
        public static float Write(Graphics g, string s, Font f, Color c, float x, float y, float w) { using (var b = new SolidBrush(c)) g.DrawString(s, f, b, new RectangleF(x, y, w, 4000)); return g.MeasureString(s, f, new SizeF(w, 4000)).Height; }
    }

    /// <summary>Bouton dessiné, à la souris comme au clavier : principal (orange), ordinaire, ou onglet de la colonne de gauche.</summary>
    sealed class Key : Button
    {
        public enum Kind { Plain, Main, Tab } public Kind Role; public bool On, Dot; bool over;
        public Key() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { over = true; Invalidate(); base.OnMouseEnter(e); } protected override void OnMouseLeave(EventArgs e) { over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; InvokePaintBackground(this, e); Look.Fine(g); var r = new RectangleF(1, 1, Width - 3, Height - 3); float d = Look.I(8); bool main = Role == Kind.Main, tab = Role == Kind.Tab;
            Color back = !Enabled ? Color.FromArgb(46, 62, 70) : main ? over ? Look.Glow : Look.Sun : tab ? On ? Look.Raised : over ? Color.FromArgb(17, 36, 45) : Color.Transparent : over ? Look.Over : Look.Raised; Look.Fill(g, r, d, back); if (tab && On) Look.Fill(g, new RectangleF(1, Height * .28f, Look.I(4), Height * .44f), Look.I(2) - .1f, Look.Sun);
            if (Focused && ShowFocusCues) using (var p = Look.Round(r, d)) using (var q = new Pen(Color.White, 2)) g.DrawPath(q, p); using (var f = new StringFormat { Alignment = tab ? StringAlignment.Near : StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap }) using (var b = new SolidBrush(!Enabled ? Look.Soft : main ? Look.Ink : tab && !On ? Look.Soft : Look.Text)) g.DrawString(Text, Font, b, new RectangleF(tab ? Look.I(18) : 0, 0, Width, Height), f);
            if (Dot) using (var b = new SolidBrush(Look.Sun)) g.FillEllipse(b, Width - Look.I(22), Height / 2f - Look.I(4), Look.I(8), Look.I(8));
        }
    }

    /// <summary>Interrupteur oui/non.</summary>
    sealed class Switch : CheckBox
    {
        public Switch() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true); AutoSize = false; Size = new Size(Look.I(56), Look.I(32)); BackColor = Color.Transparent; Cursor = Cursors.Hand; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; InvokePaintBackground(this, e); Look.Fine(g); var r = new RectangleF(2, 2, Width - 5, Height - 5); Look.Fill(g, r, r.Height / 2 - .1f, Checked ? Look.Sun : Look.Over); if (Focused && ShowFocusCues) using (var p = Look.Round(r, r.Height / 2 - .1f)) using (var q = new Pen(Color.White, 2)) g.DrawPath(q, p); float s = r.Height - Look.I(8); using (var b = new SolidBrush(Checked ? Look.Ink : Look.Soft)) g.FillEllipse(b, Checked ? r.Right - s - Look.I(4) : r.X + Look.I(4), r.Y + Look.I(4), s, s);
        }
    }

    /// <summary>Page dessinée sans scintiller, qui défile si elle dépasse.</summary>
    sealed class Page : Panel
    {
        public Func<Graphics, float> Draw; public Page() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Look.Night; Visible = false; TabStop = false; }
        protected override void OnPaint(PaintEventArgs e) { Look.Fine(e.Graphics); if (AutoScroll) e.Graphics.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y); if (Draw == null) return; float h = Draw(e.Graphics); if (AutoScroll && AutoScrollMinSize.Height != (int)h) AutoScrollMinSize = new Size(0, (int)h); }
        protected override void OnScroll(ScrollEventArgs e) { base.OnScroll(e); Invalidate(); } protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }
    }
}
