using System;
using System.Drawing;
using System.Windows.Forms;

namespace TindaTrack
{
    /// <summary>
    /// Shared shell for the authentication pages: a single centred card holding
    /// the logo, a heading block, an inline message strip, the caller's fields,
    /// one primary button and a footer link.
    ///
    /// Both LoginForm and RegisterForm derive from this so the two pages stay
    /// pixel-identical in their chrome. Derived forms only supply their fields
    /// (via BuildContent + LayoutContent) and their button handler.
    /// </summary>
    public abstract class AuthCardForm : Form
    {
        protected const int CardWidth = 424;
        protected const int CardPadding = 32;
        private const int FieldGap = 12;
        private const int ButtonHeight = 52;
        private const int FooterHeight = 24;
        private const int LogoSize = 56;
        private const int WindowMargin = 28;
        private const int PanelWidth = 400;
        private const int PanelGap = 24;
        private const int PanelMinHeight = 556;
        private const int FadeFrames = 16;

        protected readonly CardSurface Card;
        protected readonly LogoControl Logo;
        protected readonly Label Headline;
        protected readonly Label Subhead;
        protected readonly MessageStrip Message;
        protected readonly Panel Content;
        protected readonly RoundedButton Submit;

        private readonly Label footerLead;
        private readonly LinkLabel footerAction;
        private readonly AuthIllustrationPanel illustration;
        private readonly Timer fadeTimer;
        private int footerTop;
        private int fadeFrame;
        private bool fadingOut;
        private bool layingOut;

        protected AuthCardForm()
        {
            AutoScaleDimensions = new SizeF(96f, 96f);
            AutoScaleMode = AutoScaleMode.Dpi;
            BackColor = Theme.Canvas;
            Font = Theme.SubtitleFont;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            KeyPreview = true;

            Card = new CardSurface();
            Card.Size = new Size(CardWidth, 260);

            Logo = new LogoControl();
            Logo.Size = new Size(LogoSize, LogoSize);
            Logo.BackColor = Color.Transparent;

            Headline = new Label();
            Headline.AutoSize = false;
            Headline.BackColor = Theme.Surface;
            Headline.Font = Theme.BrandFont;
            Headline.ForeColor = Theme.Ink;
            Headline.TextAlign = ContentAlignment.MiddleCenter;
            Headline.UseMnemonic = false;

            Subhead = new Label();
            Subhead.AutoSize = false;
            Subhead.BackColor = Theme.Surface;
            Subhead.Font = Theme.SubtitleFont;
            Subhead.ForeColor = Theme.InkMuted;
            Subhead.TextAlign = ContentAlignment.MiddleCenter;
            Subhead.UseMnemonic = false;

            Message = new MessageStrip();
            Message.Width = CardWidth - (CardPadding * 2);

            Content = new Panel();
            Content.BackColor = Theme.Surface;

            Submit = new RoundedButton();
            Submit.Size = new Size(CardWidth - (CardPadding * 2), ButtonHeight);
            Submit.Variant = ButtonVariant.Primary;
            Submit.CornerRadius = Theme.RadiusButton;
            Submit.Cursor = Cursors.Hand;

            footerLead = new Label();
            footerLead.AutoSize = false;
            footerLead.BackColor = Theme.Surface;
            footerLead.Font = Theme.LinkFont;
            footerLead.ForeColor = Theme.InkMuted;
            footerLead.TextAlign = ContentAlignment.MiddleLeft;
            footerLead.UseMnemonic = false;

            footerAction = new LinkLabel();
            footerAction.AutoSize = false;
            footerAction.BackColor = Theme.Surface;
            footerAction.Font = Theme.LinkFont;
            footerAction.LinkColor = Theme.Primary;
            footerAction.ActiveLinkColor = Theme.PrimaryPressed;
            footerAction.VisitedLinkColor = Theme.Primary;
            footerAction.DisabledLinkColor = Theme.InkFaint;
            footerAction.LinkBehavior = LinkBehavior.HoverUnderline;
            footerAction.TextAlign = ContentAlignment.MiddleLeft;
            footerAction.Cursor = Cursors.Hand;

            Card.Controls.Add(Logo);
            Card.Controls.Add(Headline);
            Card.Controls.Add(Subhead);
            Card.Controls.Add(Message);
            Card.Controls.Add(Content);
            Card.Controls.Add(Submit);
            Card.Controls.Add(footerLead);
            Card.Controls.Add(footerAction);

            illustration = new AuthIllustrationPanel();
            illustration.Size = new Size(PanelWidth, PanelMinHeight);

            fadeTimer = new Timer();
            fadeTimer.Interval = 16;
            fadeTimer.Tick += FadeTick;

            Controls.Add(illustration);
            Controls.Add(Card);
        }

        /// <summary>Vertical space the derived form needs inside the content area.</summary>
        protected abstract int ContentHeight { get; }

        /// <summary>Position the derived form's fields inside <see cref="Content"/>.</summary>
        protected abstract void LayoutContent();

        /// <summary>Height of one field row, and the gap between stacked rows.</summary>
        protected static int FieldRowHeight
        {
            get { return FieldBox.TotalHeight; }
        }

        protected static int FieldRowGap
        {
            get { return FieldGap; }
        }

        protected static int InnerWidth
        {
            get { return CardWidth - (CardPadding * 2); }
        }

        protected void SetFooter(string leadText, string actionText, LinkLabelLinkClickedEventHandler onClick)
        {
            footerLead.Text = leadText ?? string.Empty;
            footerAction.Text = actionText ?? string.Empty;

            footerAction.Links.Clear();
            if (!string.IsNullOrEmpty(actionText))
            {
                footerAction.Links.Add(0, actionText.Length);
            }

            if (onClick != null)
            {
                footerAction.LinkClicked += onClick;
            }
        }

        protected void ShowMessage(MessageKind kind, string text)
        {
            Message.Width = InnerWidth;
            Message.SetMessage(kind, text);
            ApplyLayout();
        }

        protected void ClearMessage()
        {
            if (Message.Kind != MessageKind.None)
            {
                Message.Clear();
                ApplyLayout();
            }
        }

        /// <summary>
        /// Stacks every card row top to bottom, then sizes the card and the window
        /// to fit. Called by the derived constructor once its fields exist.
        /// </summary>
        protected void ApplyLayout()
        {
            if (layingOut || IsDisposed)
            {
                return;
            }

            layingOut = true;
            try
            {
                int inner = InnerWidth;
                int y = CardPadding;

                Logo.SetBounds((CardWidth - LogoSize) / 2, y, LogoSize, LogoSize);
                y += LogoSize + 16;

                Headline.SetBounds(CardPadding, y, inner, 34);
                y += 34 + 2;

                Subhead.SetBounds(CardPadding, y, inner, 22);
                y += 22 + 24;

                Message.Width = inner;
                if (Message.Kind != MessageKind.None && Message.Text.Length > 0)
                {
                    Message.SetBounds(CardPadding, y, inner, Message.Height);
                    y += Message.Height + 16;
                }
                else
                {
                    Message.SetBounds(CardPadding, y, inner, 0);
                }

                int contentHeight = ContentHeight;
                Content.SetBounds(CardPadding, y, inner, contentHeight);
                if (contentHeight > 0)
                {
                    LayoutContent();
                    y += contentHeight + 24;
                }

                Submit.SetBounds(CardPadding, y, inner, ButtonHeight);
                y += ButtonHeight + 18;

                footerTop = y;
                LayoutFooter(inner);
                y += FooterHeight;

                y += CardPadding;

                Card.Size = new Size(CardWidth, y);

                int panelHeight = Math.Max(PanelMinHeight, y);
                int windowWidth = (WindowMargin * 2) + CardWidth + PanelGap + PanelWidth;
                ClientSize = new Size(windowWidth, panelHeight + (WindowMargin * 2));

                PositionCard();
            }
            finally
            {
                layingOut = false;
            }
        }

        private void LayoutFooter(int inner)
        {
            bool hasLead = !string.IsNullOrEmpty(footerLead.Text);
            bool hasAction = !string.IsNullOrEmpty(footerAction.Text);

            footerLead.Visible = hasLead;
            footerAction.Visible = hasAction;

            Size leadSize = hasLead
                ? TextRenderer.MeasureText(footerLead.Text, footerLead.Font)
                : Size.Empty;

            Size actionSize = hasAction
                ? TextRenderer.MeasureText(footerAction.Text, footerAction.Font)
                : Size.Empty;

            if (hasLead)
            {
                leadSize.Width += 4;
            }

            if (hasAction)
            {
                actionSize.Width += 6;
            }

            int gap = hasLead && hasAction ? 6 : 0;
            int total = leadSize.Width + gap + actionSize.Width;
            int x = CardPadding + ((inner - total) / 2);

            if (hasLead)
            {
                footerLead.SetBounds(x, footerTop, leadSize.Width, FooterHeight);
                x += leadSize.Width + gap;
            }

            if (hasAction)
            {
                footerAction.SetBounds(x, footerTop, Math.Max(20, actionSize.Width), FooterHeight);
            }
        }

        private void PositionCard()
        {
            int cardLeft = WindowMargin;
            int cardTop = (ClientSize.Height - Card.Height) / 2;

            if (cardTop < WindowMargin)
            {
                cardTop = WindowMargin;
            }

            Card.Location = new Point(cardLeft, cardTop);

            if (illustration != null)
            {
                int panelHeight = Math.Max(PanelMinHeight, ClientSize.Height - (WindowMargin * 2));
                illustration.SetBounds(
                    WindowMargin + CardWidth + PanelGap,
                    WindowMargin,
                    PanelWidth,
                    panelHeight);
            }

            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            if (!layingOut && Card != null)
            {
                PositionCard();
            }
        }

        // --- fade-in / fade-out ----------------------------------------------

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Opacity = 0d;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            BeginFadeIn();
        }

        /// <summary>Fades the form in from transparent. Safe to call repeatedly.</summary>
        public void BeginFadeIn()
        {
            if (IsDisposed)
            {
                return;
            }

            fadingOut = false;
            fadeFrame = 0;
            Opacity = 0d;
            fadeTimer.Start();
        }

        /// <summary>Fades out, then closes the form (used for auth page switches).</summary>
        protected void CloseWithFade()
        {
            if (IsDisposed)
            {
                return;
            }

            fadingOut = true;
            fadeFrame = 0;
            fadeTimer.Start();
        }

        private void FadeTick(object sender, EventArgs e)
        {
            fadeFrame++;
            double progress = Math.Min(1d, fadeFrame / (double)FadeFrames);

            if (fadingOut)
            {
                Opacity = 1d - progress;

                if (progress >= 1d)
                {
                    fadeTimer.Stop();
                    Close();
                }

                return;
            }

            // Ease-out for a softer arrival.
            Opacity = 1d - Math.Pow(1d - progress, 2d);

            if (progress >= 1d)
            {
                fadeTimer.Stop();
                Opacity = 1d;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            fadeTimer.Stop();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (fadeTimer != null)
                {
                    fadeTimer.Stop();
                    fadeTimer.Dispose();
                }

                if (illustration != null)
                {
                    illustration.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            if (Card != null)
            {
                Theme.PaintShadow(
                    e.Graphics,
                    new RectangleF(Card.Left, Card.Top, Card.Width, Card.Height),
                    Theme.RadiusCard,
                    8);
            }
        }
    }
}
