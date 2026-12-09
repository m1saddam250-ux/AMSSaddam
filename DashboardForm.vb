Imports System.Drawing
Imports System.Windows.Forms

Namespace CreativeAccountant
    Public Class DashboardForm
        Inherits Form

        Private ReadOnly titleLabel As New Label()
        Private ReadOnly statusLabel As New Label()

        Public Sub New()
            Text = "المحاسب المبدع"
            StartPosition = FormStartPosition.CenterScreen
            Size = New Size(1100, 720)
            BackColor = Color.FromArgb(245, 247, 250)
            RightToLeft = RightToLeft.Yes
            RightToLeftLayout = True

            Dim header As New Panel With {
                .Dock = DockStyle.Top,
                .Height = 92,
                .BackColor = Color.FromArgb(24, 52, 79)
            }
            titleLabel.Text = "المحاسب المبدع"
            titleLabel.ForeColor = Color.White
            titleLabel.Font = New Font("Segoe UI", 23, FontStyle.Bold)
            titleLabel.AutoSize = True
            titleLabel.Location = New Point(28, 22)
            header.Controls.Add(titleLabel)
            Controls.Add(header)

            Dim welcome As New Label With {
                .Text = "لوحة التحكم",
                .Font = New Font("Segoe UI", 20, FontStyle.Bold),
                .AutoSize = True,
                .Location = New Point(40, 125)
            }
            Controls.Add(welcome)

            Dim cards As String() = {"الصناديق والمحافظ", "القبض والصرف", "التحويلات", "العملاء والموردون", "العملات", "التقارير"}
            For i As Integer = 0 To cards.Length - 1
                Dim btn As New Button With {
                    .Text = cards(i),
                    .Font = New Font("Segoe UI", 14, FontStyle.Bold),
                    .Size = New Size(280, 110),
                    .Location = New Point(40 + (i Mod 3) * 310, 190 + (i \ 3) * 135),
                    .BackColor = Color.White,
                    .FlatStyle = FlatStyle.Flat
                }
                btn.FlatAppearance.BorderColor = Color.FromArgb(220, 226, 233)
                AddHandler btn.Click, Sub() MessageBox.Show("سيتم تفعيل هذه الوحدة ضمن مراحل التطوير.", "المحاسب المبدع")
                Controls.Add(btn)
            Next

            statusLabel.Text = "الحالة: نسخة تأسيسية – المزامنة السحابية تحتاج إعداد الخادم"
            statusLabel.AutoSize = True
            statusLabel.Font = New Font("Segoe UI", 10)
            statusLabel.Location = New Point(40, 625)
            Controls.Add(statusLabel)
        End Sub
    End Class
End Namespace
