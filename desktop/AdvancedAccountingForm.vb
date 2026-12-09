Imports System
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms
Imports CreativeAccountant.Core

Public Class AdvancedAccountingForm
    Inherits Form

    Private ReadOnly engine As AccountingEngine
    Private ReadOnly accountsGrid As New DataGridView()
    Private ReadOnly currencyGrid As New DataGridView()
    Private ReadOnly trialGrid As New DataGridView()
    Private ReadOnly accountCode As New TextBox()
    Private ReadOnly accountName As New TextBox()
    Private ReadOnly accountType As New ComboBox()
    Private ReadOnly currencyCode As New TextBox()
    Private ReadOnly currencyName As New TextBox()
    Private ReadOnly rateFrom As New ComboBox()
    Private ReadOnly rateTo As New ComboBox()
    Private ReadOnly rateValue As New TextBox()
    Private ReadOnly dateFrom As New DateTimePicker()
    Private ReadOnly dateTo As New DateTimePicker()
    Private ReadOnly journalDescription As New TextBox()
    Private ReadOnly debitAccount As New ComboBox()
    Private ReadOnly creditAccount As New ComboBox()
    Private ReadOnly journalAmount As New TextBox()
    Private ReadOnly journalCurrency As New ComboBox()
    Private ReadOnly journalRate As New TextBox()
    Private ReadOnly journalGrid As New DataGridView()
    Private ReadOnly partyGrid As New DataGridView()
    Private ReadOnly partyName As New TextBox()
    Private ReadOnly partyPhone As New TextBox()
    Private ReadOnly partyType As New ComboBox()

    Public Sub New(value As AccountingEngine)
        engine = value
        Text = "المحاسبة المتقدمة والتقارير - المحاسب المبدع"
        StartPosition = FormStartPosition.CenterParent
        Size = New Size(1100, 760)
        MinimumSize = New Size(900, 650)
        Font = New Font("Tahoma", 10)
        RightToLeft = RightToLeft.Yes
        RightToLeftLayout = True

        Dim tabs As New TabControl With {.Dock = DockStyle.Fill}
        Dim accountsTab As New TabPage("دليل الحسابات")
        Dim currenciesTab As New TabPage("العملات وأسعار الصرف")
        Dim reportsTab As New TabPage("التقارير")
        Dim journalTab As New TabPage("القيود اليومية")
        Dim partiesTab As New TabPage("العملاء والموردون")
        tabs.TabPages.Add(accountsTab)
        tabs.TabPages.Add(currenciesTab)
        tabs.TabPages.Add(journalTab)
        tabs.TabPages.Add(partiesTab)
        tabs.TabPages.Add(reportsTab)
        Controls.Add(tabs)

        Dim accountPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 125, .Padding = New Padding(10), .FlowDirection = FlowDirection.RightToLeft}
        accountsTab.Controls.Add(accountsGrid)
        accountsGrid.Dock = DockStyle.Fill
        accountsGrid.ReadOnly = True
        accountsGrid.AllowUserToAddRows = False
        accountsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        accountsTab.Controls.Add(accountPanel)
        accountType.DropDownStyle = ComboBoxStyle.DropDownList
        accountType.Items.AddRange(New Object() {"Asset", "Liability", "Equity", "Revenue", "Expense"})
        accountType.SelectedIndex = 0
        AddField(accountPanel, "رمز الحساب", accountCode, 130)
        AddField(accountPanel, "اسم الحساب", accountName, 220)
        AddField(accountPanel, "نوع الحساب", accountType, 140)
        Dim addAccountButton As New Button With {.Text = "إضافة حساب", .Width = 130, .Height = 34}
        accountPanel.Controls.Add(addAccountButton)
        AddHandler addAccountButton.Click, AddressOf AddAccount

        Dim currencyPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 185, .Padding = New Padding(10), .FlowDirection = FlowDirection.RightToLeft}
        currenciesTab.Controls.Add(currencyGrid)
        currencyGrid.Dock = DockStyle.Fill
        currencyGrid.ReadOnly = True
        currencyGrid.AllowUserToAddRows = False
        currencyGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        currenciesTab.Controls.Add(currencyPanel)
        AddField(currencyPanel, "رمز العملة", currencyCode, 120)
        AddField(currencyPanel, "اسم العملة", currencyName, 180)
        Dim addCurrencyButton As New Button With {.Text = "إضافة عملة", .Width = 120, .Height = 34}
        currencyPanel.Controls.Add(addCurrencyButton)
        AddHandler addCurrencyButton.Click, AddressOf AddCurrency
        AddField(currencyPanel, "من", rateFrom, 110)
        AddField(currencyPanel, "إلى", rateTo, 110)
        AddField(currencyPanel, "سعر الصرف", rateValue, 120)
        Dim addRateButton As New Button With {.Text = "حفظ سعر الصرف", .Width = 145, .Height = 34}
        currencyPanel.Controls.Add(addRateButton)
        AddHandler addRateButton.Click, AddressOf AddRate

        Dim journalPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 180, .Padding = New Padding(10), .FlowDirection = FlowDirection.RightToLeft}
        journalTab.Controls.Add(journalGrid)
        journalGrid.Dock = DockStyle.Fill
        journalGrid.ReadOnly = True
        journalGrid.AllowUserToAddRows = False
        journalGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        journalTab.Controls.Add(journalPanel)
        AddField(journalPanel, "بيان القيد", journalDescription, 220)
        AddField(journalPanel, "الحساب المدين", debitAccount, 180)
        AddField(journalPanel, "الحساب الدائن", creditAccount, 180)
        AddField(journalPanel, "المبلغ", journalAmount, 120)
        AddField(journalPanel, "العملة", journalCurrency, 100)
        AddField(journalPanel, "سعر الصرف إلى العملة الأساسية", journalRate, 150)
        Dim postButton As New Button With {.Text = "ترحيل القيد", .Width = 130, .Height = 34}
        journalPanel.Controls.Add(postButton)
        AddHandler postButton.Click, AddressOf PostJournal

        Dim partyPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 120, .Padding = New Padding(10), .FlowDirection = FlowDirection.RightToLeft}
        partiesTab.Controls.Add(partyGrid)
        partyGrid.Dock = DockStyle.Fill
        partyGrid.ReadOnly = True
        partyGrid.AllowUserToAddRows = False
        partyGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        partiesTab.Controls.Add(partyPanel)
        partyType.DropDownStyle = ComboBoxStyle.DropDownList
        partyType.Items.AddRange(New Object() {"Customer", "Supplier"})
        partyType.SelectedIndex = 0
        AddField(partyPanel, "الاسم", partyName, 220)
        AddField(partyPanel, "الهاتف", partyPhone, 160)
        AddField(partyPanel, "النوع", partyType, 130)
        Dim addPartyButton As New Button With {.Text = "إضافة عميل / مورد", .Width = 170, .Height = 34}
        partyPanel.Controls.Add(addPartyButton)
        AddHandler addPartyButton.Click, AddressOf AddParty

        Dim reportPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 80, .Padding = New Padding(10), .FlowDirection = FlowDirection.RightToLeft}
        reportsTab.Controls.Add(trialGrid)
        trialGrid.Dock = DockStyle.Fill
        trialGrid.ReadOnly = True
        trialGrid.AllowUserToAddRows = False
        trialGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        reportsTab.Controls.Add(reportPanel)
        dateFrom.Value = New DateTime(Date.Today.Year, Date.Today.Month, 1)
        dateTo.Value = Date.Today
        AddField(reportPanel, "من تاريخ", dateFrom, 150)
        AddField(reportPanel, "إلى تاريخ", dateTo, 150)
        Dim trialButton As New Button With {.Text = "ميزان المراجعة", .Width = 150, .Height = 34}
        Dim profitButton As New Button With {.Text = "الأرباح والخسائر", .Width = 160, .Height = 34}
        Dim balanceButton As New Button With {.Text = "الميزانية العمومية", .Width = 160, .Height = 34}
        reportPanel.Controls.Add(trialButton)
        reportPanel.Controls.Add(profitButton)
        reportPanel.Controls.Add(balanceButton)
        AddHandler trialButton.Click, AddressOf ShowTrialBalance
        AddHandler profitButton.Click, AddressOf ShowProfitLoss
        AddHandler balanceButton.Click, AddressOf ShowBalanceSheet
        RefreshData()
    End Sub

    Private Sub AddField(panel As FlowLayoutPanel, caption As String, control As Control, width As Integer)
        Dim wrapper As New Panel With {.Width = width, .Height = 62, .Margin = New Padding(4)}
        Dim label As New Label With {.Text = caption, .Dock = DockStyle.Top, .Height = 24, .TextAlign = ContentAlignment.MiddleRight}
        control.Dock = DockStyle.Bottom
        control.Width = width - 4
        wrapper.Controls.Add(control)
        wrapper.Controls.Add(label)
        panel.Controls.Add(wrapper)
    End Sub

    Private Sub AddAccount(sender As Object, e As EventArgs)
        Try
            engine.AddAccount(accountCode.Text, accountName.Text, CStr(accountType.SelectedItem))
            accountCode.Clear() : accountName.Clear()
            RefreshData()
            MessageBox.Show("تمت إضافة الحساب.")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تنبيه")
        End Try
    End Sub

    Private Sub AddParty(sender As Object, e As EventArgs)
        Try
            engine.AddParty(partyName.Text, If(CStr(partyType.SelectedItem) = "Supplier", "Supplier", "Customer"), partyPhone.Text)
            partyName.Clear() : partyPhone.Clear()
            RefreshData()
            MessageBox.Show("تمت إضافة العميل أو المورد.")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تنبيه")
        End Try
    End Sub

    Private Sub AddCurrency(sender As Object, e As EventArgs)
        Try
            engine.AddCurrency(currencyCode.Text, currencyName.Text)
            currencyCode.Clear() : currencyName.Clear()
            RefreshData()
            MessageBox.Show("تمت إضافة العملة.")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تنبيه")
        End Try
    End Sub

    Private Sub AddRate(sender As Object, e As EventArgs)
        Try
            Dim rate As Decimal
            If rateFrom.SelectedItem Is Nothing OrElse rateTo.SelectedItem Is Nothing OrElse Not Decimal.TryParse(rateValue.Text, rate) Then Throw New Exception("أدخل عملتين وسعر صرف صحيحاً.")
            engine.SetExchangeRate(CStr(rateFrom.SelectedItem), CStr(rateTo.SelectedItem), rate, Date.Today)
            rateValue.Clear()
            MessageBox.Show("تم حفظ سعر الصرف.")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تنبيه")
        End Try
    End Sub

    Private Sub PostJournal(sender As Object, e As EventArgs)
        Try
            Dim debit = TryCast(debitAccount.SelectedItem, LedgerAccount)
            Dim credit = TryCast(creditAccount.SelectedItem, LedgerAccount)
            Dim amount As Decimal
            Dim rate As Decimal
            If debit Is Nothing OrElse credit Is Nothing OrElse debit.Id = credit.Id OrElse
               Not Decimal.TryParse(journalAmount.Text, amount) OrElse amount <= 0 OrElse
               Not Decimal.TryParse(journalRate.Text, rate) OrElse rate <= 0 OrElse journalCurrency.SelectedItem Is Nothing Then
                Throw New Exception("أدخل حسابين مختلفين ومبلغاً وسعر صرف صحيحين.")
            End If
            engine.PostJournal(journalDescription.Text, Date.Today, New JournalLine() {
                New JournalLine With {.AccountId = debit.Id, .Debit = amount, .Currency = CStr(journalCurrency.SelectedItem), .ExchangeRate = rate},
                New JournalLine With {.AccountId = credit.Id, .Credit = amount, .Currency = CStr(journalCurrency.SelectedItem), .ExchangeRate = rate}
            })
            journalDescription.Clear() : journalAmount.Clear()
            RefreshData()
            MessageBox.Show("تم ترحيل القيد المتوازن بنجاح.")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تعذر ترحيل القيد")
        End Try
    End Sub

    Private Sub ShowTrialBalance(sender As Object, e As EventArgs)
        Dim report = engine.GetTrialBalance(dateTo.Value)
        trialGrid.DataSource = report.Accounts.Select(Function(x) New With {.الرمز = x.Code, .الحساب = x.Name, .المدين = x.Debit, .الدائن = x.Credit, .الرصيد = x.Balance}).ToList()
        MessageBox.Show("إجمالي المدين: " & report.TotalDebit.ToString("N2") & Environment.NewLine &
                        "إجمالي الدائن: " & report.TotalCredit.ToString("N2") & Environment.NewLine &
                        If(report.IsBalanced, "الميزان متوازن", "تحذير: الميزان غير متوازن"), "ميزان المراجعة")
    End Sub

    Private Sub ShowProfitLoss(sender As Object, e As EventArgs)
        Dim report = engine.GetProfitLoss(dateFrom.Value, dateTo.Value)
        trialGrid.DataSource = New Object() {
            New With {.البند = "الإيرادات", .المبلغ = report.Revenue},
            New With {.البند = "المصروفات", .المبلغ = report.Expenses},
            New With {.البند = "صافي الربح / الخسارة", .المبلغ = report.NetProfit}
        }
    End Sub

    Private Sub ShowBalanceSheet(sender As Object, e As EventArgs)
        Dim report = engine.GetBalanceSheet(dateTo.Value)
        trialGrid.DataSource = New Object() {
            New With {.البند = "الأصول", .المبلغ = report.Assets},
            New With {.البند = "الالتزامات", .المبلغ = report.Liabilities},
            New With {.البند = "حقوق الملكية", .المبلغ = report.Equity},
            New With {.البند = "الأرباح المحتجزة", .المبلغ = report.RetainedEarnings},
            New With {.البند = "فرق الموازنة", .المبلغ = report.Difference}
        }
        MessageBox.Show("فرق الموازنة: " & report.Difference.ToString("N2"), "الميزانية العمومية")
    End Sub

    Private Sub RefreshData()
        accountsGrid.DataSource = engine.GetAccounts().Select(Function(x) New With {.الرمز = x.Code, .الحساب = x.Name, .النوع = x.Type, .نشط = x.IsActive}).ToList()
        currencyGrid.DataSource = engine.GetCurrencies().Select(Function(x) New With {.الرمز = x.Code, .العملة = x.Name, .العملة_الأساسية = x.IsBase}).ToList()
        partyGrid.DataSource = engine.GetParties().Select(Function(x) New With {.الاسم = x.Name, .النوع = If(x.Type = "Customer", "عميل", "مورد"), .الهاتف = x.Phone}).ToList()
        Dim accountList = engine.GetAccounts().Where(Function(x) x.IsActive).ToList()
        debitAccount.DataSource = Nothing : debitAccount.DataSource = accountList.ToList() : debitAccount.DisplayMember = "Name" : debitAccount.ValueMember = "Id"
        creditAccount.DataSource = Nothing : creditAccount.DataSource = accountList.ToList() : creditAccount.DisplayMember = "Name" : creditAccount.ValueMember = "Id"
        journalCurrency.Items.Clear()
        journalCurrency.Items.AddRange(engine.GetCurrencies().Select(Function(x) x.Code).Cast(Of Object)().ToArray())
        If journalCurrency.Items.Count > 0 Then journalCurrency.SelectedIndex = 0
        If String.IsNullOrWhiteSpace(journalRate.Text) Then journalRate.Text = "1"
        journalGrid.DataSource = engine.GetJournalEntries().Select(Function(x) New With {.رقم_القيد = x.Number, .التاريخ = x.Date.ToString("yyyy-MM-dd"), .البيان = x.Description, .عدد_السطور = x.Lines.Count}).ToList()
        Dim codes = engine.GetCurrencies().Select(Function(x) x.Code).ToList()
        rateFrom.Items.Clear() : rateTo.Items.Clear()
        rateFrom.Items.AddRange(codes.Cast(Of Object)().ToArray())
        rateTo.Items.AddRange(codes.Cast(Of Object)().ToArray())
        If rateFrom.Items.Count > 0 Then rateFrom.SelectedIndex = 0
        If rateTo.Items.Count > 1 Then rateTo.SelectedIndex = 1
    End Sub
End Class
