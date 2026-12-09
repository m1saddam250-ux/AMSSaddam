using System.Text.Json;

namespace CreativeAccountant.Core;

public sealed class CashBox
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Currency { get; set; } = "YER";
    public decimal OpeningBalance { get; set; }
}

public sealed class LedgerEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Date { get; set; } = DateTime.Now;
    public string Type { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "عام";
    public string Currency { get; set; } = "YER";
    public Guid BoxId { get; set; }
    public Guid? TargetBoxId { get; set; }
    public decimal Amount { get; set; }
}

public sealed partial class AccountingData
{
    public List<CashBox> CashBoxes { get; set; } = new();
    public List<LedgerEntry> Entries { get; set; } = new();
}

public sealed partial class AccountingStore
{
    private readonly string _file;
    private readonly object _gate = new();
    private AccountingData _data;

    public AccountingStore(string filePath)
    {
        _file = filePath;
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        _data = File.Exists(_file)
            ? JsonSerializer.Deserialize<AccountingData>(File.ReadAllText(_file)) ?? new()
            : new();
        if (_data.CashBoxes.Count == 0)
        {
            _data.CashBoxes.Add(new CashBox { Id = Guid.Parse("11111111-1111-4111-8111-111111111111"), Name = "الصندوق الرئيسي", Currency = "YER" });
            Save();
        }
        if (_data.Accounts.Count == 0)
        {
            _data.Accounts.AddRange(new[]
            {
                new LedgerAccount { Code="1000", Name="الصندوق والنقدية", Type="Asset" },
                new LedgerAccount { Code="3000", Name="رأس المال", Type="Equity" },
                new LedgerAccount { Code="4000", Name="الإيرادات", Type="Income" },
                new LedgerAccount { Code="5000", Name="المصروفات", Type="Expense" }
            });
            Save();
        }
    }

    public List<CashBox> GetCashBoxes() { lock (_gate) return _data.CashBoxes.Select(x => new CashBox { Id=x.Id, Name=x.Name, Currency=x.Currency, OpeningBalance=x.OpeningBalance }).ToList(); }
    public List<LedgerEntry> GetEntries() { lock (_gate) return _data.Entries.OrderByDescending(x => x.Date).Select(CloneEntry).ToList(); }

    public AccountingData ExportData()
    {
        lock (_gate)
            return new AccountingData
            {
                CashBoxes = _data.CashBoxes.Select(x => new CashBox { Id=x.Id, Name=x.Name, Currency=x.Currency, OpeningBalance=x.OpeningBalance }).ToList(),
                Entries = _data.Entries.Select(CloneEntry).ToList(),
                Accounts = _data.Accounts.Select(x => x.Clone()).ToList(),
                JournalEntries = _data.JournalEntries.Select(x => x.Clone()).ToList(),
                Currencies = _data.Currencies.Select(x => x.Clone()).ToList(),
                ExchangeRates = _data.ExchangeRates.Select(x => x.Clone()).ToList()
            };
    }

    // Merge is append-only: stable GUIDs prevent duplicate records on repeated sync.
    public int MergeData(AccountingData incoming)
    {
        if (incoming is null) throw new ArgumentNullException(nameof(incoming));
        lock (_gate)
        {
            var boxIds = _data.CashBoxes.Select(x => x.Id).ToHashSet();
            var addedBoxes = 0;
            foreach (var box in incoming.CashBoxes ?? new())
                if (box.Id != Guid.Empty && boxIds.Add(box.Id))
                {
                    _data.CashBoxes.Add(new CashBox { Id=box.Id, Name=box.Name, Currency=box.Currency, OpeningBalance=box.OpeningBalance });
                    addedBoxes++;
                }

            var entryIds = _data.Entries.Select(x => x.Id).ToHashSet();
            var added = 0;
            foreach (var entry in incoming.Entries ?? new())
            {
                if (entry.Id == Guid.Empty || !entryIds.Add(entry.Id)) continue;
                if (!_data.CashBoxes.Any(x => x.Id == entry.BoxId)) continue;
                _data.Entries.Add(CloneEntry(entry));
                added++;
            }
            var accountIds = _data.Accounts.Select(x=>x.Id).ToHashSet();
            foreach (var account in incoming.Accounts ?? new())
                if (account.Id != Guid.Empty && accountIds.Add(account.Id) && !_data.Accounts.Any(x=>x.Code==account.Code))
                    _data.Accounts.Add(account.Clone());

            var journalIds = _data.JournalEntries.Select(x=>x.Id).ToHashSet();
            foreach (var journal in incoming.JournalEntries ?? new())
                if (journal.Id != Guid.Empty && journalIds.Add(journal.Id) && journal.Lines.All(line=>_data.Accounts.Any(a=>a.Id==line.AccountId)))
                    _data.JournalEntries.Add(journal.Clone());

            foreach (var currency in incoming.Currencies ?? new())
                if (!_data.Currencies.Any(x=>x.Code==currency.Code)) _data.Currencies.Add(currency.Clone());

            var rateIds = _data.ExchangeRates.Select(x=>x.Id).ToHashSet();
            foreach (var rate in incoming.ExchangeRates ?? new())
                if (rate.Id != Guid.Empty && rateIds.Add(rate.Id)) _data.ExchangeRates.Add(rate.Clone());

            if (added > 0 || addedBoxes > 0 || incoming.Accounts?.Count > 0 || incoming.JournalEntries?.Count > 0 || incoming.Currencies?.Count > 0 || incoming.ExchangeRates?.Count > 0) Save();
            return added;
        }
    }

    private static LedgerEntry CloneEntry(LedgerEntry x) => new()
    {
        Id=x.Id, Date=x.Date, Type=x.Type, Description=x.Description, Category=x.Category,
        Currency=x.Currency, BoxId=x.BoxId, TargetBoxId=x.TargetBoxId, Amount=x.Amount
    };

    public void AddCashBox(string name, string currency, decimal opening)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("اسم الصندوق مطلوب");
        if (string.IsNullOrWhiteSpace(currency)) throw new ArgumentException("العملة مطلوبة");
        lock (_gate) { _data.CashBoxes.Add(new CashBox { Name=name.Trim(), Currency=currency.Trim().ToUpperInvariant(), OpeningBalance=opening }); Save(); }
    }

    public void AddMovement(string type, Guid boxId, decimal amount, string description, string category = "عام")
    {
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "المبلغ يجب أن يكون أكبر من صفر");
        if (type != "قبض" && type != "صرف") throw new ArgumentException("نوع الحركة غير صحيح");
        lock (_gate)
        {
            var box = _data.CashBoxes.FirstOrDefault(x => x.Id == boxId) ?? throw new InvalidOperationException("الصندوق غير موجود");
            _data.Entries.Add(new LedgerEntry { Type=type, BoxId=boxId, Amount=amount, Description=description.Trim(), Category=string.IsNullOrWhiteSpace(category) ? "عام" : category.Trim(), Currency=box.Currency });
            Save();
        }
    }

    public void Transfer(Guid fromId, Guid toId, decimal amount, string description)
    {
        if (fromId == toId) throw new ArgumentException("اختر صندوقين مختلفين");
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "المبلغ يجب أن يكون أكبر من صفر");
        lock (_gate)
        {
            var from = _data.CashBoxes.FirstOrDefault(x=>x.Id==fromId) ?? throw new InvalidOperationException("صندوق المصدر غير موجود");
            var to = _data.CashBoxes.FirstOrDefault(x=>x.Id==toId) ?? throw new InvalidOperationException("صندوق الوجهة غير موجود");
            if (from.Currency != to.Currency) throw new InvalidOperationException("التحويل بين عملتين مختلفتين يحتاج تحديد سعر صرف");
            _data.Entries.Add(new LedgerEntry { Type="تحويل صادر", BoxId=fromId, TargetBoxId=toId, Amount=amount, Description=description.Trim(), Currency=from.Currency });
            _data.Entries.Add(new LedgerEntry { Type="تحويل وارد", BoxId=toId, TargetBoxId=fromId, Amount=amount, Description=description.Trim(), Currency=to.Currency });
            Save();
        }
    }

    public decimal GetBalance(Guid boxId)
    {
        lock (_gate)
        {
            var box = _data.CashBoxes.First(x=>x.Id==boxId);
            var total = box.OpeningBalance;
            foreach (var e in _data.Entries.Where(x=>x.BoxId==boxId))
                total += e.Type == "قبض" || e.Type == "تحويل وارد" ? e.Amount : -e.Amount;
            return total;
        }
    }

    private void Save()
    {
        var json = JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true });
        var temp = _file + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, _file, true);
    }
}