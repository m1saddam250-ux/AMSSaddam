Imports System
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms
Imports CreativeAccountant.Sync
Imports QRCoder

Public Class PairingQrForm
    Inherits Form

    Public Sub New()
        Text = "ربط الهاتف بالمحاسب المبدع"
        StartPosition = FormStartPosition.CenterParent
        Size = New Size(520, 650)
        Font = New Font("Tahoma", 10)
        RightToLeft = RightToLeft.Yes
        RightToLeftLayout = True

        Dim address = SyncHost.Addresses.Split(New String() {"  |  "}, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
        If String.IsNullOrWhiteSpace(address) OrElse String.IsNullOrWhiteSpace(SyncHost.ApiKey) Then
            Controls.Add(New Label With {.Dock = DockStyle.Fill, .TextAlign = ContentAlignment.MiddleCenter, .Text = "تعذر إنشاء رمز الربط. تأكد من اتصال الكمبيوتر بالشبكة."})
            Return
        End If

        Dim payload = "creativeaccountant://pair?url=" & Uri.EscapeDataString(address) & "&key=" & Uri.EscapeDataString(SyncHost.ApiKey)
        Dim picture As New PictureBox With {.Dock = DockStyle.Top, .Height = 390, .SizeMode = PictureBoxSizeMode.Zoom, .BackColor = Color.White}
        Using generator As New QRCodeGenerator()
            Using qrData = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q)
                Using qr As New QRCode(qrData)
                    picture.Image = qr.GetGraphic(10)
                End Using
            End Using
        End Using
        Controls.Add(picture)

        Dim info As New Label With {
            .Dock = DockStyle.Fill,
            .TextAlign = ContentAlignment.MiddleCenter,
            .Padding = New Padding(18),
            .Text = "افتح تطبيق المحاسب المبدع على الهاتف، ثم امسح هذا الرمز بكاميرا الهاتف للاقتران. يجب أن يكون الهاتف والكمبيوتر على شبكة Wi-Fi نفسها." &
                    Environment.NewLine & Environment.NewLine & "عنوان الاتصال: " & address &
                    Environment.NewLine & "مفتاح الربط محمي داخل الرمز؛ لا تشاركه مع الآخرين."
        }
        Controls.Add(info)
        picture.BringToFront()
    End Sub
End Class
