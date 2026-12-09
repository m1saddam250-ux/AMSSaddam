Imports System
Imports System.Drawing
Imports System.Linq
Imports System.Windows.Forms
Imports CreativeAccountant.Core

Public Class LedgerManagementForm
    Inherits Form

    Private ReadOnly ledger As AccountingLedgerStore
    Private ReadOnly businessPicker As New ComboBox()
    Private ReadOnly accountGrid As New DataGridView()
    Private ReadOnly reportGrid As New DataGridView()
    Private ReadOnly debitPicker As New ComboBox()
    Private ReadOnly creditPicker As New ComboBox()
    Private ReadOnly accountCode As New TextBox()
    Private ReadOnly accountName As New TextBox()
    Private ReadOnly accountClassPicker As New ComboBox()
    Private ReadOnly voucherNumber As New TextBox()
    Private ReadOnly voucherDescription As New TextBox()
    Private ReadOnly debitAmount As New TextBox()
    Private ReadOnly creditAmount As New TextBox()
    Private ReadOnly currencyCode As New ComboBox()
    Private ReadOnly debitRate As New TextBox()
    Private ReadOnly creditRate As New TextBox()

    Public Sub New(store As AccountingLedgerStore)
        ledger = store
        Text = "المحاسب المبدع - الحسابات والتقارير"
        StartPosition = FormStartPosition.CenterParent
        Size = New Size(1100, 760)
        MinimumSize = New Size(900, 650)
        Font = New Font("Tahoma", 9)
        RightToLeft = RightToLeft.Yes
        RightToLeftLayout = True

        Dim root As New TabControl With {.Dock = DockStyle.Fill}
        Dim setup As New TabPage("المنشآت ودليل الحسابات")
        Dim journal As New TabPage("قيد يومية مزدوج")
        Dim reports As New TabPage("التقارير")
        root.TabPages.AddRange(New TabPage() {setup, journal, reports})
        Controls.Add(root)

        Dim businessPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 100, .FlowDirection = FlowDirection.RightToLeft, .Padding = New Padding(12)}
        setup.Controls.Add(businessPanel)
        businessPicker.Width = 300
        AddField(businessPanel, "المنشأة / الحساب", businessPicker, 310)
        Dim businessName As New TextBox With {.Width = 220}
        AddField(businessPanel, "اسم منشأة جديدة", businessName, 230)
        Dim baseCurrency As New ComboBox With {.Width = 100, .DropDownStyle = ComboBoxStyle.DropDownList}
        baseCurrency.Items.AddRange(New Object() {"YER", "USD", "SAR"})
        baseCurrency.SelectedIndex = 0
        AddField(businessPanel, "العملة الأساسية", baseCurrency, 110)
        Dim createBusiness As New Button With {.Text = "إنشاء منشأة", .Width = 130, .Height = 32}
        businessPanel.Controls.Add(createBusiness)
        AddHandler createBusiness.Click, Sub()
            Try
                ledger.CreateBusiness(businessName.Text, CStr(baseCurrency.SelectedItem))
                businessName.Clear()
                RefreshBusinesses()
                MessageBox.Show("تم إنشاء المنشأة ودليل الحسابات الأساسي.")
            Catch ex As Exception
                MessageBox.Show(ex.Message, "تنبيه")
            End Try
        End Sub

        Dim accountPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 115, .FlowDirection = FlowDirection.RightToLeft, .Padding = New Padding(12)}
        setup.Controls.Add(accountPanel)
        accountClassPicker.DropDownStyle = ComboBoxStyle.DropDownList
        accountClassPicker.Items.AddRange(New Object() {"أصول", "التزامات", "حقوق ملكية", "إيرادات", "مصروفات"})
        accountClassPicker.SelectedIndex = 0
        AddField(accountPanel, "رمز الحساب", accountCode, 120)
        AddField(accountPanel, "اسم الحساب", accountName, 230)
        AddField(accountPanel, "طبيعة الحساب", accountClassPicker, 160)
        Dim addAccount As New Button With {.Text = "إضافة حساب", .Width = 130, .Height = 32}
        accountPanel.Controls.Add(addAccount)
        AddHandler addAccount.Click, AddressOf AddChartAccount
        accountGrid.Dock = DockStyle.Fill
        accountGrid.ReadOnly = True
        accountGrid.AllowUserToAddRows = False
        accountGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        setup.Controls.Add(accountGrid)

        Dim journalPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 300, .FlowDirection = FlowDirection.RightToLeft, .Padding = New Padding(14), .WrapContents = True}
        journal.Controls.Add(journalPanel)
        AddField(journalPanel, "الحساب المدين", debitPicker, 280)
        AddField(journalPanel, "الحساب الدائن", creditPicker, 280)
        AddField(journalPanel, "العملة", currencyCode, 100)
        currencyCode.DropDownStyle = ComboBoxStyle.DropDownList
        currencyCode.Items.AddRange(New Object() {"YER", "USD", "SAR", "EUR", "AED"})
        currencyCode.SelectedIndex = 0
        AddField(journalPanel, "مبلغ المدين", debitAmount, 130)
        AddField(journalPanel, "سعر تحويل المدين", debitRate, 130)
        AddField(journalPanel, "مبلغ الدائن", creditAmount, 130)
        AddField(journalPanel, "سعر تحويل الدائن", creditRate, 130)
        AddField(journalPanel, "رقم القيد (اختياري)", voucherNumber, 150)
        AddField(journalPanel, "البيان", voucherDescription, 260)
        Dim post As New Button With {.Text = "ترحيل القيد بعد التحقق من التوازن", .Width = 280, .Height = 38}
        journalPanel.Controls.Add(post)
        AddHandler post.Click, AddressOf PostJournal
        journal.Controls.Add(New Label With {.Text = "لن يُرحّل أي قيد إلا إذا تساوى إجمالي المدين والدائن بعد تحويلهما إلى العملة الأساسية.", .Dock = DockStyle.Bottom, .Height = 55, .TextAlign = ContentAlignment.MiddleCenter, .ForeColor = Color.DarkBlue})

        Dim reportPanel As New FlowLayoutPanel With {.Dock = DockStyle.Top, .Height = 65, .FlowDirection = FlowDirection.RightToLeft, .Padding = New Padding(10)}
        reports.Controls.Add(reportPanel)
        Dim trial As New Button With {.Text = "ميزان المراجعة", .Width = 170, .Height = 36}
        Dim pnl As New Button With {.Text = "الأرباح والخسائر", .Width = 170, .Height = 36}
        Dim balanceSheet As New Button With {.Text = "الميزانية العمومية", .Width = 180, .Height = 36}
        reportPanel.Controls.Add(trial)
        reportPanel.Controls.Add(pnl)
        reportPanel.Controls.Add(balanceSheet)
        AddHandler trial.Click, AddressOf ShowTrialBalance
        AddHandler pnl.Click, AddressOf ShowProfitLoss
        AddHandler balanceSheet.Click, AddressOf ShowBalanceSheet
        reportGrid.Dock = DockStyle.Fill
        reportGrid.ReadOnly = True
        reportGrid.AllowUserToAddRows = False
        reportGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        reports.Controls.Add(reportGrid)

        AddHandler businessPicker.SelectedIndexChanged, Sub() RefreshAccounts()
        RefreshBusinesses()
    End Sub

    Private Sub AddField(panel As FlowLayoutPanel, caption As String, control As Control, width As Integer)
        Dim wrap As New Panel With {.Width = width, .Height = 60, .Margin = New Padding(4)}
        wrap.Controls.Add(New Label With {.Text = caption, .Dock = DockStyle.Top, .Height = 22, .TextAlign = ContentAlignment.MiddleRight})
        control.Dock = DockStyle.Bottom
        wrap.Controls.Add(control)
        panel.Controls.Add(wrap)
    End Sub

    Private Function SelectedBusiness() As BusinessAccount
        Return TryCast(businessPicker.SelectedItem, BusinessAccount)
    End Function

    Private Sub RefreshBusinesses()
        Dim selectedId As Guid? = If(SelectedBusiness() Is Nothing, CType(Nothing, Guid?), SelectedBusiness().Id)
        businessPicker.DataSource = Nothing
        businessPicker.DataSource = ledger.GetBusinesses().ToList()
        businessPicker.DisplayMember = "Name"
        businessPicker.ValueMember = "Id"
        If selectedId.HasValue Then businessPicker.SelectedValue = selectedId.Value
        RefreshAccounts()
    End Sub

    Private Sub RefreshAccounts()
        Dim business = SelectedBusiness()
        If business Is Nothing Then
            accountGrid.DataSource = Nothing
            debitPicker.DataSource = Nothing
            creditPicker.DataSource = Nothing
            Return
        End If
        Dim accounts = ledger.GetAccounts(business.Id).ToList()
        accountGrid.DataSource = accounts.Select(Function(a) New With {.الرمز = a.Code, .الحساب = a.Name, .النوع = a.Class.ToString()}).ToList()
        For Each picker In New ComboBox() {debitPicker, creditPicker}
            picker.DataSource = Nothing
            picker.DataSource = accounts.ToList()
            picker.DisplayMember = "Name"
            picker.ValueMember = "Id"
        Next
        If business.BaseCurrency <> CStr(currencyCode.SelectedItem) Then
            ' Rates are entered explicitly per journal line; no implicit market-rate assumption.
        End If
    End Sub

    Private Sub AddChartAccount(sender As Object, e As EventArgs)
        Try
            Dim business = SelectedBusiness()
            If business Is Nothing Then Throw New InvalidOperationException("أنشئ منشأة أو اخترها أولاً.")
            Dim kinds = New AccountClass() {AccountClass.Asset, AccountClass.Liability, AccountClass.Equity, AccountClass.Revenue, AccountClass.Expense}
            ledger.AddAccount(business.Id, accountCode.Text, accountName.Text, kinds(accountClassPicker.SelectedIndex))
            accountCode.Clear()
            accountName.Clear()
            RefreshAccounts()
            MessageBox.Show("تمت إضافة الحساب.")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تنبيه")
        End Try
    End Sub

    Private Sub PostJournal(sender As Object, e As EventArgs)
        Try
            Dim business = SelectedBusiness()
            Dim debit = TryCast(debitPicker.SelectedItem, ChartAccount)
            Dim credit = TryCast(creditPicker.SelectedItem, ChartAccount)
            Dim dAmount As Decimal
            Dim cAmount As Decimal
            Dim dRate As Decimal
            Dim cRate As Decimal
            If business Is Nothing OrElse debit Is Nothing OrElse credit Is Nothing Then Throw New InvalidOperationException("اختر المنشأة والحسابين.")
            If Not Decimal.TryParse(debitAmount.Text, dAmount) OrElse Not Decimal.TryParse(creditAmount.Text, cAmount) OrElse Not Decimal.TryParse(debitRate.Text, dRate) OrElse Not Decimal.TryParse(creditRate.Text, cRate) Then Throw New InvalidOperationException("أدخل المبالغ وأسعار الصرف بصورة صحيحة.")
            Dim currency = CStr(currencyCode.SelectedItem)
            ledger.PostVoucher(business.Id, voucherNumber.Text, Date.Today, voucherDescription.Text, {
                New JournalLine With {.AccountId = debit.Id, .Side = JournalSide.Debit, .Amount = dAmount, .CurrencyCode = currency, .RateToBase = dRate},
                New JournalLine With {.AccountId = credit.Id, .Side = JournalSide.Credit, .Amount = cAmount, .CurrencyCode = currency, .RateToBase = cRate}
            })
            voucherNumber.Clear()
            voucherDescription.Clear()
            debitAmount.Clear()
            creditAmount.Clear()
            MessageBox.Show("تم ترحيل القيد بنجاح بعد التحقق من توازن المدين والدائن.")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "لم يتم ترحيل القيد")
        End Try
    End Sub

    Private Sub ShowTrialBalance(sender As Object, e As EventArgs)
        Try
            Dim business = SelectedBusiness()
            If business Is Nothing Then Throw New InvalidOperationException("اختر المنشأة أولاً.")
            Dim report = ledger.GetTrialBalance(business.Id)
            reportGrid.DataSource = report.Accounts.Select(Function(a) New With {.الرمز = a.Code, .الحساب = a.Name, .مدين = a.Debit, .دائن = a.Credit, .الرصيد = a.Balance}).ToList()
            If Not report.IsBalanced Then MessageBox.Show("تنبيه: ميزان المراجعة غير متوازن.", "التقرير")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تنبيه")
        End Try
    End Sub

    Private Sub ShowProfitLoss(sender As Object, e As EventArgs)
        Try
            Dim business = SelectedBusiness()
            If business Is Nothing Then Throw New InvalidOperationException("اختر المنشأة أولاً.")
            Dim report = ledger.GetProfitLoss(business.Id, New Date(Date.Today.Year, 1, 1), Date.Today)
            reportGrid.DataSource = New Object() {
                New With {.البند = "الإيرادات", .المبلغ = report.Revenue},
                New With {.البند = "المصروفات", .المبلغ = report.Expenses},
                New With {.البند = "صافي الربح", .المبلغ = report.NetProfit}
            }
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تنبيه")
        End Try
    End Sub

    Private Sub ShowBalanceSheet(sender As Object, e As EventArgs)
        Try
            Dim business = SelectedBusiness()
            If business Is Nothing Then Throw New InvalidOperationException("اختر المنشأة أولاً.")
            Dim report = ledger.GetBalanceSheet(business.Id, Date.Today)
            reportGrid.DataSource = New Object() {
                New With {.البند = "الأصول", .المبلغ = report.Assets},
                New With {.البند = "الالتزامات", .المبلغ = report.Liabilities},
                New With {.البند = "حقوق الملكية", .المبلغ = report.Equity},
                New With {.البند = "أرباح الفترة المتراكمة", .المبلغ = report.CurrentEarnings},
                New With {.البند = "فرق التوازن", .المبلغ = report.Difference}
            }
            If Math.Abs(report.Difference) > 0.0001D Then MessageBox.Show("الميزانية غير متوازنة. راجع القيود والحسابات.", "تنبيه")
        Catch ex As Exception
            MessageBox.Show(ex.Message, "تنبيه")
        End Try
    End Sub
End Class
