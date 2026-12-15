using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BoycesModSetup
{
    internal static class Setup
    {
        private const string Title = "Boyce’s Mod " + Build.Version;

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (args.Length > 1 || (args.Length == 1 && !Directory.Exists(args[0])))
                    throw new ArgumentException("Pass one existing r2modman profiles folder, or open Setup without arguments.");
                string profiles = args.Length == 1 ? args[0] :
                    Path.Combine(appData, "r2modmanPlus-local", "RiskOfRain2", "profiles");
                string name = ProfileInstaller.Install(profiles, out bool created);
                ShowResult(name, created);
                return 0;
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message + "\n\nCheck the available disk space and your r2modman profiles folder. " +
                    "You can also install the full profile ZIP manually.", Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static void ShowResult(string name, bool created)
        {
            using (var font = new Font("Segoe UI", 10))
            using (var bold = new Font(font, FontStyle.Bold))
            using (var heading = new Font("Segoe UI", 16, FontStyle.Bold))
            using (var form = new Form {
                Text = Title, StartPosition = FormStartPosition.CenterScreen, BackColor = Color.White,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                Font = font, ClientSize = new Size(490, 252), ShowIcon = false
            })
            {
                form.SuspendLayout();
                form.AutoScaleDimensions = new SizeF(96, 96);
                form.AutoScaleMode = AutoScaleMode.Dpi;
                var notices = new Button { Text = "Credits and licenses", Bounds = new Rectangle(22, 197, 172, 34) };
                notices.Click += (sender, args) => {
                    using (var viewer = new Form {
                        Text = "Credits and licenses", StartPosition = FormStartPosition.CenterParent,
                        ClientSize = new Size(670, 465), Font = font, ShowIcon = false
                    })
                    {
                        viewer.Controls.Add(new TextBox {
                            Multiline = true, ReadOnly = true, BackColor = Color.White, Dock = DockStyle.Fill,
                            ScrollBars = ScrollBars.Vertical, Text = ProfileInstaller.Notices()
                        });
                        viewer.ShowDialog(form);
                    }
                };
                var done = new Button {
                    Text = "Done", Bounds = new Rectangle(362, 197, 104, 34), DialogResult = DialogResult.OK
                };
                form.Controls.AddRange(new Control[] {
                    new Label { Text = created ? "All 7 mods installed" : "All 7 mods already installed",
                        Font = heading, ForeColor = Color.FromArgb(9, 96, 85), AutoSize = true, Location = new Point(19, 18) },
                    new Label { Text = "1.  Restart r2modman and choose Risk of Rain 2 on Steam.",
                        AutoSize = true, Location = new Point(21, 68) },
                    new Label { Text = "2.  Select " + name, Font = bold, AutoSize = true, Location = new Point(21, 99) },
                    new Label { Text = "3.  Choose Start modded, then join the lobby through Steam.",
                        AutoSize = true, Location = new Point(21, 130) },
                    new Label { Text = "Your other profiles are unchanged.", ForeColor = Color.DimGray,
                        AutoSize = true, Location = new Point(21, 159) },
                    done, notices
                });
                form.AcceptButton = form.CancelButton = done;
                form.ResumeLayout(true);
                form.ShowDialog();
            }
        }
    }
}
