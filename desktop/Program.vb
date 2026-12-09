Imports System
Imports System.Drawing
Imports System.Windows.Forms

Namespace CreativeAccountant
    Friend Module Program
        <STAThread>
        Public Sub Main()
            ApplicationConfiguration.Initialize()
            Application.Run(New MainForm())
        End Sub
    End Module

    Public Class MainForm
        Inherits Form

        Public Sub New()
            Text = "المحاسب المبدع - Creative Accountant"
            StartPosition = FormStartPosition.CenterScreen
            MinimumSize = New Size(900, 600)
            BackColor = Color.FromArgb(245, 247, 250)

            Dim header As New Label With {
                .Text = "المحاسب المبدع",
                .Dock = DockStyle.Top,
                .Height = 85,
                .TextAlign = ContentAlignment.MiddleCenter,
                .Font = New Font("Tahoma", 22, FontStyle.Bold),
                .ForeColor = Color.White,
                .BackColor = Color.FromArgb(26, 67, 112)
            }

            Dim info As New Label With {
                .Text = "النسخة التأسيسية - سيتم إضافة الصناديق والعملات والقيود والتقارير والمزامنة في المراحل التالية.",
                .Dock = DockStyle.Fill,
                .TextAlign = ContentAlignment.MiddleCenter,
                .Font = New Font("Tahoma", 13, FontStyle.Regular),
                .ForeColor = Color.FromArgb(45, 55, 72)
            }

            Controls.Add(info)
            Controls.Add(header)
        End Sub
    End Class
End Namespace
