using System.Text.Json;

namespace CreativeAccountant.Core;

public sealed class CurrencyDefinition
{
    public string Code { get; set; } = "YER";
    public string Name { get; set; } = "ريال يمني";
    public int DecimalPlaces { get; set; } = 2;
    public bool IsBase { get; set; }
}
public sealed class ExchangeRate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FromCurrency { get; set; } = "USD";
    public string ToCurrency { get; set; } = "YER";
    public decimal Rate { get; set; }
    public DateTime EffectiveAt { get; set; } = DateTime.Today;
}
public sealed class LedgerAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "Asset"; // Asset, Liability, Equity, Revenue, Expense
    public Guid? ParentId { get; set; }
    public bool IsActive { get; set; } = true;
}
public sealed class JournalLine
{
    public Guid AccountId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public string Currency { get; set; } = "YER";
    public decimal ExchangeRate { get; set; } = 1m;
    public decimal BaseDebit => Debit * ExchangeRate;
    public decimal BaseCredit => Credit * ExchangeRate;
    public string Memo { get; set; } = "";
}
public sealed class JournalEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Number { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public string Description { get; set; } = "";
    public string Status { get; set; } = "Posted";
    public List<JournalLine> Lines { get; set; } = new();
}
public sealed class BusinessParty
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Type { get; set; } = "Customer";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public string Notes { get; set; } = "";
}
public sealed class AccountingModuleData
{
    public string BaseCurrency { get; set; } = "YER";
    public List<CurrencyDefinition> Currencies { get; set; } = new();
    public List<ExchangeRate> ExchangeRates { get; set; } = new();
    public List<LedgerAccount> Accounts { get; set; } = new();
    public List<JournalEntry> JournalEntries { get; set; } = new();
    public List<BusinessParty> Parties { get; set; } = new();
}
public sealed record AccountBalance(Guid AccountId, string Code, string Name, string Type, decimal Debit, decimal Credit, decimal Balance);
public sealed record ProfitLossReport(DateTime From, DateTime To, decimal Revenue, decimal Expenses, decimal NetProfit);
public sealed record BalanceSheetReport(DateTime AsOf, decimal Assets, decimal Liabilities, decimal Equity, decimal RetainedEarnings, decimal Difference);
public sealed record TrialBalanceReport(DateTime AsOf, IReadOnlyList<AccountBalance> Accounts, decimal TotalDebit, decimal TotalCredit, bool IsBalanced);

/// <summary>
/// Double-entry accounting module. It is deliberately separate from the legacy cash journal
/// until existing data has been migrated and reconciled.
/// </summary>
public sealed class AccountingEngine
{
    private readonly string _path;
    private readonly object _gate = new();
    private AccountingModuleData _data;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public AccountingEngine(string path)
    {
        _path = path;
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        _data = File.Exists(path) ? JsonSerializer.Deserialize<AccountingModuleData>(File.ReadAllText(path)) ?? new() : new();
        _data.Currencies ??= new(); _data.ExchangeRates ??= new(); _data.Accounts ??= new();
        _data.JournalEntries ??= new(); _data.Parties ??= new();
        SeedDefaults();
    }

    public AccountingModuleData Export()
    {
        lock (_gate) return JsonSerializer.Deserialize<AccountingModuleData>(JsonSerializer.Serialize(_data))!;
    }
    public IReadOnlyList<CurrencyDefinition> GetCurrencies() { lock (_gate) return _data.Currencies.ToList(); }
    public IReadOnlyList<LedgerAccount> GetAccounts() { lock (_gate) return _data.Accounts.ToList(); }
    public IReadOnlyList<JournalEntry> GetJournalEntries() { lock (_gate) return _data.JournalEntries.OrderByDescending(x => x.Date).ToList(); }
    public IReadOnlyList<BusinessParty> GetParties() { lock (_gate) return _data.Parties.ToList(); }

    public void AddCurrency(string code, string name, int decimalPlaces = 2, bool isBase = false)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (code.Length is < 3 or > 8 || string.IsNullOrWhiteSpace(name)) throw new ArgumentException("بيانات العملة غير صحيحة.");
        if (decimalPlaces is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(decimalPlaces));
        lock (_gate)
        {
            if (_data.Currencies.Any(x => x.Code == code)) throw new InvalidOperationException("رمز العملة مسجل مسبقاً.");
            if (isBase && _data.Currencies.Any(x => x.IsBase)) throw new InvalidOperationException("حدد عملة أساسية واحدة فقط.");
            _data.Currencies.Add(new() { Code = code, Name = name.Trim(), DecimalPlaces = decimalPlaces, IsBase = isBase });
            if (isBase) _data.BaseCurrency = code;
            Save();
        }
    }
    public void SetExchangeRate(string from, string to, decimal rate, DateTime effectiveAt)
    {
        from = from.Trim().ToUpperInvariant(); to = to.Trim().ToUpperInvariant();
        if (from == to || rate <= 0) throw new ArgumentException("سعر الصرف يجب أن يكون موجباً وبين عملتين مختلفتين.");
        lock (_gate)
        {
            EnsureCurrency(from); EnsureCurrency(to);
            _data.ExchangeRates.Add(new() { FromCurrency = from, ToCurrency = to, Rate = rate, EffectiveAt = effectiveAt.Date });
            Save();
        }
    }
    public decimal GetExchangeRate(string from, string to, DateTime date)
    {
        if (from == to) return 1m;
        lock (_gate)
        {
            var direct = _data.ExchangeRates.Where(x => x.FromCurrency == from && x.ToCurrency == to && x.EffectiveAt <= date.Date).OrderByDescending(x => x.EffectiveAt).FirstOrDefault();
            if (direct != null) return direct.Rate;
            var inverse = _data.ExchangeRates.Where(x => x.FromCurrency == to && x.ToCurrency == from && x.EffectiveAt <= date.Date).OrderByDescending(x => x.EffectiveAt).FirstOrDefault();
            if (inverse != null) return 1m / inverse.Rate;
            throw new InvalidOperationException($"لا يوجد سعر صرف معتمد {from}/{to} في التاريخ المحدد.");
        }
    }
    public LedgerAccount AddAccount(string code, string name, string type, Guid? parentId = null)
    {
        var allowed = new[] { "Asset", "Liability", "Equity", "Revenue", "Expense" };
        if (!allowed.Contains(type)) throw new ArgumentException("نوع الحساب غير صحيح.");
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) throw new ArgumentException("رمز واسم الحساب مطلوبان.");
        lock (_gate)
        {
            if (_data.Accounts.Any(x => x.Code == code.Trim())) throw new InvalidOperationException("رمز الحساب مستخدم.");
            if (parentId.HasValue && !_data.Accounts.Any(x => x.Id == parentId.Value)) throw new InvalidOperationException("الحساب الأب غير موجود.");
            var account = new LedgerAccount { Code = code.Trim(), Name = name.Trim(), Type = type, ParentId = parentId };
            _data.Accounts.Add(account); Save(); return account;
        }
    }
    public BusinessParty AddParty(string name, string type, string phone = "", string address = "")
    {
        if (string.IsNullOrWhiteSpace(name) || (type != "Customer" && type != "Supplier")) throw new ArgumentException("بيانات العميل أو المورد غير صحيحة.");
        lock (_gate) { var p = new BusinessParty { Name = name.Trim(), Type = type, Phone = phone.Trim(), Address = address.Trim() }; _data.Parties.Add(p); Save(); return p; }
    }
    public JournalEntry PostJournal(string description, DateTime date, IEnumerable<JournalLine> lines)
    {
        var rows = lines?.ToList() ?? throw new ArgumentNullException(nameof(lines));
        if (rows.Count < 2) throw new InvalidOperationException("القيد يجب أن يحتوي على طرفين على الأقل.");
        if (rows.Any(x => x.Debit < 0 || x.Credit < 0 || (x.Debit > 0 && x.Credit > 0) || (x.Debit == 0 && x.Credit == 0) || x.ExchangeRate <= 0))
            throw new InvalidOperationException("كل سطر يجب أن يكون مديناً أو دائناً فقط وبقيمة موجبة وسعر صرف صحيح.");
        lock (_gate)
        {
            foreach (var row in rows) { if (!_data.Accounts.Any(a => a.Id == row.AccountId && a.IsActive)) throw new InvalidOperationException("يوجد حساب غير موجود أو غير نشط."); EnsureCurrency(row.Currency); }
            var debit = rows.Sum(x => x.BaseDebit); var credit = rows.Sum(x => x.BaseCredit);
            if (Math.Round(debit - credit, 4) != 0) throw new InvalidOperationException($"القيد غير متوازن: المدين {debit:N4} والدائن {credit:N4} بالعملة الأساسية.");
            var entry = new JournalEntry { Number = $"JV-{date:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}", Date = date, Description = description.Trim(), Lines = rows };
            _data.JournalEntries.Add(entry); Save(); return entry;
        }
    }
    public int Merge(AccountingModuleData incoming)
    {
        if (incoming is null) throw new ArgumentNullException(nameof(incoming));
        lock (_gate)
        {
            var changed = false;
            foreach (var currency in incoming.Currencies ?? new())
                if (!_data.Currencies.Any(x => x.Code == currency.Code))
                { _data.Currencies.Add(currency); changed = true; }
            foreach (var account in incoming.Accounts ?? new())
                if (!_data.Accounts.Any(x => x.Id == account.Id) && !_data.Accounts.Any(x => x.Code == account.Code))
                { _data.Accounts.Add(account); changed = true; }
            foreach (var rate in incoming.ExchangeRates ?? new())
                if (!_data.ExchangeRates.Any(x => x.Id == rate.Id) && _data.Currencies.Any(x => x.Code == rate.FromCurrency) && _data.Currencies.Any(x => x.Code == rate.ToCurrency))
                { _data.ExchangeRates.Add(rate); changed = true; }
            foreach (var party in incoming.Parties ?? new())
                if (!_data.Parties.Any(x => x.Id == party.Id))
                { _data.Parties.Add(party); changed = true; }
            var added = 0;
            foreach (var entry in incoming.JournalEntries ?? new())
            {
                if (_data.JournalEntries.Any(x => x.Id == entry.Id) || entry.Lines is null || entry.Lines.Count < 2) continue;
                if (entry.Lines.Any(line => !_data.Accounts.Any(a => a.Id == line.AccountId) || !_data.Currencies.Any(c => c.Code == line.Currency))) continue;
                var debit = entry.Lines.Sum(x => x.BaseDebit);
                var credit = entry.Lines.Sum(x => x.BaseCredit);
                if (Math.Round(debit - credit, 4) != 0) continue;
                _data.JournalEntries.Add(entry); added++; changed = true;
            }
            if (changed) Save();
            return added;
        }
    }

    public TrialBalanceReport GetTrialBalance(DateTime asOf)
    {
        lock (_gate)
        {
            var result = _data.Accounts.Where(a => a.IsActive).Select(a =>
            {
                var lines = _data.JournalEntries.Where(j => j.Status == "Posted" && j.Date.Date <= asOf.Date).SelectMany(j => j.Lines).Where(l => l.AccountId == a.Id).ToList();
                var grossDebit = lines.Sum(x => x.BaseDebit);
                var grossCredit = lines.Sum(x => x.BaseCredit);
                var net = grossDebit - grossCredit;
                var debitBalance = Math.Max(net, 0m);
                var creditBalance = Math.Max(-net, 0m);
                return new AccountBalance(a.Id, a.Code, a.Name, a.Type, debitBalance, creditBalance, net);
            }).ToList();
            return new(asOf.Date, result, result.Sum(x => x.Debit), result.Sum(x => x.Credit), Math.Round(result.Sum(x => x.Debit) - result.Sum(x => x.Credit), 4) == 0);
        }
    }
    public ProfitLossReport GetProfitLoss(DateTime from, DateTime to)
    {
        if (from.Date > to.Date) throw new ArgumentException("تاريخ البداية يجب أن يسبق تاريخ النهاية.");
        lock (_gate)
        {
            var rows = _data.JournalEntries.Where(j => j.Status == "Posted" && j.Date.Date >= from.Date && j.Date.Date <= to.Date).SelectMany(j => j.Lines).Join(_data.Accounts, l => l.AccountId, a => a.Id, (l, a) => new { l, a }).ToList();
            var revenue = rows.Where(x => x.a.Type == "Revenue").Sum(x => x.l.BaseCredit - x.l.BaseDebit);
            var expenses = rows.Where(x => x.a.Type == "Expense").Sum(x => x.l.BaseDebit - x.l.BaseCredit);
            return new(from.Date, to.Date, revenue, expenses, revenue - expenses);
        }
    }
    public BalanceSheetReport GetBalanceSheet(DateTime asOf)
    {
        lock (_gate)
        {
            var posted = _data.JournalEntries.Where(j => j.Status == "Posted" && j.Date.Date <= asOf.Date).SelectMany(j => j.Lines)
                .Join(_data.Accounts, l => l.AccountId, a => a.Id, (l, a) => new { l, a }).ToList();
            decimal Net(string type) => posted.Where(x => x.a.Type == type).Sum(x => type == "Asset" || type == "Expense" ? x.l.BaseDebit - x.l.BaseCredit : x.l.BaseCredit - x.l.BaseDebit);
            var assets = Net("Asset");
            var liabilities = Net("Liability");
            var equity = Net("Equity");
            var revenue = Net("Revenue");
            var expenses = Net("Expense");
            var retained = revenue - expenses;
            return new(asOf.Date, assets, liabilities, equity, retained, assets - liabilities - equity - retained);
        }
    }

    private void EnsureCurrency(string code)
    {
        if (!_data.Currencies.Any(x => x.Code == code)) throw new InvalidOperationException($"العملة {code} غير معرفة في النظام.");
    }
    private void SeedDefaults()
    {
        if (_data.Currencies.Count == 0)
        {
            _data.Currencies.AddRange(new[] { new CurrencyDefinition { Code="YER", Name="ريال يمني", IsBase=true }, new CurrencyDefinition { Code="USD", Name="دولار أمريكي" }, new CurrencyDefinition { Code="SAR", Name="ريال سعودي" } });
            _data.BaseCurrency = "YER";
        }
        if (_data.Accounts.Count == 0)
        {
            var defaults = new[] {
                ("1000","الصندوق والبنوك","Asset"), ("1100","العملاء","Asset"), ("2000","الموردون","Liability"),
                ("3000","رأس المال","Equity"), ("4000","الإيرادات","Revenue"), ("5000","المصروفات","Expense")
            };
            foreach (var x in defaults) _data.Accounts.Add(new LedgerAccount { Code=x.Item1, Name=x.Item2, Type=x.Item3 });
        }
        Save();
    }
    private void Save()
    {
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_data, JsonOptions));
        File.Move(temp, _path, true);
    }
}
