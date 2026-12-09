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
            SyncHost.StartAsync(dataStore).GetAwaiter().GetResult()
            Application.Run(New MainForm(dataStore))
        End Sub
    End Module

    Public Class MainForm
        Inherits Form

        Private ReadOnly store As AccountingStore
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
        Private ReadOnly accountCode As New TextBox()
        Private ReadOnly accountName As New TextBox()
        Private ReadOnly accountType As New ComboBox()
        Private ReadOnly debitAccount As New ComboBox()
        Private ReadOnly creditAccount As New ComboBox()
        Private ReadOnly journalAmount As New TextBox()
        Private ReadOnly journalDescription As New TextBox()
        Private ReadOnly reportGrid As New DataGridView()

        Public Sub New(sharedStore As AccountingStore)
            store = sharedStore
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
            Dim accounting As New TabPage("الحسابات والتقارير")
            tabs.TabPages.Add(home)
            tabs.TabPages.Add(cash)
            tabs.TabPages.Add(operations)
            tabs.TabPages.Add(accounting)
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
            Dim qrButton As New Button With {.Text = "ربط الهاتف QR", .Width = 150, .Height = 34}
            dataTools.Controls.Add(backupButton)
            dataTools.Controls.Add(csvButton)
            dataTools.Controls.Add(qrButton)
            home.Controls.Add(dataTools)
            AddHandler backupButton.Click, AddressOf CreateBackup
            AddHandler csvButton.Click, AddressOf ExportCsv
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

            Dim accountingPanel As New FlowLayoutPanel With {.Dock=DockStyle.Top, .Height=310, .Padding=New Padding(12), .FlowDirection=FlowDirection.RightToLeft, .WrapContents=True, .AutoScroll=True}
            accounting.Controls.Add(accountingPanel)
            accountType.DropDownStyle=ComboBoxStyle.DropDownList
            accountType.Items.AddRange(New Object() {"Asset","Liability","Equity","Income","Expense"})
            accountType.SelectedIndex=0
            AddField(accountingPanel, "رمز الحساب", accountCode, 120)
            AddField(accountingPanel, "اسم الحساب", accountName, 220)
            AddField(accountingPanel, "نوع الحساب", accountType, 150)
            Dim addAccountButton As New Button With {.Text="إضافة حساب", .Width=130, .Height=36}
            accountingPanel.Controls.Add(addAccountButton)
            AddHandler addAccountButton.Click, AddressOf AddLedgerAccount

            AddField(accountingPanel, "الحساب المدين", debitAccount, 220)
            AddField(accountingPanel, "الحساب الدائن", creditAccount, 220)
            AddField(accountingPanel, "المبلغ", journalAmount, 130)
            AddField(accountingPanel, "بيان القيد", journalDescription, 220)
            Dim postButton As New Button With {.Text="ترحيل قيد متوازن", .Width=160, .Height=36}
            accountingPanel.Controls.Add(postButton)
            AddHandler postButton.Click, AddressOf PostJournalEntry

            Dim reportsButton As New Button With {.Text="تحديث ميزان المراجعة", .Width=190, .Height=36}
            accountingPanel.Controls.Add(reportsButton)
            AddHandler reportsButton.Click, AddressOf RefreshReports
            reportGrid.Dock=DockStyle.Fill
            reportGrid.ReadOnly=True
            reportGrid.AllowUserToAddRows=False
            reportGrid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill
            reportGrid.BackgroundColor=Color.White
            accounting.Controls.Add(reportGrid)

            RefreshAll()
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
            Dim accounts = store.GetAccounts()
            For Each combo In New ComboBox() {debitAccount, creditAccount}
                combo.DataSource = Nothing
                combo.DataSource = accounts.ToList()
                combo.DisplayMember = "Code"
                combo.ValueMember = "Id"
            Next
            RefreshReports(Nothing, EventArgs.Empty)
            ledger.DataSource = Nothing
            ledger.DataSource = store.GetEntries().Select(Function(x) New With {.التاريخ = x.Date.ToString("yyyy-MM-dd HH:mm"), .النوع = x.Type, .البيان = x.Description, .التصنيف = x.Category, .المبلغ = x.Amount, .العملة = x.Currency}).ToList()
        End Sub


        Private Sub AddLedgerAccount(sender As Object, e As EventArgs)
            Try
                store.AddAccount(accountCode.Text, accountName.Text, CStr(accountType.SelectedItem))
                accountCode.Clear() : accountName.Clear()
                RefreshAll()
                MessageBox.Show("تم إنشاء الحساب.")
            Catch ex As Exception
                MessageBox.Show(ex.Message, "تنبيه")
            End Try
        End Sub

        Private Sub PostJournalEntry(sender As Object, e As EventArgs)
            Try
                Dim debit = TryCast(debitAccount.SelectedItem, LedgerAccount)
                Dim credit = TryCast(creditAccount.SelectedItem, LedgerAccount)
                Dim value As Decimal
                If debit Is Nothing OrElse credit Is Nothing OrElse debit.Id=credit.Id OrElse Not Decimal.TryParse(journalAmount.Text, value) OrElse value<=0 Then
                    Throw New Exception("حدد حسابين مختلفين وأدخل مبلغاً صحيحاً.")
                End If
                store.PostJournal(journalDescription.Text, New JournalLine() {
                    New JournalLine With {.AccountId=debit.Id, .Debit=value},
                    New JournalLine With {.AccountId=credit.Id, .Credit=value}
                })
                journalAmount.Clear() : journalDescription.Clear()
                RefreshAll()
                MessageBox.Show("تم ترحيل القيد بعد التحقق من توازنه.")
            Catch ex As Exception
                MessageBox.Show(ex.Message, "تعذر ترحيل القيد")
            End Try
        End Sub

        Private Sub RefreshReports(sender As Object, e As EventArgs)
            Dim rows=store.GetTrialBalance()
            reportGrid.DataSource=Nothing
            reportGrid.DataSource=rows.Select(Function(x) New With {.الرمز=x.Code, .الحساب=x.Account, .النوع=x.Type, .مدين=x.Debit, .دائن=x.Credit, .الرصيد=x.Balance}).ToList()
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