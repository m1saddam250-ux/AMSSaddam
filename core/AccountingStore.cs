using System.Text.Json;
using SQLite;

namespace CreativeAccountant.Core;

[Table("CashBoxes")]
public sealed class CashBox
{
    [PrimaryKey] public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Currency { get; set; } = "YER";
    public decimal OpeningBalance { get; set; }
}

[Table("LedgerEntries")]
public sealed class LedgerEntry
{
    [PrimaryKey] public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Date { get; set; } = DateTime.Now;
    public string Type { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "عام";
    public string Currency { get; set; } = "YER";
    public Guid BoxId { get; set; }
    public Guid? TargetBoxId { get; set; }
    public decimal Amount { get; set; }
}

public sealed class AccountingData
{
    public List<CashBox> CashBoxes { get; set; } = new();
    public List<LedgerEntry> Entries { get; set; } = new();
}

/// <summary>SQLite-backed cash and voucher store. Existing JSON files are migrated on first open.</summary>
public sealed class AccountingStore
{
    private readonly string _file;
    private readonly object _gate = new();
    private readonly SQLiteConnection _db;

    public AccountingStore(string filePath)
    {
        _file = filePath;
        var directory = Path.GetDirectoryName(_file);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        AccountingData? legacy = null;
        if (File.Exists(_file))
        {
            var header = new byte[16];
            using var stream = File.OpenRead(_file);
            var read = stream.Read(header, 0, header.Length);
            var isSqlite = read >= 15 && System.Text.Encoding.ASCII.GetString(header, 0, 15) == "SQLite format 3";
            if (!isSqlite)
            {
                try { legacy = JsonSerializer.Deserialize<AccountingData>(File.ReadAllText(_file)); }
                catch { throw new InvalidDataException("تعذر قراءة ملف البيانات القديم؛ احتفظ بنسخة منه قبل المتابعة."); }
                File.Move(_file, _file + ".legacy.json", true);
            }
        }
        _db = new SQLiteConnection(_file);
        _db.CreateTable<CashBox>();
        _db.CreateTable<LedgerEntry>();
        if (legacy is not null)
        {
            _db.RunInTransaction(() =>
            {
                foreach (var box in legacy.CashBoxes ?? new()) _db.InsertOrReplace(box);
                foreach (var entry in legacy.Entries ?? new()) _db.InsertOrReplace(entry);
            });
        }
        if (!_db.Table<CashBox>().Any())
            _db.Insert(new CashBox { Id = Guid.Parse("11111111-1111-4111-8111-111111111111"), Name = "الصندوق الرئيسي", Currency = "YER" });
    }

    public List<CashBox> GetCashBoxes()
    {
        lock (_gate) return _db.Table<CashBox>().ToList().Select(CloneBox).ToList();
    }
    public List<LedgerEntry> GetEntries()
    {
        lock (_gate) return _db.Table<LedgerEntry>().ToList().OrderByDescending(x => x.Date).Select(CloneEntry).ToList();
    }
    public AccountingData ExportData()
    {
        lock (_gate) return new AccountingData
        {
            CashBoxes = _db.Table<CashBox>().ToList().Select(CloneBox).ToList(),
            Entries = _db.Table<LedgerEntry>().ToList().Select(CloneEntry).ToList()
        };
    }
    public int MergeData(AccountingData incoming)
    {
        if (incoming is null) throw new ArgumentNullException(nameof(incoming));
        lock (_gate)
        {
            var boxIds = _db.Table<CashBox>().ToList().Select(x => x.Id).ToHashSet();
            var entryIds = _db.Table<LedgerEntry>().ToList().Select(x => x.Id).ToHashSet();
            var added = 0;
            _db.RunInTransaction(() =>
            {
                foreach (var box in incoming.CashBoxes ?? new())
                    if (box.Id != Guid.Empty && boxIds.Add(box.Id)) _db.Insert(CloneBox(box));
                foreach (var entry in incoming.Entries ?? new())
                    if (entry.Id != Guid.Empty && entryIds.Add(entry.Id) && boxIds.Contains(entry.BoxId))
                    { _db.Insert(CloneEntry(entry)); added++; }
            });
            return added;
        }
    }
    public void AddCashBox(string name, string currency, decimal opening)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("اسم الصندوق مطلوب");
        if (string.IsNullOrWhiteSpace(currency)) throw new ArgumentException("العملة مطلوبة");
        lock (_gate) _db.Insert(new CashBox { Name = name.Trim(), Currency = currency.Trim().ToUpperInvariant(), OpeningBalance = opening });
    }
    public void AddMovement(string type, Guid boxId, decimal amount, string description, string category = "عام")
        => AddMovements(new[] { new PendingMovement(type, boxId, amount, description, category) });

    public void AddMovements(IEnumerable<PendingMovement> movements)
    {
        var rows = movements?.ToList() ?? throw new ArgumentNullException(nameof(movements));
        if (rows.Count == 0) throw new ArgumentException("أضف حركة واحدة على الأقل.");
        lock (_gate)
        {
            var boxes = _db.Table<CashBox>().ToList().ToDictionary(x => x.Id);
            var prepared = new List<LedgerEntry>();
            foreach (var row in rows)
            {
                if (row.Type != "قبض" && row.Type != "صرف") throw new ArgumentException("نوع السند يجب أن يكون قبضاً أو صرفاً.");
                if (row.Amount <= 0) throw new ArgumentOutOfRangeException(nameof(movements), "المبلغ يجب أن يكون أكبر من صفر.");
                if (!boxes.TryGetValue(row.BoxId, out var box)) throw new InvalidOperationException("الصندوق غير موجود.");
                prepared.Add(new LedgerEntry { Type = row.Type, BoxId = row.BoxId, Amount = row.Amount, Description = (row.Description ?? "").Trim(), Category = string.IsNullOrWhiteSpace(row.Category) ? "عام" : row.Category.Trim(), Currency = box.Currency });
            }
            _db.RunInTransaction(() => { foreach (var entry in prepared) _db.Insert(entry); });
        }
    }
    public void Transfer(Guid fromId, Guid toId, decimal amount, string description, decimal exchangeRate = 1m)
    {
        if (fromId == toId) throw new ArgumentException("اختر صندوقين مختلفين");
        if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount), "المبلغ يجب أن يكون أكبر من صفر");
        lock (_gate)
        {
            var boxes = _db.Table<CashBox>().ToList();
            var from = boxes.FirstOrDefault(x => x.Id == fromId) ?? throw new InvalidOperationException("صندوق المصدر غير موجود");
            var to = boxes.FirstOrDefault(x => x.Id == toId) ?? throw new InvalidOperationException("صندوق الوجهة غير موجود");
            if (from.Currency == to.Currency && exchangeRate != 1m) throw new InvalidOperationException("سعر التحويل يجب أن يساوي 1 عند تطابق العملة.");
            if (from.Currency != to.Currency && exchangeRate <= 0) throw new InvalidOperationException("أدخل سعر صرف موجباً للتحويل بين عملتين.");
            var outgoing = new LedgerEntry { Type = "تحويل صادر", BoxId = fromId, TargetBoxId = toId, Amount = amount, Description = description.Trim(), Currency = from.Currency };
            var incoming = new LedgerEntry { Type = "تحويل وارد", BoxId = toId, TargetBoxId = fromId, Amount = amount * exchangeRate, Description = description.Trim(), Currency = to.Currency };
            _db.RunInTransaction(() => { _db.Insert(outgoing); _db.Insert(incoming); });
        }
    }
    public decimal GetBalance(Guid boxId)
    {
        lock (_gate)
        {
            var box = _db.Find<CashBox>(boxId) ?? throw new InvalidOperationException("الصندوق غير موجود.");
            return box.OpeningBalance + _db.Table<LedgerEntry>().ToList().Where(e => e.BoxId == boxId).Sum(e => e.Type == "قبض" || e.Type == "تحويل وارد" ? e.Amount : -e.Amount);
        }
    }
    private static CashBox CloneBox(CashBox x) => new() { Id = x.Id, Name = x.Name, Currency = x.Currency, OpeningBalance = x.OpeningBalance };
    private static LedgerEntry CloneEntry(LedgerEntry x) => new() { Id = x.Id, Date = x.Date, Type = x.Type, Description = x.Description, Category = x.Category, Currency = x.Currency, BoxId = x.BoxId, TargetBoxId = x.TargetBoxId, Amount = x.Amount };
}

public sealed record PendingMovement(string Type, Guid BoxId, decimal Amount, string Description, string Category = "عام");
