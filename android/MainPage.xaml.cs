using CreativeAccountant.Core;
using System.Net.Http.Json;

namespace CreativeAccountant.Mobile;

public partial class MainPage : ContentPage
{
    private readonly AccountingStore _store;
    private readonly AccountingLedgerStore _ledgerStore;
    private readonly Entry _businessName = new() { Placeholder = "اسم المنشأة / الحساب" };
    private readonly Picker _baseCurrency = new() { Title = "العملة الأساسية", ItemsSource = new[] { "YER", "USD", "SAR", "EUR", "AED" }, SelectedIndex = 0 };
    private readonly Picker _businessPicker = new() { Title = "اختر المنشأة" };
    private readonly Entry _chartCode = new() { Placeholder = "رمز الحساب" };
    private readonly Entry _chartName = new() { Placeholder = "اسم الحساب" };
    private readonly Picker _chartClass = new() { Title = "نوع الحساب", ItemsSource = new[] { "Asset", "Liability", "Equity", "Revenue", "Expense" }, SelectedIndex = 0 };
    private readonly Picker _debitAccount = new() { Title = "الحساب المدين" };
    private readonly Picker _creditAccount = new() { Title = "الحساب الدائن" };
    private readonly Picker _voucherCurrency = new() { Title = "عملة القيد", ItemsSource = new[] { "YER", "USD", "SAR", "EUR", "AED" }, SelectedIndex = 0 };
    private readonly Entry _voucherRate = new() { Placeholder = "سعر العملة إلى العملة الأساسية", Keyboard = Keyboard.Numeric, Text = "1" };
    private readonly Entry _voucherAmount = new() { Placeholder = "المبلغ", Keyboard = Keyboard.Numeric };
    private readonly Entry _voucherDescription = new() { Placeholder = "بيان القيد" };
    private readonly Entry _syncUrl = new() { Placeholder = "عنوان الكمبيوتر مثل http://192.168.1.5:5088", Keyboard = Keyboard.Url, Text = Preferences.Get("sync_url", "") };
    private readonly Entry _syncKey = new() { Placeholder = "مفتاح الربط الظاهر في برنامج Windows", Text = Preferences.Get("sync_key", "") };
    private readonly Label _syncStatus = new() { Text = "المزامنة التلقائية: أدخل عنوان الكمبيوتر ومفتاح الربط أولاً", FontSize = 12, TextColor = Colors.Gray };
    private static readonly HttpClient SyncHttp = new() { Timeout = TimeSpan.FromSeconds(20) };
    private bool _syncBusy;
    private readonly Picker _boxPicker = new() { Title = "اختر الصندوق" };
    private readonly Picker _typePicker = new() { Title = "نوع الحركة", ItemsSource = new[] { "قبض", "صرف" }, SelectedIndex = 0 };
    private readonly Picker _fromPicker = new() { Title = "من صندوق" };
    private readonly Picker _toPicker = new() { Title = "إلى صندوق" };
    private readonly Entry _amount = new() { Placeholder = "المبلغ", Keyboard = Keyboard.Numeric };
    private readonly Entry _description = new() { Placeholder = "البيان / الوصف" };
    private readonly Entry _category = new() { Placeholder = "التصنيف (مثلاً: مبيعات، رواتب، مشتريات)" };
    private readonly Entry _newBoxName = new() { Placeholder = "اسم الصندوق" };
    private readonly Entry _newBoxCurrency = new() { Placeholder = "العملة (YER / USD / SAR)", Text = "YER" };
    private readonly Entry _newBoxOpening = new() { Placeholder = "الرصيد الافتتاحي", Keyboard = Keyboard.Numeric, Text = "0" };
    private readonly Entry _transferAmount = new() { Placeholder = "مبلغ التحويل", Keyboard = Keyboard.Numeric };
    private readonly Entry _transferNote = new() { Placeholder = "بيان التحويل" };
    private readonly Label _summary = new() { FontSize = 17, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center };
    private readonly VerticalStackLayout _boxList = new() { Spacing = 8 };
    private readonly VerticalStackLayout _ledgerList = new() { Spacing = 8 };

    public MainPage()
    {
        InitializeComponent();
        _store = new AccountingStore(Path.Combine(FileSystem.AppDataDirectory, "accounting-data.json"));
        _ledgerStore = new AccountingLedgerStore(Path.Combine(FileSystem.AppDataDirectory, "accounting-ledger.json"));
        BuildInterface();
        RefreshAll();
        Dispatcher.StartTimer(TimeSpan.FromMinutes(1), () => { if (!string.IsNullOrWhiteSpace(_syncUrl.Text) && !string.IsNullOrWhiteSpace(_syncKey.Text)) _ = SyncNow(false); return true; });
    }

    private void BuildInterface()
    {
        var root = new VerticalStackLayout { Padding = 18, Spacing = 14 };
        root.Add(new Label { Text = "المحاسب المبدع", FontSize = 29, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, TextColor = Color.FromArgb("#1A4370") });
        root.Add(new Label { Text = "إدارة الصناديق والقبض والصرف والتحويلات", FontSize = 14, HorizontalTextAlignment = TextAlignment.Center });
        root.Add(_summary);

        root.Add(SectionTitle("إضافة صندوق جديد"));
        root.Add(_newBoxName);
        root.Add(_newBoxCurrency);
        root.Add(_newBoxOpening);
        var addBox = new Button { Text = "إضافة الصندوق", BackgroundColor = Color.FromArgb("#1A4370"), TextColor = Colors.White };
        addBox.Clicked += (_, _) => AddBox();
        root.Add(addBox);
        root.Add(_boxList);

        root.Add(SectionTitle("تسجيل قبض أو صرف"));
        root.Add(_typePicker);
        root.Add(_boxPicker);
        root.Add(_amount);
        root.Add(_description);
        root.Add(_category);
        var save = new Button { Text = "حفظ الحركة", BackgroundColor = Color.FromArgb("#177245"), TextColor = Colors.White };
        save.Clicked += (_, _) => SaveMovement();
        root.Add(save);

        root.Add(SectionTitle("تحويل بين الصناديق"));
        root.Add(_fromPicker);
        root.Add(_toPicker);
        root.Add(_transferAmount);
        root.Add(_transferNote);
        var transfer = new Button { Text = "تنفيذ التحويل", BackgroundColor = Color.FromArgb("#B36B16"), TextColor = Colors.White };
        transfer.Clicked += (_, _) => Transfer();
        root.Add(transfer);

        root.Add(SectionTitle("المنشآت والحسابات المحاسبية"));
        root.Add(_businessName);
        root.Add(_baseCurrency);
        var createBusiness = new Button { Text = "إنشاء منشأة / حساب مستقل" };
        createBusiness.Clicked += (_, _) => CreateBusiness();
        root.Add(createBusiness);
        root.Add(_businessPicker);
        _businessPicker.SelectedIndexChanged += (_, _) => RefreshLedgerAccounts();
        root.Add(_chartCode);
        root.Add(_chartName);
        root.Add(_chartClass);
        var addChartAccount = new Button { Text = "إضافة حساب إلى الدليل" };
        addChartAccount.Clicked += (_, _) => AddChartAccount();
        root.Add(addChartAccount);
        root.Add(_debitAccount);
        root.Add(_creditAccount);
        root.Add(_voucherCurrency);
        root.Add(_voucherRate);
        root.Add(_voucherAmount);
        root.Add(_voucherDescription);
        var postVoucher = new Button { Text = "ترحيل قيد يومية مزدوج", BackgroundColor = Color.FromArgb("#1A4370"), TextColor = Colors.White };
        postVoucher.Clicked += (_, _) => PostVoucher();
        root.Add(postVoucher);
        var trialReport = new Button { Text = "ميزان المراجعة" };
        trialReport.Clicked += async (_, _) => await ShowTrialBalance();
        root.Add(trialReport);
        var pnlReport = new Button { Text = "الأرباح والخسائر" };
        pnlReport.Clicked += async (_, _) => await ShowProfitLoss();
        root.Add(pnlReport);
        var balanceSheetReport = new Button { Text = "الميزانية العمومية" };
        balanceSheetReport.Clicked += async (_, _) => await ShowBalanceSheet();
        root.Add(balanceSheetReport);

        root.Add(SectionTitle("آخر الحركات"));
        root.Add(_ledgerList);

        root.Add(SectionTitle("المزامنة التلقائية عبر Wi-Fi"));
        root.Add(new Label { Text = "شغّل برنامج Windows على الكمبيوتر، ثم انسخ عنوان الشبكة ومفتاح الربط الظاهرين في الصفحة الرئيسية إلى الحقلين أدناه. يجب أن يكون الجهازان على شبكة Wi-Fi نفسها.", FontSize = 12, TextColor = Colors.Gray });
        _syncUrl.TextChanged += (_, e) => Preferences.Set("sync_url", e.NewTextValue ?? "");
        _syncKey.TextChanged += (_, e) => Preferences.Set("sync_key", e.NewTextValue ?? "");
        root.Add(_syncUrl);
        root.Add(_syncKey);
        var scanPairing = new Button { Text = "مسح رمز QR من الكمبيوتر" };
        scanPairing.Clicked += async (_, _) => await Navigation.PushModalAsync(new ScanPairingPage((url, key) =>
        {
            _syncUrl.Text = url;
            _syncKey.Text = key;
        }));
        root.Add(scanPairing);
        var syncButton = new Button { Text = "مزامنة الآن", BackgroundColor = Color.FromArgb("#177245"), TextColor = Colors.White };
        syncButton.Clicked += async (_, _) => await SyncNow(true);
        root.Add(syncButton);
        root.Add(_syncStatus);

        var backupButton = new Button { Text = "إنشاء ومشاركة نسخة احتياطية" };
        backupButton.Clicked += async (_, _) => await ShareBackup();
        root.Add(backupButton);
        var csvButton = new Button { Text = "تصدير ومشاركة سجل الحركات CSV" };
        csvButton.Clicked += async (_, _) => await ShareCsv();
        root.Add(csvButton);


        Content = new ScrollView { Content = root };
    }

    private async Task SyncNow(bool showMessage)
    {
        if (_syncBusy) return;
        var baseUrl = (_syncUrl.Text ?? "").Trim().TrimEnd('/');
        var key = (_syncKey.Text ?? "").Trim();
        if (string.IsNullOrWhiteSpace(baseUrl) || string.IsNullOrWhiteSpace(key))
        {
            if (showMessage) await DisplayAlert("إعداد المزامنة", "أدخل عنوان الكمبيوتر ومفتاح الربط أولاً.", "حسناً");
            return;
        }

        _syncBusy = true;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/sync");
            request.Headers.Add("X-Sync-Key", key);
            request.Content = JsonContent.Create(_store.ExportData());
            using var upload = await SyncHttp.SendAsync(request);
            upload.EnsureSuccessStatusCode();

            using var download = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/sync");
            download.Headers.Add("X-Sync-Key", key);
            using var response = await SyncHttp.SendAsync(download);
            response.EnsureSuccessStatusCode();
            var remote = await response.Content.ReadFromJsonAsync<AccountingData>();
            if (remote is null) throw new InvalidOperationException("لم تصل بيانات صالحة من الكمبيوتر.");
            var added = _store.MergeData(remote);

            using var ledgerUpload = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/ledger-sync");
            ledgerUpload.Headers.Add("X-Sync-Key", key);
            ledgerUpload.Content = JsonContent.Create(_ledgerStore.ExportData());
            using var ledgerUploadResponse = await SyncHttp.SendAsync(ledgerUpload);
            ledgerUploadResponse.EnsureSuccessStatusCode();

            using var ledgerDownload = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/ledger-sync");
            ledgerDownload.Headers.Add("X-Sync-Key", key);
            using var ledgerResponse = await SyncHttp.SendAsync(ledgerDownload);
            ledgerResponse.EnsureSuccessStatusCode();
            var remoteLedger = await ledgerResponse.Content.ReadFromJsonAsync<AccountingLedgerData>();
            if (remoteLedger is null) throw new InvalidOperationException("لم تصل بيانات الدليل المحاسبي من الكمبيوتر.");
            _ledgerStore.MergeData(remoteLedger);

            MainThread.BeginInvokeOnMainThread(() => { RefreshAll(); RefreshLedgerBusinesses(); });
            _syncStatus.Text = $"تمت المزامنة بنجاح - {DateTime.Now:HH:mm:ss} - حركات نقدية جديدة: {added}";
            if (showMessage) await DisplayAlert("المزامنة", "تم تبادل البيانات بنجاح.", "حسناً");
        }
        catch (Exception ex)
        {
            _syncStatus.Text = "تعذر الاتصال؛ ستتم إعادة المحاولة تلقائياً عند توفر الشبكة.";
            if (showMessage) await DisplayAlert("تعذر المزامنة", ex.Message, "حسناً");
        }
        finally { _syncBusy = false; }
    }


    private async void CreateBusiness()
    {
        try
        {
            var business = _ledgerStore.CreateBusiness(_businessName.Text ?? "", _baseCurrency.SelectedItem?.ToString() ?? "YER");
            _businessName.Text = "";
            RefreshLedgerBusinesses();
            _businessPicker.SelectedItem = _ledgerStore.GetBusinesses().FirstOrDefault(x => x.Id == business.Id);
            await DisplayAlert("تم", "تم إنشاء المنشأة ودليل الحسابات الأساسي.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private void RefreshLedgerBusinesses()
    {
        var selectedId = (_businessPicker.SelectedItem as BusinessAccount)?.Id;
        var businesses = _ledgerStore.GetBusinesses().ToList();
        _businessPicker.ItemsSource = businesses;
        _businessPicker.ItemDisplayBinding = new Binding(nameof(BusinessAccount.Name));
        if (selectedId.HasValue) _businessPicker.SelectedItem = businesses.FirstOrDefault(x => x.Id == selectedId.Value);
        if (_businessPicker.SelectedItem is null && businesses.Count > 0) _businessPicker.SelectedIndex = 0;
        RefreshLedgerAccounts();
    }

    private void RefreshLedgerAccounts()
    {
        if (_businessPicker.SelectedItem is not BusinessAccount business)
        {
            _debitAccount.ItemsSource = null;
            _creditAccount.ItemsSource = null;
            return;
        }
        var accounts = _ledgerStore.GetAccounts(business.Id).ToList();
        _debitAccount.ItemsSource = accounts;
        _debitAccount.ItemDisplayBinding = new Binding(nameof(ChartAccount.Name));
        _creditAccount.ItemsSource = accounts;
        _creditAccount.ItemDisplayBinding = new Binding(nameof(ChartAccount.Name));
    }

    private async void AddChartAccount()
    {
        try
        {
            if (_businessPicker.SelectedItem is not BusinessAccount business)
                throw new InvalidOperationException("أنشئ منشأة أو اخترها أولاً.");
            if (!Enum.TryParse<AccountClass>(_chartClass.SelectedItem?.ToString(), out var accountClass))
                throw new InvalidOperationException("نوع الحساب غير صحيح.");
            _ledgerStore.AddAccount(business.Id, _chartCode.Text ?? "", _chartName.Text ?? "", accountClass);
            _chartCode.Text = ""; _chartName.Text = "";
            RefreshLedgerAccounts();
            await DisplayAlert("تم", "تمت إضافة الحساب.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private async void PostVoucher()
    {
        try
        {
            if (_businessPicker.SelectedItem is not BusinessAccount business ||
                _debitAccount.SelectedItem is not ChartAccount debit ||
                _creditAccount.SelectedItem is not ChartAccount credit ||
                !decimal.TryParse(_voucherAmount.Text, out var amount) || amount <= 0 ||
                !decimal.TryParse(_voucherRate.Text, out var rate) || rate <= 0)
                throw new InvalidOperationException("حدد المنشأة والحسابين وأدخل مبلغاً وسعر صرف صحيحين.");
            var currency = _voucherCurrency.SelectedItem?.ToString() ?? business.BaseCurrency;
            if (currency == business.BaseCurrency) rate = 1m;
            _ledgerStore.PostVoucher(business.Id, "", DateTime.Today, _voucherDescription.Text ?? "", new[]
            {
                new JournalLine { AccountId=debit.Id, Side=JournalSide.Debit, Amount=amount, CurrencyCode=currency, RateToBase=rate },
                new JournalLine { AccountId=credit.Id, Side=JournalSide.Credit, Amount=amount, CurrencyCode=currency, RateToBase=rate }
            });
            _voucherAmount.Text = ""; _voucherDescription.Text = "";
            await DisplayAlert("تم", "تم ترحيل القيد بعد التحقق من توازن المدين والدائن بالعملة الأساسية.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تعذر ترحيل القيد", ex.Message, "حسناً"); }
    }

    private async Task ShowTrialBalance()
    {
        if (_businessPicker.SelectedItem is not BusinessAccount business) { await DisplayAlert("تنبيه", "اختر منشأة أولاً.", "حسناً"); return; }
        var report = _ledgerStore.GetTrialBalance(business.Id);
        var lines = report.Accounts.Select(x => $"{x.Code} - {x.Name}: مدين {x.Debit:N2} / دائن {x.Credit:N2}");
        var body = string.Join("\\n", lines) + $"\\nالإجمالي مدين: {report.TotalDebit:N2}\\nالإجمالي دائن: {report.TotalCredit:N2}\\nمتوازن: {(report.IsBalanced ? "نعم" : "لا")}";
        await DisplayAlert("ميزان المراجعة", body, "إغلاق");
    }

    private async Task ShowProfitLoss()
    {
        if (_businessPicker.SelectedItem is not BusinessAccount business) { await DisplayAlert("تنبيه", "اختر منشأة أولاً.", "حسناً"); return; }
        var report = _ledgerStore.GetProfitLoss(business.Id, new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today);
        await DisplayAlert("الأرباح والخسائر من بداية العام", $"الإيرادات: {report.Revenue:N2}\\nالمصروفات: {report.Expenses:N2}\\nصافي الربح: {report.NetProfit:N2}", "إغلاق");
    }

    private static Label SectionTitle(string title) => new()
    {
        Text = title, FontSize = 19, FontAttributes = FontAttributes.Bold,
        TextColor = Color.FromArgb("#1A4370"), Margin = new Thickness(0, 12, 0, 0)
    };

    private async void AddBox()
    {
        try
        {
            decimal.TryParse(_newBoxOpening.Text, out var opening);
            _store.AddCashBox(_newBoxName.Text ?? "", string.IsNullOrWhiteSpace(_newBoxCurrency.Text) ? "YER" : _newBoxCurrency.Text, opening);
            _newBoxName.Text = ""; _newBoxOpening.Text = "0";
            RefreshAll();
            await DisplayAlert("تم", "تمت إضافة الصندوق وحفظه.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private async void SaveMovement()
    {
        try
        {
            if (_boxPicker.SelectedItem is not CashBox box || !decimal.TryParse(_amount.Text, out var amount))
                throw new InvalidOperationException("اختر الصندوق وأدخل مبلغاً صحيحاً.");
            _store.AddMovement(_typePicker.SelectedItem?.ToString() ?? "قبض", box.Id, amount, _description.Text ?? "", _category.Text ?? "عام");
            _amount.Text = ""; _description.Text = ""; _category.Text = "";
            RefreshAll();
            await DisplayAlert("تم", "تم حفظ الحركة بنجاح.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private async void Transfer()
    {
        try
        {
            if (_fromPicker.SelectedItem is not CashBox from || _toPicker.SelectedItem is not CashBox to || !decimal.TryParse(_transferAmount.Text, out var amount))
                throw new InvalidOperationException("حدد الصندوقين وأدخل مبلغاً صحيحاً.");
            _store.Transfer(from.Id, to.Id, amount, _transferNote.Text ?? "");
            _transferAmount.Text = ""; _transferNote.Text = "";
            RefreshAll();
            await DisplayAlert("تم", "تم تسجيل التحويل في الصندوقين.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private void RefreshAll()
    {
        RefreshLedgerBusinesses();
        var boxes = _store.GetCashBoxes();
        _boxPicker.ItemsSource = boxes;
        _boxPicker.ItemDisplayBinding = new Binding(nameof(CashBox.Name));
        _fromPicker.ItemsSource = boxes;
        _fromPicker.ItemDisplayBinding = new Binding(nameof(CashBox.Name));
        _toPicker.ItemsSource = boxes;
        _toPicker.ItemDisplayBinding = new Binding(nameof(CashBox.Name));
        _summary.Text = $"الصناديق: {boxes.Count}   |   الحركات: {_store.GetEntries().Count}";
        _boxList.Clear();
        foreach (var box in boxes)
            _boxList.Add(new Label { Text = $"{box.Name} ({box.Currency})  —  الرصيد: {_store.GetBalance(box.Id):N2}", FontSize = 15, Padding = 8, BackgroundColor = Color.FromArgb("#EEF3F8") });
        _ledgerList.Clear();
        foreach (var entry in _store.GetEntries().Take(30))
            _ledgerList.Add(new Label { Text = $"{entry.Date:yyyy-MM-dd HH:mm} | {entry.Type} | {entry.Description} | التصنيف: {entry.Category} | {entry.Amount:N2} {entry.Currency}", FontSize = 13, Padding = 7, BackgroundColor = Color.FromArgb("#F4F6F8") });
    }


    private async Task ShowBalanceSheet()
    {
        if (_businessPicker.SelectedItem is not BusinessAccount business)
        {
            await DisplayAlert("تنبيه", "اختر منشأة أولاً.", "حسناً");
            return;
        }
        var report = _ledgerStore.GetBalanceSheet(business.Id, DateTime.Today);
        await DisplayAlert("الميزانية العمومية",
            $"الأصول: {report.Assets:N2}\\nالالتزامات: {report.Liabilities:N2}\\nحقوق الملكية: {report.Equity:N2}\\nأرباح الفترة المتراكمة: {report.CurrentEarnings:N2}\\nفرق التوازن: {report.Difference:N2}",
            "إغلاق");
    }

    private async Task ShareBackup()
    {
        try
        {
            var fileName = $"CreativeAccountant-Backup-{DateTime.Now:yyyyMMdd-HHmm}.json";
            var path = Path.Combine(FileSystem.CacheDirectory, fileName);
            var json = System.Text.Json.JsonSerializer.Serialize(_store.ExportData(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(path, json, new System.Text.UTF8Encoding(false));
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "مشاركة النسخة الاحتياطية",
                File = new ShareFile(path, "application/json")
            });
        }
        catch (Exception ex)
        {
            await DisplayAlert("تعذر إنشاء النسخة", ex.Message, "حسناً");
        }
    }

    private async Task ShareCsv()
    {
        try
        {
            var fileName = $"CreativeAccountant-Ledger-{DateTime.Now:yyyyMMdd-HHmm}.csv";
            var path = Path.Combine(FileSystem.CacheDirectory, fileName);
            var rows = new List<string> { "التاريخ,النوع,البيان,التصنيف,المبلغ,العملة" };
            foreach (var item in _store.GetEntries())
            {
                var values = new[] { item.Date.ToString("yyyy-MM-dd HH:mm:ss"), item.Type, item.Description, item.Category, item.Amount.ToString(System.Globalization.CultureInfo.InvariantCulture), item.Currency };
                rows.Add(string.Join(",", values.Select(v => "\"" + v.Replace("\"", "\"\"") + "\"")));
            }
            await File.WriteAllTextAsync(path, string.Join(Environment.NewLine, rows), new System.Text.UTF8Encoding(true));
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = "مشاركة سجل الحركات CSV",
                File = new ShareFile(path, "text/csv")
            });
        }
        catch (Exception ex)
        {
            await DisplayAlert("تعذر تصدير السجل", ex.Message, "حسناً");
        }
    }

}
