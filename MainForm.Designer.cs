namespace TindaTrack
{
    partial class MainForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Only the window chrome lives here. The shell itself is built in
        /// MainForm.BuildShell/BuildContent so the layout stays readable and can
        /// react to resizing; see the DesignerCategory attribute on MainForm.
        /// </summary>
        private void InitializeComponent()
        {
            this.SuspendLayout();
            // 
            // MainForm
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
            this.BackColor = TindaTrack.Theme.Canvas;
            this.ClientSize = new System.Drawing.Size(1180, 720);
            this.Font = TindaTrack.Theme.SubtitleFont;
            this.MinimumSize = new System.Drawing.Size(1100, 680);
            this.Name = "MainForm";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            this.Text = "TindaTrack - Sari-Sari Store Inventory Management System";
            this.ResumeLayout(false);
        }

        #endregion
    }
}
