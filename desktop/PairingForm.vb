Imports System.Drawing
Imports System.Text.Json
Imports System.Windows.Forms
Imports QRCoder

Namespace CreativeAccountant
    Public Class PairingForm
        Inherits Form

        Public Sub New(serviceUrl As String, apiKey As String)
            Text = "ربط الهاتف عبر QR"
            StartPosition = FormStartPosition.CenterParent
            Size = New Size(430, 520)
            RightToLeft = RightToLeft.Yes
            RightToLeftLayout = True
            Font = New Font("Tahoma", 10)

            Dim heading As New Label With {
                .Text = "امسح الرمز من تطبيق المحاسب المبدع على الهاتف",
                .Dock = DockStyle.Top, .Height = 58,
                .TextAlign = ContentAlignment.MiddleCenter,
                .Font = New Font("Tahoma", 12, FontStyle.Bold)
            }
            Dim picture As New PictureBox With {
                .Dock = DockStyle.Fill, .SizeMode = PictureBoxSizeMode.Zoom,
                .BackColor = Color.White, .Padding = New Padding(20)
            }
            Dim footer As New Label With {
                .Text = "تأكد من اتصال الهاتف والكمبيوتر بشبكة Wi-Fi نفسها. لا تشارك رمز الربط مع الآخرين.",
                .Dock = DockStyle.Bottom, .Height = 64,
                .TextAlign = ContentAlignment.MiddleCenter
            }
            Controls.Add(picture)
            Controls.Add(footer)
            Controls.Add(heading)

            Dim payload = JsonSerializer.Serialize(New With {.url = serviceUrl, .key = apiKey})
            Using generator As New QRCodeGenerator()
                Using data = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q)
                    Using qr As New QRCode(data)
                        picture.Image = qr.GetGraphic(8)
                    End Using
                End Using
            End Using
        End Sub
    End Class
End Namespace
