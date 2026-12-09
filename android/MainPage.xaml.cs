using CreativeAccountant.Core;

namespace CreativeAccountant.Mobile;

public partial class MainPage : ContentPage
{
    private readonly AccountingStore _store;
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
        BuildInterface();
        RefreshAll();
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

        root.Add(SectionTitle("آخر الحركات"));
        root.Add(_ledgerList);

        var backupButton = new Button { Text = "إنشاء ومشاركة نسخة احتياطية" };
        backupButton.Clicked += async (_, _) => await ShareBackup();
        root.Add(backupButton);
        var csvButton = new Button { Text = "تصدير ومشاركة سجل الحركات CSV" };
        csvButton.Clicked += async (_, _) => await ShareCsv();
        root.Add(csvButton);
        root.Add(new Label { Text = "تُحفظ البيانات محلياً على هذا الجهاز. المزامنة التلقائية عبر Wi-Fi والسحابة لم تُفعّل بعد.", FontSize = 12, TextColor = Colors.Gray, HorizontalTextAlignment = TextAlignment.Center });

        Content = new ScrollView { Content = root };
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
}
