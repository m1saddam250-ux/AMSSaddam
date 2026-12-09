using CreativeAccountant.Core;
using System.Net.Http.Json;

namespace CreativeAccountant.Mobile;

public partial class MainPage : ContentPage
{
    private readonly AccountingStore _store;
    private readonly AccountingEngine _engine;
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
    private readonly Entry _transferRate = new() { Placeholder = "سعر الصرف (1 للعملة نفسها)", Keyboard = Keyboard.Numeric, Text = "1" };
    private readonly Label _summary = new() { FontSize = 17, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center };
    private readonly VerticalStackLayout _boxList = new() { Spacing = 8 };
    private readonly VerticalStackLayout _ledgerList = new() { Spacing = 8 };
    private readonly Entry _accountCode = new() { Placeholder = "رمز الحساب" };
    private readonly Entry _accountName = new() { Placeholder = "اسم الحساب" };
    private readonly Picker _accountType = new() { Title = "نوع الحساب", ItemsSource = new[] { "Asset", "Liability", "Equity", "Revenue", "Expense" }, SelectedIndex = 0 };
    private readonly Picker _debitAccount = new() { Title = "الحساب المدين" };
    private readonly Picker _creditAccount = new() { Title = "الحساب الدائن" };
    private readonly Entry _journalDescription = new() { Placeholder = "بيان القيد" };
    private readonly Entry _journalAmount = new() { Placeholder = "مبلغ القيد", Keyboard = Keyboard.Numeric };
    private readonly Entry _journalRate = new() { Placeholder = "سعر الصرف إلى العملة الأساسية", Keyboard = Keyboard.Numeric, Text = "1" };
    private readonly Picker _journalCurrency = new() { Title = "عملة القيد" };
    private readonly Entry _currencyCode = new() { Placeholder = "رمز العملة مثل EUR" };
    private readonly Entry _currencyName = new() { Placeholder = "اسم العملة" };
    private readonly Picker _rateFrom = new() { Title = "من عملة" };
    private readonly Picker _rateTo = new() { Title = "إلى عملة" };
    private readonly Entry _rateValue = new() { Placeholder = "سعر الصرف", Keyboard = Keyboard.Numeric };
    private readonly Entry _partyName = new() { Placeholder = "اسم العميل أو المورد" };
    private readonly Entry _partyPhone = new() { Placeholder = "رقم الهاتف" };
    private readonly Picker _partyType = new() { Title = "نوع الجهة", ItemsSource = new[] { "Customer", "Supplier" }, SelectedIndex = 0 };

    public MainPage()
    {
        InitializeComponent();
        _store = new AccountingStore(Path.Combine(FileSystem.AppDataDirectory, "accounting-data.json"));
        _engine = new AccountingEngine(Path.Combine(FileSystem.AppDataDirectory, "accounting-modules.json"));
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
        root.Add(_transferRate);
        var transfer = new Button { Text = "تنفيذ التحويل", BackgroundColor = Color.FromArgb("#B36B16"), TextColor = Colors.White };
        transfer.Clicked += (_, _) => Transfer();
        root.Add(transfer);

        root.Add(SectionTitle("آخر الحركات"));
        root.Add(_ledgerList);

        root.Add(SectionTitle("دليل الحسابات"));
        root.Add(_accountCode);
        root.Add(_accountName);
        root.Add(_accountType);
        var addAccount = new Button { Text = "إضافة حساب محاسبي" };
        addAccount.Clicked += (_, _) => AddMobileAccount();
        root.Add(addAccount);

        root.Add(SectionTitle("القيود اليومية المزدوجة"));
        root.Add(_journalDescription);
        root.Add(_debitAccount);
        root.Add(_creditAccount);
        root.Add(_journalAmount);
        root.Add(_journalCurrency);
        root.Add(_journalRate);
        var postJournal = new Button { Text = "ترحيل قيد متوازن", BackgroundColor = Color.FromArgb("#177245"), TextColor = Colors.White };
        postJournal.Clicked += (_, _) => PostMobileJournal();
        root.Add(postJournal);

        root.Add(SectionTitle("العملات وأسعار الصرف"));
        root.Add(_currencyCode);
        root.Add(_currencyName);
        var addCurrency = new Button { Text = "إضافة عملة" };
        addCurrency.Clicked += (_, _) => AddMobileCurrency();
        root.Add(addCurrency);
        root.Add(_rateFrom);
        root.Add(_rateTo);
        root.Add(_rateValue);
        var saveRate = new Button { Text = "حفظ سعر الصرف" };
        saveRate.Clicked += (_, _) => SaveMobileRate();
        root.Add(saveRate);

        root.Add(SectionTitle("العملاء والموردون"));
        root.Add(_partyName);
        root.Add(_partyPhone);
        root.Add(_partyType);
        var addParty = new Button { Text = "إضافة عميل / مورد" };
        addParty.Clicked += (_, _) => AddMobileParty();
        root.Add(addParty);

        root.Add(SectionTitle("التقارير المحاسبية"));
        var trialReport = new Button { Text = "ميزان المراجعة" };
        trialReport.Clicked += (_, _) => ShowMobileTrialBalance();
        var profitReport = new Button { Text = "الأرباح والخسائر" };
        profitReport.Clicked += (_, _) => ShowMobileProfitLoss();
        var balanceReport = new Button { Text = "الميزانية العمومية" };
        balanceReport.Clicked += (_, _) => ShowMobileBalanceSheet();
        root.Add(trialReport);
        root.Add(profitReport);
        root.Add(balanceReport);

        root.Add(SectionTitle("المزامنة التلقائية عبر Wi-Fi"));
        root.Add(new Label { Text = "شغّل برنامج Windows على الكمبيوتر، ثم انسخ عنوان الشبكة ومفتاح الربط الظاهرين في الصفحة الرئيسية إلى الحقلين أدناه. يجب أن يكون الجهازان على شبكة Wi-Fi نفسها.", FontSize = 12, TextColor = Colors.Gray });
        _syncUrl.TextChanged += (_, e) => Preferences.Set("sync_url", e.NewTextValue ?? "");
        _syncKey.TextChanged += (_, e) => Preferences.Set("sync_key", e.NewTextValue ?? "");
        root.Add(_syncUrl);
        root.Add(_syncKey);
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

    public void ApplyPair(string url, string key)
    {
        _syncUrl.Text = url;
        _syncKey.Text = key;
        Preferences.Set("sync_url", url);
        Preferences.Set("sync_key", key);
        _syncStatus.Text = "تم استلام بيانات الاقتران من رمز QR؛ جارٍ الاتصال بالكمبيوتر...";
        _ = SyncNow(true);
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

            using var moduleUpload = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/sync/modules");
            moduleUpload.Headers.Add("X-Sync-Key", key);
            moduleUpload.Content = JsonContent.Create(_engine.Export());
            using var moduleUploadResponse = await SyncHttp.SendAsync(moduleUpload);
            moduleUploadResponse.EnsureSuccessStatusCode();

            using var moduleDownload = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/sync/modules");
            moduleDownload.Headers.Add("X-Sync-Key", key);
            using var moduleResponse = await SyncHttp.SendAsync(moduleDownload);
            moduleResponse.EnsureSuccessStatusCode();
            var remoteModules = await moduleResponse.Content.ReadFromJsonAsync<AccountingModuleData>();
            if (remoteModules is null) throw new InvalidOperationException("لم تصل بيانات الحسابات والتقارير من الكمبيوتر.");
            var addedJournals = _engine.Merge(remoteModules);

            MainThread.BeginInvokeOnMainThread(RefreshAll);
            _syncStatus.Text = $"تمت المزامنة - {DateTime.Now:HH:mm:ss} - حركات الصناديق: {added} - قيود محاسبية: {addedJournals}";
            if (showMessage) await DisplayAlert("المزامنة", "تم تبادل البيانات بنجاح.", "حسناً");
        }
        catch (Exception ex)
        {
            _syncStatus.Text = "تعذر الاتصال؛ ستتم إعادة المحاولة تلقائياً عند توفر الشبكة.";
            if (showMessage) await DisplayAlert("تعذر المزامنة", ex.Message, "حسناً");
        }
        finally { _syncBusy = false; }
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
            if (_fromPicker.SelectedItem is not CashBox from || _toPicker.SelectedItem is not CashBox to || !decimal.TryParse(_transferAmount.Text, out var amount) || !decimal.TryParse(_transferRate.Text, out var rate))
                throw new InvalidOperationException("حدد الصندوقين وأدخل مبلغاً صحيحاً.");
            _store.Transfer(from.Id, to.Id, amount, _transferNote.Text ?? "", rate);
            _transferAmount.Text = ""; _transferNote.Text = "";
            RefreshAll();
            await DisplayAlert("تم", "تم تسجيل التحويل في الصندوقين.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private void RefreshAll()
    {
        var boxes = _store.GetCashBoxes();
        _boxPicker.ItemsSource = boxes;
        _boxPicker.ItemDisplayBinding = new Binding(nameof(CashBox.Name));
        _fromPicker.ItemsSource = boxes;
        _fromPicker.ItemDisplayBinding = new Binding(nameof(CashBox.Name));
        _toPicker.ItemsSource = boxes;
        _toPicker.ItemDisplayBinding = new Binding(nameof(CashBox.Name));
        _summary.Text = $"الصناديق: {boxes.Count}   |   الحركات: {_store.GetEntries().Count}";
        RefreshAdvanced();
        _boxList.Clear();
        foreach (var box in boxes)
            _boxList.Add(new Label { Text = $"{box.Name} ({box.Currency})  —  الرصيد: {_store.GetBalance(box.Id):N2}", FontSize = 15, Padding = 8, BackgroundColor = Color.FromArgb("#EEF3F8") });
        _ledgerList.Clear();
        foreach (var entry in _store.GetEntries().Take(30))
            _ledgerList.Add(new Label { Text = $"{entry.Date:yyyy-MM-dd HH:mm} | {entry.Type} | {entry.Description} | التصنيف: {entry.Category} | {entry.Amount:N2} {entry.Currency}", FontSize = 13, Padding = 7, BackgroundColor = Color.FromArgb("#F4F6F8") });
    }

    private void RefreshAdvanced()
    {
        var accounts = _engine.GetAccounts().Where(x => x.IsActive).ToList();
        _debitAccount.ItemsSource = accounts;
        _debitAccount.ItemDisplayBinding = new Binding(nameof(LedgerAccount.Name));
        _creditAccount.ItemsSource = accounts;
        _creditAccount.ItemDisplayBinding = new Binding(nameof(LedgerAccount.Name));
        var currencies = _engine.GetCurrencies().ToList();
        _journalCurrency.ItemsSource = currencies.Select(x => x.Code).ToList();
        _rateFrom.ItemsSource = currencies.Select(x => x.Code).ToList();
        _rateTo.ItemsSource = currencies.Select(x => x.Code).ToList();
        if (currencies.Count > 0 && _journalCurrency.SelectedIndex < 0) _journalCurrency.SelectedIndex = 0;
        if (currencies.Count > 0 && _rateFrom.SelectedIndex < 0) _rateFrom.SelectedIndex = 0;
        if (currencies.Count > 1 && _rateTo.SelectedIndex < 0) _rateTo.SelectedIndex = 1;
    }

    private async void AddMobileAccount()
    {
        try
        {
            _engine.AddAccount(_accountCode.Text ?? "", _accountName.Text ?? "", _accountType.SelectedItem?.ToString() ?? "Asset");
            _accountCode.Text = ""; _accountName.Text = "";
            RefreshAdvanced();
            await DisplayAlert("تم", "تمت إضافة الحساب.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private async void PostMobileJournal()
    {
        try
        {
            if (_debitAccount.SelectedItem is not LedgerAccount debit || _creditAccount.SelectedItem is not LedgerAccount credit ||
                debit.Id == credit.Id || !decimal.TryParse(_journalAmount.Text, out var amount) || amount <= 0 ||
                !decimal.TryParse(_journalRate.Text, out var rate) || rate <= 0 || _journalCurrency.SelectedItem is null)
                throw new InvalidOperationException("حدد حسابين مختلفين ومبلغاً وسعر صرف صحيحين.");
            _engine.PostJournal(_journalDescription.Text ?? "", DateTime.Today, new[]
            {
                new JournalLine { AccountId = debit.Id, Debit = amount, Currency = _journalCurrency.SelectedItem.ToString()!, ExchangeRate = rate },
                new JournalLine { AccountId = credit.Id, Credit = amount, Currency = _journalCurrency.SelectedItem.ToString()!, ExchangeRate = rate }
            });
            _journalDescription.Text = ""; _journalAmount.Text = "";
            await DisplayAlert("تم", "تم ترحيل القيد المزدوج المتوازن.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تعذر ترحيل القيد", ex.Message, "حسناً"); }
    }

    private async void AddMobileCurrency()
    {
        try
        {
            _engine.AddCurrency(_currencyCode.Text ?? "", _currencyName.Text ?? "");
            _currencyCode.Text = ""; _currencyName.Text = "";
            RefreshAdvanced();
            await DisplayAlert("تم", "تمت إضافة العملة.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private async void SaveMobileRate()
    {
        try
        {
            if (_rateFrom.SelectedItem is null || _rateTo.SelectedItem is null || !decimal.TryParse(_rateValue.Text, out var rate))
                throw new InvalidOperationException("حدد العملتين وأدخل سعر صرف صحيحاً.");
            _engine.SetExchangeRate(_rateFrom.SelectedItem.ToString()!, _rateTo.SelectedItem.ToString()!, rate, DateTime.Today);
            await DisplayAlert("تم", "تم حفظ سعر الصرف.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private async void AddMobileParty()
    {
        try
        {
            _engine.AddParty(_partyName.Text ?? "", _partyType.SelectedItem?.ToString() ?? "Customer", _partyPhone.Text ?? "");
            _partyName.Text = ""; _partyPhone.Text = "";
            await DisplayAlert("تم", "تمت إضافة العميل أو المورد.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تنبيه", ex.Message, "حسناً"); }
    }

    private async void ShowMobileTrialBalance()
    {
        var report = _engine.GetTrialBalance(DateTime.Today);
        await DisplayAlert("ميزان المراجعة", $"إجمالي المدين: {report.TotalDebit:N2}\nإجمالي الدائن: {report.TotalCredit:N2}\nالحالة: {(report.IsBalanced ? "متوازن" : "غير متوازن")}", "حسناً");
    }

    private async void ShowMobileProfitLoss()
    {
        var report = _engine.GetProfitLoss(new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today);
        await DisplayAlert("الأرباح والخسائر", $"الإيرادات: {report.Revenue:N2}\nالمصروفات: {report.Expenses:N2}\nصافي الربح: {report.NetProfit:N2}", "حسناً");
    }

    private async void ShowMobileBalanceSheet()
    {
        var report = _engine.GetBalanceSheet(DateTime.Today);
        await DisplayAlert("الميزانية العمومية", $"الأصول: {report.Assets:N2}\nالالتزامات: {report.Liabilities:N2}\nحقوق الملكية: {report.Equity:N2}\nالأرباح المحتجزة: {report.RetainedEarnings:N2}\nفرق الموازنة: {report.Difference:N2}", "حسناً");
    }

    private async Task ShareBackup()
    {
        try
        {
            var fileName = $"CreativeAccountant-Backup-{DateTime.Now:yyyyMMdd-HHmm}.json";
            var path = Path.Combine(FileSystem.CacheDirectory, fileName);
            var json = System.Text.Json.JsonSerializer.Serialize(new { CashData = _store.ExportData(), AccountingModules = _engine.Export() }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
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
