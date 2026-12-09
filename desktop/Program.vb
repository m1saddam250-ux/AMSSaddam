Imports System
Imports System.Drawing
Imports System.IO
Imports System.Linq
Imports System.Windows.Forms
Imports CreativeAccountant.Core
Imports CreativeAccountant.Sync

    Public Module Program
        <STAThread>
        Public Sub Main()
            Application.EnableVisualStyles()
            Application.SetCompatibleTextRenderingDefault(False)
            Dim folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CreativeAccountant")
            Dim dataStore As New AccountingStore(Path.Combine(folder, "accounting-data.json"))
            Dim ledgerStore As New AccountingLedgerStore(Path.Combine(folder, "accounting-ledger.json"))
            SyncHost.StartAsync(dataStore, ledgerStore).GetAwaiter().GetResult()
            Application.Run(New MainForm(dataStore, ledgerStore))
        End Sub
    End Module

    Public Class MainForm
        Inherits Form

        Private ReadOnly store As AccountingStore
        Private ReadOnly ledgerStore As AccountingLedgerStore
        Private ReadOnly boxes As New ComboBox()
        Private ReadOnly moveBox As New ComboBox()
        Private ReadOnly transferFrom As New ComboBox()
        Private ReadOnly transferTo As New ComboBox()
        Private ReadOnly moveType As New ComboBox()
        Private ReadOnly ledger As New DataGridView()
        Private ReadOnly balanceLabel As New Label()
        Private ReadOnly syncInfo As New Label()
        Private ReadOnly boxName As New TextBox()
        Private ReadOnly boxCurrency As New TextBox()
        Private ReadOnly opening As New TextBox()
        Private ReadOnly amount As New TextBox()
        Private ReadOnly description As New TextBox()
        Private ReadOnly category As New TextBox()
        Private ReadOnly transferAmount As New TextBox()
        Private ReadOnly transferDescription As New TextBox()

        Public Sub New(sharedStore As AccountingStore, sharedLedgerStore As AccountingLedgerStore)
            store = sharedStore
            ledgerStore = sharedLedgerStore
            Text = "المحاسب المبدع - Creative Accountant"
            StartPosition = FormStartPosition.CenterScreen
            MinimumSize = New Size(1000, 680)
            Size = New Size(1180, 760)
            Font = New Font("Tahoma", 10)
            BackColor = Color.FromArgb(245, 247, 250)
            RightToLeft = RightToLeft.Yes
            RightToLeftLayout = True

            Dim header As New Label With {.Text = "المحاسب المبدع", .Dock = DockStyle.Top, .Height = 72, .TextAlign = ContentAlignment.MiddleCenter, .Font = New Font("Tahoma", 22, FontStyle.Bold), .ForeColor = Color.White, .BackColor = Color.FromArgb(26, 67, 112)}
            Controls.Add(header)

            Dim tabs As New TabControl With {.Dock = DockStyle.Fill, .Padding = New Point(18, 6)}
            Dim home As New TabPage("الرئيسية")
            Dim cash As New TabPage("الصناديق")
            Dim operations As New TabPage("العمليات")
            tabs.TabPages.Add(home)
            tabs.TabPages.Add(cash)
            tabs.TabPages.Add(operations)
            Controls.Add(tabs)
            header.BringToFront()

            balanceLabel.Dock = DockStyle.Top
            balanceLabel.Height = 55
            balanceLabel.TextAlign = ContentAlignment.MiddleCenter
            balanceLabel.Font = New Font("Tahoma", 15, FontStyle.Bold)
            home.Controls.Add(ledger)
            ledger.Dock = DockStyle.Fill
            ledger.ReadOnly = True
            ledger.AllowUserToAddRows = False
            ledger.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            ledger.SelectionMode = DataGridViewSelectionMode.FullRowSelect
            ledger.BackgroundColor = Color.White
            home.Controls.Add(balanceLabel)
            syncInfo.Dock = DockStyle.Bottom
            syncInfo.Height = 92
            syncInfo.TextAlign = ContentAlignment.MiddleCenter
            syncInfo.Font = New Font("Tahoma", 9)
            syncInfo.Text = "مزامنة الشبكة المحلية مفعّلة على هذا الكمبيوتر" & Environment.NewLine & "العنوان: " & SyncHost.Addresses & Environment.NewLine & "مفتاح الربط: " & SyncHost.ApiKey
            home.Controls.Add(syncInfo)

            Dim dataTools As New FlowLayoutPanel With {.Dock = DockStyle.Bottom, .Height = 58, .FlowDirection = FlowDirection.RightToLeft, .Padding = New Padding(8)}
            Dim backupButton As New Button With {.Text = "نسخة احتياطية", .Width = 150, .Height = 34}
            Dim csvButton As New Button With {.Text = "تصدير سجل الحركات CSV", .Width = 190, .Height = 34}
            Dim accountingButton As New Button With {.Text = "الحسابات والتقارير", .Width = 190, .Height = 34}
            Dim qrButton As New Button With {.Text = "ربط الهاتف QR", .Width = 150, .Height = 34}
            dataTools.Controls.Add(backupButton)
            dataTools.Controls.Add(csvButton)
            dataTools.Controls.Add(accountingButton)
            dataTools.Controls.Add(qrButton)
            home.Controls.Add(dataTools)
            AddHandler backupButton.Click, AddressOf CreateBackup
            AddHandler csvButton.Click, AddressOf ExportCsv
            AddHandler accountingButton.Click, AddressOf OpenLedgerManager
            AddHandler qrButton.Click, AddressOf ShowPairingQr

            Dim cashPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 190, .Padding = New Padding(16), .FlowDirection = FlowDirection.RightToLeft, .WrapContents = True}
            cash.Controls.Add(cashPanel)
            AddField(cashPanel, "اسم الصندوق", boxName, 180)
            AddField(cashPanel, "العملة (YER / USD / SAR)", boxCurrency, 210)
            AddField(cashPanel, "الرصيد الافتتاحي", opening, 150)
            Dim addBox As New Button With {.Text = "إضافة صندوق", .Width = 150, .Height = 36}
            cashPanel.Controls.Add(addBox)
            AddHandler addBox.Click, AddressOf AddCashBox
            Dim boxGrid As New DataGridView With {.Dock = DockStyle.Fill, .ReadOnly = True, .AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, .BackgroundColor = Color.White}
            cash.Controls.Add(boxGrid)
            AddHandler addBox.Click, Sub() boxGrid.DataSource = store.GetCashBoxes().Select(Function(b) New With {.الصندوق = b.Name, .العملة = b.Currency, .الرصيد = store.GetBalance(b.Id)}).ToList()

            Dim opPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 270, .Padding = New Padding(16), .FlowDirection = FlowDirection.RightToLeft, .WrapContents = True}
            operations.Controls.Add(opPanel)
            moveType.DropDownStyle = ComboBoxStyle.DropDownList
            moveType.Items.AddRange(New Object() {"قبض", "صرف"})
            moveType.SelectedIndex = 0
            moveBox.Width = 220
            AddField(opPanel, "نوع الحركة", moveType, 140)
            AddField(opPanel, "الصندوق", moveBox, 240)
            AddField(opPanel, "المبلغ", amount, 140)
            AddField(opPanel, "البيان", description, 260)
            AddField(opPanel, "التصنيف", category, 160)
            Dim saveMove As New Button With {.Text = "حفظ الحركة", .Width = 150, .Height = 36}
            opPanel.Controls.Add(saveMove)
            AddHandler saveMove.Click, AddressOf SaveMovement

            AddField(opPanel, "من صندوق", transferFrom, 220)
            AddField(opPanel, "إلى صندوق", transferTo, 220)
            AddField(opPanel, "مبلغ التحويل", transferAmount, 140)
            AddField(opPanel, "بيان التحويل", transferDescription, 260)
            Dim transferButton As New Button With {.Text = "تنفيذ التحويل", .Width = 150, .Height = 36}
            opPanel.Controls.Add(transferButton)
            AddHandler transferButton.Click, AddressOf DoTransfer

            RefreshAll()
        End Sub


        Private Sub ShowPairingQr(sender As Object, e As EventArgs)
            Try
                Dim address = SyncHost.Addresses.Split(New String() {"  |  "}, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()
                If String.IsNullOrWhiteSpace(address) Then Throw New Exception("لم يتم العثور على عنوان شبكة. تأكد من اتصال الكمبيوتر بشبكة Wi-Fi.")
                Using dialog As New PairingForm(address, SyncHost.ApiKey)
                    dialog.ShowDialog(Me)
                End Using
            Catch ex As Exception
                MessageBox.Show(ex.Message, "ربط الهاتف")
            End Try
        End Sub

        Private Sub OpenLedgerManager(sender As Object, e As EventArgs)
            Using form As New LedgerManagementForm(ledgerStore)
                form.ShowDialog(Me)
            End Using
        End Sub

        Private Sub AddField(panel As FlowLayoutPanel, caption As String, control As Control, width As Integer)
            Dim wrapper As New Panel With {.Width = width, .Height = 66, .Margin = New Padding(6)}
            Dim label As New Label With {.Text = caption, .Dock = DockStyle.Top, .Height = 25, .TextAlign = ContentAlignment.MiddleRight}
            control.Dock = DockStyle.Bottom
            control.Width = width - 4
            wrapper.Controls.Add(control)
            wrapper.Controls.Add(label)
            panel.Controls.Add(wrapper)
        End Sub

        Private Sub AddCashBox(sender As Object, e As EventArgs)
            Try
                Dim start As Decimal = 0
                Decimal.TryParse(opening.Text, start)
                store.AddCashBox(boxName.Text, If(String.IsNullOrWhiteSpace(boxCurrency.Text), "YER", boxCurrency.Text), start)
                boxName.Clear() : boxCurrency.Clear() : opening.Clear()
                RefreshAll()
                MessageBox.Show("تمت إضافة الصندوق وحفظه.", "المحاسب المبدع")
            Catch ex As Exception
                MessageBox.Show(ex.Message, "تنبيه")
            End Try
        End Sub

        Private Sub SaveMovement(sender As Object, e As EventArgs)
            Try
                Dim selected = TryCast(moveBox.SelectedItem, CashBox)
                Dim value As Decimal
                If selected Is Nothing OrElse Not Decimal.TryParse(amount.Text, value) Then Throw New Exception("اختر الصندوق وأدخل مبلغاً صحيحاً.")
                store.AddMovement(CStr(moveType.SelectedItem), selected.Id, value, description.Text, category.Text)
                amount.Clear() : description.Clear() : category.Clear()
                RefreshAll()
                MessageBox.Show("تم حفظ الحركة بنجاح.")
            Catch ex As Exception
                MessageBox.Show(ex.Message, "تنبيه")
            End Try
        End Sub

        Private Sub DoTransfer(sender As Object, e As EventArgs)
            Try
                Dim source = TryCast(transferFrom.SelectedItem, CashBox)
                Dim target = TryCast(transferTo.SelectedItem, CashBox)
                Dim value As Decimal
                If source Is Nothing OrElse target Is Nothing OrElse Not Decimal.TryParse(transferAmount.Text, value) Then Throw New Exception("حدد الصندوقين وأدخل مبلغاً صحيحاً.")
                store.Transfer(source.Id, target.Id, value, transferDescription.Text)
                transferAmount.Clear() : transferDescription.Clear()
                RefreshAll()
                MessageBox.Show("تم تسجيل التحويل في الصندوقين.")
            Catch ex As Exception
                MessageBox.Show(ex.Message, "تنبيه")
            End Try
        End Sub

        Private Sub RefreshAll()
            Dim list = store.GetCashBoxes()
            For Each combo In New ComboBox() {moveBox, transferFrom, transferTo}
                combo.DataSource = Nothing
                combo.DataSource = list.ToList()
                combo.DisplayMember = "Name"
                combo.ValueMember = "Id"
            Next
            Dim summaries = list.Select(Function(b) New With {.الصندوق = b.Name, .العملة = b.Currency, .الرصيد = store.GetBalance(b.Id)}).ToList()
            balanceLabel.Text = "عدد الصناديق: " & list.Count.ToString() & "     |     إجمالي الحركات: " & store.GetEntries().Count.ToString()
            ledger.DataSource = Nothing
            ledger.DataSource = store.GetEntries().Select(Function(x) New With {.التاريخ = x.Date.ToString("yyyy-MM-dd HH:mm"), .النوع = x.Type, .البيان = x.Description, .التصنيف = x.Category, .المبلغ = x.Amount, .العملة = x.Currency}).ToList()
        End Sub

        Private Sub CreateBackup(sender As Object, e As EventArgs)
            Try
                Using dialog As New SaveFileDialog()
                    dialog.Title = "حفظ نسخة احتياطية"
                    dialog.Filter = "JSON Backup (*.json)|*.json"
                    dialog.FileName = "CreativeAccountant-Backup-" & DateTime.Now.ToString("yyyyMMdd-HHmm") & ".json"
                    If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
                    Dim json = System.Text.Json.JsonSerializer.Serialize(store.ExportData(), New System.Text.Json.JsonSerializerOptions With {.WriteIndented = True})
                    File.WriteAllText(dialog.FileName, json, New System.Text.UTF8Encoding(False))
                End Using
                MessageBox.Show("تم إنشاء النسخة الاحتياطية بنجاح.", "المحاسب المبدع")
            Catch ex As Exception
                MessageBox.Show("تعذر إنشاء النسخة الاحتياطية: " & ex.Message, "تنبيه")
            End Try
        End Sub

        Private Sub ExportCsv(sender As Object, e As EventArgs)
            Try
                Using dialog As New SaveFileDialog()
                    dialog.Title = "تصدير سجل الحركات"
                    dialog.Filter = "CSV (*.csv)|*.csv"
                    dialog.FileName = "CreativeAccountant-Ledger-" & DateTime.Now.ToString("yyyyMMdd-HHmm") & ".csv"
                    If dialog.ShowDialog(Me) <> DialogResult.OK Then Return
                    Dim rows As New List(Of String) From {"التاريخ,النوع,البيان,التصنيف,المبلغ,العملة"}
                    For Each item In store.GetEntries()
                        Dim values = New String() {item.Date.ToString("yyyy-MM-dd HH:mm:ss"), item.Type, item.Description, item.Category, item.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture), item.Currency}
                        rows.Add(String.Join(",", values.Select(Function(v) """" & v.Replace("""", """""") & """")))
                    Next
                    File.WriteAllText(dialog.FileName, String.Join(Environment.NewLine, rows), New System.Text.UTF8Encoding(True))
                End Using
                MessageBox.Show("تم تصدير سجل الحركات بنجاح.", "المحاسب المبدع")
            Catch ex As Exception
                MessageBox.Show("تعذر تصدير السجل: " & ex.Message, "تنبيه")
            End Try
        End Sub

    End Class