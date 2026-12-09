using CreativeAccountant.Core;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using QuestPDF.Drawing;
using MauiColor = Microsoft.Maui.Graphics.MauiColor;

namespace CreativeAccountant.Mobile;

internal static class MobileUi
{
    public static Label Heading(string text) => new() { Text = text, FontSize = 25, FontAttributes = FontAttributes.Bold, TextColor = MauiColor.FromArgb("#173F68"), Margin = new Thickness(0, 4, 0, 10) };
    public static Button Action(string text) => new() { Text = text, BackgroundColor = MauiColor.FromArgb("#1B5A85"), TextColor = Colors.White, CornerRadius = 10, HeightRequest = 48 };
    public static Entry Field(string hint, Keyboard? keyboard = null) => new() { Placeholder = hint, Keyboard = keyboard ?? Keyboard.Default, ClearButtonVisibility = ClearButtonVisibility.WhileEditing };
    public static VerticalStackLayout Layout() => new() { Padding = 18, Spacing = 12 };
}

public sealed class DashboardPage : ContentPage
{
    private readonly Label _summary = new() { FontSize = 17, LineBreakMode = LineBreakMode.WordWrap };
    public DashboardPage()
    {
        Title = "الرئيسية";
        var root = MobileUi.Layout();
        root.Add(MobileUi.Heading("المحاسب المبدع"));
        root.Add(new Label { Text = "نظام إدارة الحسابات والصناديق والسندات", FontSize = 15, TextColor = Colors.Gray });
        root.Add(_summary);
        AddNav("سند قبض أو صرف", "//main/Vouchers");
        AddNav("إدارة الصناديق", "//main/CashBoxes");
        AddNav("التقارير المالية", "//main/Reports");
        AddNav("دليل الحسابات", "//Accounts");
        AddNav("الإعدادات والمزامنة", "//Settings");
        Content = new ScrollView { Content = root };
        void AddNav(string title, string route)
        {
            var b = MobileUi.Action(title);
            b.Clicked += async (_, _) => await Shell.Current.GoToAsync(route);
            root.Add(b);
        }
    }
    protected override void OnAppearing()
    {
        base.OnAppearing();
        var boxes = MobileAppState.Store.GetCashBoxes();
        _summary.Text = $"عدد الصناديق: {boxes.Count}\nعدد السندات والحركات: {MobileAppState.Store.GetEntries().Count}\nعدد القيود المحاسبية: {MobileAppState.Engine.GetJournalEntries().Count}\nقاعدة البيانات: SQLite";
    }
}

public sealed class VouchersPage : ContentPage
{
    private readonly Picker _type = new() { Title = "نوع السند", ItemsSource = new[] { "قبض", "صرف" }, SelectedIndex = 0 };
    private readonly Picker _box = new() { Title = "الصندوق" };
    private readonly Entry _amount = MobileUi.Field("المبلغ", Keyboard.Numeric);
    private readonly Entry _description = MobileUi.Field("البيان");
    private readonly Entry _category = MobileUi.Field("التصنيف");
    private readonly ObservableCollection<string> _display = new();
    private readonly List<PendingMovement> _pending = new();
    private readonly Label _count = new() { Text = "السندات غير المحفوظة: 0" };

    public VouchersPage()
    {
        Title = "السندات";
        var root = MobileUi.Layout();
        root.Add(MobileUi.Heading("سندات القبض والصرف"));
        root.Add(new Label { Text = "أدخل عدة سندات تباعاً، ثم احفظها جميعاً دفعة واحدة.", TextColor = Colors.Gray });
        root.Add(_type); root.Add(_box); root.Add(_amount); root.Add(_description); root.Add(_category);
        var add = MobileUi.Action("إضافة إلى قائمة الحفظ");
        add.Clicked += AddPending;
        root.Add(add); root.Add(_count);
        root.Add(new CollectionView { ItemsSource = _display, HeightRequest = 230, EmptyView = "لم تضف سندات بعد." });
        var save = MobileUi.Action("حفظ جميع السندات في قاعدة البيانات");
        save.BackgroundColor = MauiColor.FromArgb("#197447");
        save.Clicked += SaveBatch;
        root.Add(save);
        var clear = new Button { Text = "مسح القائمة المؤقتة", TextColor = Colors.DarkRed };
        clear.Clicked += (_, _) => { _pending.Clear(); _display.Clear(); UpdateCount(); };
        root.Add(clear);
        Content = new ScrollView { Content = root };
    }
    protected override void OnAppearing()
    {
        base.OnAppearing();
        _box.ItemsSource = MobileAppState.Store.GetCashBoxes();
        _box.ItemDisplayBinding = new Binding(nameof(CashBox.Name));
        if (_box.ItemsSource is System.Collections.IList list && list.Count > 0 && _box.SelectedIndex < 0) _box.SelectedIndex = 0;
    }
    private async void AddPending(object? sender, EventArgs e)
    {
        if (_box.SelectedItem is not CashBox box || !decimal.TryParse(_amount.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var amount) || amount <= 0)
        { await DisplayAlert("بيانات غير مكتملة", "اختر الصندوق وأدخل مبلغاً صحيحاً أكبر من صفر.", "حسناً"); return; }
        var row = new PendingMovement(_type.SelectedItem?.ToString() ?? "قبض", box.Id, amount, _description.Text ?? "", _category.Text ?? "عام");
        _pending.Add(row);
        _display.Add($"{row.Type} | {box.Name} | {amount:N2} {box.Currency} | {row.Description}");
        _amount.Text = ""; _description.Text = ""; _category.Text = "";
        UpdateCount();
    }
    private async void SaveBatch(object? sender, EventArgs e)
    {
        if (_pending.Count == 0) { await DisplayAlert("تنبيه", "أضف سنداً واحداً على الأقل.", "حسناً"); return; }
        try
        {
            var accounts = MobileAppState.Engine.GetAccounts().ToDictionary(x => x.Code);
            if (!accounts.TryGetValue("1000", out var cashAccount) ||
                !accounts.TryGetValue("4000", out var revenueAccount) ||
                !accounts.TryGetValue("5000", out var expenseAccount))
                throw new InvalidOperationException("الحسابات الافتراضية 1000 و4000 و5000 غير موجودة في دليل الحسابات.");
            var boxes = MobileAppState.Store.GetCashBoxes().ToDictionary(x => x.Id);
            var baseCurrency = MobileAppState.Engine.Export().BaseCurrency;
            var rates = new Dictionary<string, decimal>();
            foreach (var row in _pending)
            {
                if (!boxes.TryGetValue(row.BoxId, out var box))
                    throw new InvalidOperationException("أحد الصناديق المحددة لم يعد موجوداً.");
                if (!MobileAppState.Engine.GetCurrencies().Any(x => x.Code == box.Currency))
                    throw new InvalidOperationException($"العملة {box.Currency} غير معرفة في دليل العملات.");
                rates[box.Currency] = box.Currency == baseCurrency ? 1m :
                    MobileAppState.Engine.GetExchangeRate(box.Currency, baseCurrency, DateTime.Today);
            }

            MobileAppState.Store.AddMovements(_pending);
            foreach (var row in _pending)
            {
                var box = boxes[row.BoxId];
                var rate = rates[box.Currency];
                var cashLine = new JournalLine { AccountId = cashAccount.Id, Currency = box.Currency, ExchangeRate = rate, Debit = row.Type == "قبض" ? row.Amount : 0m, Credit = row.Type == "صرف" ? row.Amount : 0m, Memo = box.Name };
                var counterpart = row.Type == "قبض" ? revenueAccount : expenseAccount;
                var counterpartLine = new JournalLine { AccountId = counterpart.Id, Currency = box.Currency, ExchangeRate = rate, Debit = row.Type == "صرف" ? row.Amount : 0m, Credit = row.Type == "قبض" ? row.Amount : 0m, Memo = row.Category };
                MobileAppState.Engine.PostJournal($"{row.Type} - {row.Description}", DateTime.Today, new[] { cashLine, counterpartLine });
            }
            var count = _pending.Count;
            _pending.Clear(); _display.Clear(); UpdateCount();
            await DisplayAlert("تم الحفظ", $"تم حفظ {count} سند/سندات وربطها بقيود محاسبية مزدوجة.", "حسناً");
        }
        catch (Exception ex) { await DisplayAlert("تعذر الحفظ", ex.Message, "حسناً"); }
    }
    private void UpdateCount() => _count.Text = $"السندات غير المحفوظة: {_pending.Count}";
}

public sealed class CashBoxesPage : ContentPage
{
    private readonly Entry _name = MobileUi.Field("اسم الصندوق");
    private readonly Entry _currency = MobileUi.Field("رمز العملة مثل YER أو USD");
    private readonly Entry _opening = MobileUi.Field("الرصيد الافتتاحي", Keyboard.Numeric);
    private readonly VerticalStackLayout _rows = new() { Spacing = 8 };
    public CashBoxesPage()
    {
        Title = "الصناديق";
        var root = MobileUi.Layout();
        root.Add(MobileUi.Heading("الصناديق والأرصدة"));
        root.Add(_name); root.Add(_currency); root.Add(_opening);
        var add = MobileUi.Action("إضافة صندوق");
        add.Clicked += AddBox; root.Add(add); root.Add(_rows);
        Content = new ScrollView { Content = root };
    }
    protected override void OnAppearing() { base.OnAppearing(); Refresh(); }
    private async void AddBox(object? sender, EventArgs e)
    {
        if (!decimal.TryParse(_opening.Text, out var opening)) opening = 0;
        try { MobileAppState.Store.AddCashBox(_name.Text ?? "", _currency.Text ?? "YER", opening); _name.Text = ""; _currency.Text = ""; _opening.Text = "0"; Refresh(); }
        catch (Exception ex) { await DisplayAlert("تعذر إضافة الصندوق", ex.Message, "حسناً"); }
    }
    private void Refresh()
    {
        _rows.Clear();
        foreach (var b in MobileAppState.Store.GetCashBoxes())
            _rows.Add(new Border { Padding = 12, Stroke = MauiColor.FromArgb("#D5DFE8"), Content = new VerticalStackLayout { Children = { new Label { Text = b.Name, FontAttributes = FontAttributes.Bold, FontSize = 17 }, new Label { Text = $"الرصيد: {MobileAppState.Store.GetBalance(b.Id):N2} {b.Currency}" } } } });
    }
}

public sealed class AccountsPage : ContentPage
{
    private readonly Entry _code = MobileUi.Field("رمز الحساب");
    private readonly Entry _name = MobileUi.Field("اسم الحساب");
    private readonly Picker _type = new() { Title = "نوع الحساب", ItemsSource = new[] { "Asset", "Liability", "Equity", "Revenue", "Expense" }, SelectedIndex = 0 };
    private readonly VerticalStackLayout _rows = new() { Spacing = 6 };
    public AccountsPage()
    {
        Title = "دليل الحسابات";
        var root = MobileUi.Layout(); root.Add(MobileUi.Heading("دليل الحسابات"));
        root.Add(_code); root.Add(_name); root.Add(_type);
        var add = MobileUi.Action("إضافة الحساب"); add.Clicked += AddAccount; root.Add(add); root.Add(_rows);
        Content = new ScrollView { Content = root };
    }
    protected override void OnAppearing() { base.OnAppearing(); Refresh(); }
    private async void AddAccount(object? sender, EventArgs e)
    {
        try { MobileAppState.Engine.AddAccount(_code.Text ?? "", _name.Text ?? "", _type.SelectedItem?.ToString() ?? "Asset"); _code.Text = ""; _name.Text = ""; Refresh(); }
        catch (Exception ex) { await DisplayAlert("تعذر إضافة الحساب", ex.Message, "حسناً"); }
    }
    private void Refresh()
    {
        _rows.Clear();
        foreach (var a in MobileAppState.Engine.GetAccounts().Where(x => x.IsActive).OrderBy(x => x.Code))
            _rows.Add(new Label { Text = $"{a.Code}  —  {a.Name}  ({a.Type})", Padding = 8, BackgroundColor = MauiColor.FromArgb("#F1F5F8") });
    }
}

public sealed class ReportsPage : ContentPage
{
    private readonly Label _output = new() { FontSize = 15, LineBreakMode = LineBreakMode.WordWrap };
    public ReportsPage()
    {
        Title = "التقارير";
        var root = MobileUi.Layout(); root.Add(MobileUi.Heading("مركز التقارير"));
        var trial = MobileUi.Action("عرض ميزان المراجعة"); trial.Clicked += (_, _) => ShowTrial(); root.Add(trial);
        var pl = MobileUi.Action("عرض الأرباح والخسائر"); pl.Clicked += (_, _) => ShowProfit(); root.Add(pl);
        var bs = MobileUi.Action("عرض الميزانية العمومية"); bs.Clicked += (_, _) => ShowBalance(); root.Add(bs);
        var csv = MobileUi.Action("تصدير سجل الحركات إلى Excel/CSV"); csv.Clicked += ExportCsv; root.Add(csv);
        var pdf = MobileUi.Action("حفظ التقرير الحالي PDF"); pdf.Clicked += ExportPdf; root.Add(pdf);
        root.Add(_output);
        Content = new ScrollView { Content = root };
    }
    private void ShowTrial()
    {
        var r = MobileAppState.Engine.GetTrialBalance(DateTime.Today);
        _output.Text = $"ميزان المراجعة حتى {r.AsOf:yyyy-MM-dd}\n" + string.Join("\n", r.Accounts.Select(a => $"{a.Code} {a.Name}: مدين {a.Debit:N2} / دائن {a.Credit:N2}")) + $"\nالإجمالي: {r.TotalDebit:N2} / {r.TotalCredit:N2}\nالحالة: {(r.IsBalanced ? "متوازن" : "غير متوازن")}";
    }
    private void ShowProfit()
    {
        var r = MobileAppState.Engine.GetProfitLoss(new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today);
        _output.Text = $"الأرباح والخسائر\nالإيرادات: {r.Revenue:N2}\nالمصروفات: {r.Expenses:N2}\nصافي الربح: {r.NetProfit:N2}";
    }
    private void ShowBalance()
    {
        var r = MobileAppState.Engine.GetBalanceSheet(DateTime.Today);
        _output.Text = $"الميزانية العمومية\nالأصول: {r.Assets:N2}\nالالتزامات: {r.Liabilities:N2}\nحقوق الملكية: {r.Equity:N2}\nالأرباح المحتجزة: {r.RetainedEarnings:N2}\nفرق الميزانية: {r.Difference:N2}";
    }
    private async void ExportPdf(object? sender, EventArgs e)
    {
        try
        {
            var text = string.IsNullOrWhiteSpace(_output.Text)
                ? "يرجى اختيار أحد التقارير أولاً من الأزرار أعلاه."
                : _output.Text;
            QuestPDF.Settings.License = LicenseType.Community;
            var fontFamily = "Arial";
            var fontCandidates = new[] { "/system/fonts/NotoNaskhArabic-Regular.ttf", "/system/fonts/NotoSansArabic-Regular.ttf", "/system/fonts/DroidSans.ttf" };
            var fontPath = fontCandidates.FirstOrDefault(File.Exists);
            if (fontPath is not null)
            {
                QuestPDF.Drawing.FontManager.RegisterFontWithCustomName("ArabicReport", File.OpenRead(fontPath));
                fontFamily = "ArabicReport";
            }
            var path = Path.Combine(FileSystem.CacheDirectory, $"CreativeAccountant-Report-{DateTime.Now:yyyyMMdd-HHmm}.pdf");
            Document.Create(document =>
            {
                document.Page(page =>
                {
                    page.Margin(32);
                    page.DefaultTextStyle(style => style.FontFamily(fontFamily).FontSize(12));
                    page.Content().Column(column =>
                    {
                        column.Spacing(12);
                        column.Item().AlignRight().Text("المحاسب المبدع").FontSize(20).Bold();
                        column.Item().AlignRight().Text("تقرير محاسبي").FontSize(16).Bold();
                        column.Item().AlignRight().Text($"تاريخ الإصدار: {DateTime.Now:yyyy-MM-dd HH:mm}");
                        column.Item().PaddingTop(12).AlignRight().Text(text);
                    });
                    page.Footer().AlignCenter().Text("المحاسب المبدع - تقرير صادر من التطبيق");
                });
            }).GeneratePdf(path);
            await Share.Default.RequestAsync(new ShareFileRequest { Title = "مشاركة التقرير PDF", File = new ShareFile(path, "application/pdf") });
        }
        catch (Exception ex) { await DisplayAlert("تعذر إنشاء PDF", ex.Message, "حسناً"); }
    }

    private async void ExportCsv(object? sender, EventArgs e)
    {
        try
        {
            var lines = new List<string> { "التاريخ,النوع,الصندوق,البيان,التصنيف,المبلغ,العملة" };
            var boxes = MobileAppState.Store.GetCashBoxes().ToDictionary(x => x.Id, x => x.Name);
            foreach (var x in MobileAppState.Store.GetEntries())
            {
                var values = new[] { x.Date.ToString("yyyy-MM-dd HH:mm:ss"), x.Type, boxes.GetValueOrDefault(x.BoxId, ""), x.Description, x.Category, x.Amount.ToString(CultureInfo.InvariantCulture), x.Currency };
                lines.Add(string.Join(",", values.Select(v => "\"" + v.Replace("\"", "\"\"") + "\"")));
            }
            var path = Path.Combine(FileSystem.CacheDirectory, $"Ledger-{DateTime.Now:yyyyMMdd-HHmm}.csv");
            await File.WriteAllTextAsync(path, string.Join(Environment.NewLine, lines), new UTF8Encoding(true));
            await Share.Default.RequestAsync(new ShareFileRequest { Title = "تصدير سجل الحركات", File = new ShareFile(path, "text/csv") });
        }
        catch (Exception ex) { await DisplayAlert("تعذر التصدير", ex.Message, "حسناً"); }
    }
}

public sealed class SettingsPage : ContentPage
{
    private readonly Entry _url = MobileUi.Field("عنوان الكمبيوتر: http://192.168.1.5:5088", Keyboard.Url);
    private readonly Entry _key = MobileUi.Field("مفتاح الربط");
    private readonly Label _status = new() { TextColor = Colors.Gray };
    public SettingsPage()
    {
        Title = "الإعدادات";
        var root = MobileUi.Layout(); root.Add(MobileUi.Heading("الإعدادات والمزامنة"));
        root.Add(new Label { Text = "اربط الهاتف ببرنامج Windows على شبكة Wi-Fi نفسها. المزامنة المحلية ليست خدمة سحابية.", TextColor = Colors.Gray });
        _url.Text = Preferences.Get("sync_url", ""); _key.Text = Preferences.Get("sync_key", "");
        _url.TextChanged += (_, e) => Preferences.Set("sync_url", e.NewTextValue ?? "");
        _key.TextChanged += (_, e) => Preferences.Set("sync_key", e.NewTextValue ?? "");
        root.Add(_url); root.Add(_key);
        var sync = MobileUi.Action("مزامنة الآن"); sync.Clicked += Sync; root.Add(sync); root.Add(_status);
        var backup = MobileUi.Action("إنشاء ومشاركة نسخة احتياطية"); backup.Clicked += Backup; root.Add(backup);
        Content = new ScrollView { Content = root };
    }
    private async void Sync(object? sender, EventArgs e)
    {
        try { _status.Text = await MobileAppState.SyncNowAsync(); }
        catch (Exception ex) { _status.Text = "فشلت المزامنة: " + ex.Message; }
    }
    private async void Backup(object? sender, EventArgs e)
    {
        try
        {
            var path = Path.Combine(FileSystem.CacheDirectory, $"CreativeAccountant-Backup-{DateTime.Now:yyyyMMdd-HHmm}.json");
            var json = System.Text.Json.JsonSerializer.Serialize(new { CashData = MobileAppState.Store.ExportData(), AccountingModules = MobileAppState.Engine.Export() }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(path, json, new UTF8Encoding(false));
            await Share.Default.RequestAsync(new ShareFileRequest { Title = "النسخة الاحتياطية", File = new ShareFile(path, "application/json") });
        }
        catch (Exception ex) { await DisplayAlert("تعذر النسخ الاحتياطي", ex.Message, "حسناً"); }
    }
}