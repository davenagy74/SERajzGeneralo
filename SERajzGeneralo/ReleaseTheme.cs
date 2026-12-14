using System.Drawing;
using System.Windows.Forms;

namespace SERajzGeneralo
{
    internal static class ReleaseTheme
    {
        internal static readonly Color Background = Color.FromArgb(11, 17, 32);
        internal static readonly Color Panel = Color.FromArgb(23, 35, 56);
        internal static readonly Color Field = Color.FromArgb(15, 26, 44);
        internal static readonly Color SecondaryAction = Color.FromArgb(49, 66, 94);
        internal static readonly Color PrimaryAction = Color.FromArgb(15, 118, 110);
        internal static readonly Color UpdateAction = Color.FromArgb(37, 99, 235);
        internal static readonly Color StopAction = Color.FromArgb(190, 18, 60);
        internal static readonly Color Text = Color.FromArgb(226, 232, 240);
        internal static readonly Color Muted = Color.FromArgb(148, 163, 184);
        internal static readonly Color Accent = Color.FromArgb(20, 184, 166);
        internal static readonly Color Selection = Color.FromArgb(29, 55, 82);
        internal static readonly Color GridLine = Color.FromArgb(51, 65, 85);
    }

    internal sealed class ReleaseButton : Button
    {
        internal Color DisabledForeColor { get; set; } = ReleaseTheme.Muted;

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Enabled)
            {
                base.OnPaint(e);
                return;
            }

            using (var fill = new SolidBrush(ReleaseTheme.Panel))
                e.Graphics.FillRectangle(fill, ClientRectangle);
            using (var border = new Pen(ReleaseTheme.GridLine))
                e.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, DisabledForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }
}
