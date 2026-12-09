using System.Text.Json;
using System.Text.Json.Serialization;

namespace CreativeAccountant.Core;

// Double-entry accounting foundation. Every posted voucher must balance in base currency.
public enum AccountClass { Asset, Liability, Equity, Revenue, Expense }
public enum JournalSide { Debit, Credit }

public sealed class BusinessAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string BaseCurrency { get; set; } = "YER";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ChartAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BusinessId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public AccountClass Class { get; set; }
    public Guid? ParentId { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CurrencyDefinition
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int DecimalPlaces { get; set; } = 2;
}

public sealed class ExchangeRate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BusinessId { get; set; }
    public string CurrencyCode { get; set; } = "";
    public DateTime EffectiveAt { get; set; } = DateTime.UtcNow;
    // One unit of foreign currency equals this many units of the business base currency.
    public decimal RateToBase { get; set; }
}

public sealed class JournalLine
{
    public Guid AccountId { get; set; }
    public JournalSide Side { get; set; }
    public decimal Amount { get; set; }
    public string CurrencyCode { get; set; } = "YER";
    public decimal RateToBase { get; set; } = 1m;
    public decimal BaseAmount => decimal.Round(Amount * RateToBase, 4, MidpointRounding.AwayFromZero);
    public string Memo { get; set; } = "";
}

public sealed class JournalVoucher
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BusinessId { get; set; }
    public string Number { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Today;
    public string Description { get; set; } = "";
    public bool IsPosted { get; set; }
    public DateTime? PostedAt { get; set; }
    public List<JournalLine> Lines { get; set; } = new();
}

public sealed class AccountingLedgerData
{
    public List<BusinessAccount> Businesses { get; set; } = new();
    public List<ChartAccount> Accounts { get; set; } = new();
    public List<CurrencyDefinition> Currencies { get; set; } = new();
    public List<ExchangeRate> ExchangeRates { get; set; } = new();
    public List<JournalVoucher> Vouchers { get; set; } = new();
}

public sealed record AccountBalance(Guid AccountId, string Code, string Name, AccountClass Class, decimal Debit, decimal Credit, decimal Balance);
public sealed record TrialBalanceReport(IReadOnlyList<AccountBalance> Accounts, decimal TotalDebit, decimal TotalCredit, bool IsBalanced);
public sealed record ProfitLossReport(decimal Revenue, decimal Expenses, decimal NetProfit);
public sealed record BalanceSheetReport(decimal Assets, decimal Liabilities, decimal Equity, decimal CurrentEarnings, decimal Difference);

public sealed class AccountingLedgerStore
{
    private readonly string _file;
    private readonly object _gate = new();
    private readonly JsonSerializerOptions _json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };
    private AccountingLedgerData _data;

    public AccountingLedgerStore(string filePath)
    {
        _file = filePath;
        var directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        _data = File.Exists(filePath)
            ? JsonSerializer.Deserialize<AccountingLedgerData>(File.ReadAllText(filePath), _json) ?? new()
            : new();
        _data.Businesses ??= new();
        _data.Accounts ??= new();
        _data.Currencies ??= new();
        _data.ExchangeRates ??= new();
        _data.Vouchers ??= new();
        SeedCurrencies();
    }

    public AccountingLedgerData ExportData()
    {
        lock (_gate)
            return JsonSerializer.Deserialize<AccountingLedgerData>(JsonSerializer.Serialize(_data, _json), _json) ?? new();
    }

    public int MergeData(AccountingLedgerData incoming)
    {
        if (incoming is null) throw new ArgumentNullException(nameof(incoming));
        lock (_gate)
        {
            var changed = false;
            var businessIds = _data.Businesses.Select(x => x.Id).ToHashSet();
            foreach (var item in incoming.Businesses ?? new())
                if (item.Id != Guid.Empty && businessIds.Add(item.Id))
                {
                    _data.Businesses.Add(item);
                    changed = true;
                }

            foreach (var item in incoming.Currencies ?? new())
                if (!_data.Currencies.Any(x => x.Code.Equals(item.Code, StringComparison.OrdinalIgnoreCase)))
                {
                    _data.Currencies.Add(item);
                    changed = true;
                }

            var accountIds = _data.Accounts.Select(x => x.Id).ToHashSet();
            foreach (var item in incoming.Accounts ?? new())
                if (item.Id != Guid.Empty && accountIds.Add(item.Id) && _data.Businesses.Any(b => b.Id == item.BusinessId))
                {
                    _data.Accounts.Add(item);
                    changed = true;
                }

            var rateIds = _data.ExchangeRates.Select(x => x.Id).ToHashSet();
            foreach (var item in incoming.ExchangeRates ?? new())
                if (item.Id != Guid.Empty && rateIds.Add(item.Id) && _data.Businesses.Any(b => b.Id == item.BusinessId))
                {
                    _data.ExchangeRates.Add(item);
                    changed = true;
                }

            var voucherIds = _data.Vouchers.Select(x => x.Id).ToHashSet();
            foreach (var item in incoming.Vouchers ?? new())
                if (item.Id != Guid.Empty && voucherIds.Add(item.Id) &&
                    _data.Businesses.Any(b => b.Id == item.BusinessId) &&
                    item.Lines.All(line => _data.Accounts.Any(a => a.Id == line.AccountId && a.BusinessId == item.BusinessId)))
                {
                    var debit = item.Lines.Where(x => x.Side == JournalSide.Debit).Sum(x => x.BaseAmount);
                    var credit = item.Lines.Where(x => x.Side == JournalSide.Credit).Sum(x => x.BaseAmount);
                    if (item.IsPosted && Math.Abs(debit - credit) > 0.0001m) continue;
                    _data.Vouchers.Add(item);
                    changed = true;
                }

            if (changed) Save();
            return _data.Vouchers.Count;
        }
    }

    public IReadOnlyList<BusinessAccount> GetBusinesses() { lock (_gate) return _data.Businesses.ToList(); }
    public IReadOnlyList<ChartAccount> GetAccounts(Guid businessId) { lock (_gate) return _data.Accounts.Where(a => a.BusinessId == businessId && a.IsActive).OrderBy(a => a.Code).ToList(); }
    public IReadOnlyList<JournalVoucher> GetVouchers(Guid businessId) { lock (_gate) return _data.Vouchers.Where(v => v.BusinessId == businessId).OrderByDescending(v => v.Date).ToList(); }
    public IReadOnlyList<CurrencyDefinition> GetCurrencies() { lock (_gate) return _data.Currencies.OrderBy(c => c.Code).ToList(); }

    public BusinessAccount CreateBusiness(string name, string baseCurrency)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("اسم المنشأة مطلوب.");
        lock (_gate)
        {
            var currency = RequireCurrency(baseCurrency);
            var business = new BusinessAccount { Name = name.Trim(), BaseCurrency = currency.Code };
            _data.Businesses.Add(business);
            SeedChart(business.Id);
            Save();
            return business;
        }
    }

    public ChartAccount AddAccount(Guid businessId, string code, string name, AccountClass accountClass, Guid? parentId = null)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) throw new ArgumentException("رمز الحساب واسم الحساب مطلوبان.");
        lock (_gate)
        {
            RequireBusiness(businessId);
            if (_data.Accounts.Any(a => a.BusinessId == businessId && a.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("رمز الحساب مستخدم مسبقاً في هذه المنشأة.");
            if (parentId.HasValue && !_data.Accounts.Any(a => a.Id == parentId && a.BusinessId == businessId))
                throw new InvalidOperationException("الحساب الأب غير موجود في المنشأة.");
            var account = new ChartAccount { BusinessId = businessId, Code = code.Trim(), Name = name.Trim(), Class = accountClass, ParentId = parentId };
            _data.Accounts.Add(account);
            Save();
            return account;
        }
    }

    public ExchangeRate SetExchangeRate(Guid businessId, string currencyCode, decimal rateToBase, DateTime? effectiveAt = null)
    {
        if (rateToBase <= 0) throw new ArgumentOutOfRangeException(nameof(rateToBase), "سعر الصرف يجب أن يكون أكبر من صفر.");
        lock (_gate)
        {
            var business = RequireBusiness(businessId);
            var currency = RequireCurrency(currencyCode);
            if (currency.Code == business.BaseCurrency) rateToBase = 1m;
            var rate = new ExchangeRate { BusinessId = businessId, CurrencyCode = currency.Code, RateToBase = rateToBase, EffectiveAt = effectiveAt ?? DateTime.UtcNow };
            _data.ExchangeRates.Add(rate);
            Save();
            return rate;
        }
    }

    public JournalVoucher PostVoucher(Guid businessId, string number, DateTime date, string description, IEnumerable<JournalLine> lines)
    {
        var items = lines?.ToList() ?? throw new ArgumentNullException(nameof(lines));
        if (items.Count < 2) throw new InvalidOperationException("القيد يجب أن يحتوي على سطرين على الأقل.");
        lock (_gate)
        {
            var business = RequireBusiness(businessId);
            foreach (var line in items)
            {
                if (line.Amount <= 0) throw new InvalidOperationException("مبالغ القيد يجب أن تكون موجبة.");
                if (!_data.Accounts.Any(a => a.Id == line.AccountId && a.BusinessId == businessId && a.IsActive))
                    throw new InvalidOperationException("يوجد حساب غير صالح في القيد.");
                RequireCurrency(line.CurrencyCode);
                if (line.RateToBase <= 0) throw new InvalidOperationException("سعر التحويل غير صالح.");
                if (line.CurrencyCode == business.BaseCurrency && line.RateToBase != 1m)
                    throw new InvalidOperationException("سعر العملة الأساسية يجب أن يساوي 1.");
            }
            var debit = items.Where(x => x.Side == JournalSide.Debit).Sum(x => x.BaseAmount);
            var credit = items.Where(x => x.Side == JournalSide.Credit).Sum(x => x.BaseAmount);
            if (debit <= 0 || Math.Abs(debit - credit) > 0.0001m)
                throw new InvalidOperationException($"القيد غير متوازن. المدين: {debit:N4}، الدائن: {credit:N4}.");
            if (_data.Vouchers.Any(v => v.BusinessId == businessId && v.Number == number))
                throw new InvalidOperationException("رقم القيد مستخدم مسبقاً.");
            var voucher = new JournalVoucher { BusinessId = businessId, Number = string.IsNullOrWhiteSpace(number) ? NextNumber(businessId) : number.Trim(), Date = date, Description = description?.Trim() ?? "", Lines = items, IsPosted = true, PostedAt = DateTime.UtcNow };
            _data.Vouchers.Add(voucher);
            Save();
            return voucher;
        }
    }

    public TrialBalanceReport GetTrialBalance(Guid businessId, DateTime? through = null)
    {
        lock (_gate)
        {
            RequireBusiness(businessId);
            var posted = _data.Vouchers.Where(v => v.BusinessId == businessId && v.IsPosted && (!through.HasValue || v.Date.Date <= through.Value.Date)).ToList();
            var rows = new List<AccountBalance>();
            foreach (var account in _data.Accounts.Where(a => a.BusinessId == businessId && a.IsActive).OrderBy(a => a.Code))
            {
                var lines = posted.SelectMany(v => v.Lines).Where(l => l.AccountId == account.Id);
                var debit = lines.Where(l => l.Side == JournalSide.Debit).Sum(l => l.BaseAmount);
                var credit = lines.Where(l => l.Side == JournalSide.Credit).Sum(l => l.BaseAmount);
                if (debit != 0 || credit != 0)
                {
                    var normalDebit = account.Class is AccountClass.Asset or AccountClass.Expense;
                    var balance = normalDebit ? debit - credit : credit - debit;
                    rows.Add(new AccountBalance(account.Id, account.Code, account.Name, account.Class, debit, credit, balance));
                }
            }
            var totalDebit = rows.Sum(r => r.Debit);
            var totalCredit = rows.Sum(r => r.Credit);
            return new TrialBalanceReport(rows, totalDebit, totalCredit, Math.Abs(totalDebit - totalCredit) <= 0.0001m);
        }
    }

    public ProfitLossReport GetProfitLoss(Guid businessId, DateTime from, DateTime to)
    {
        if (to.Date < from.Date) throw new ArgumentException("نطاق التاريخ غير صحيح.");
        lock (_gate)
        {
            RequireBusiness(businessId);
            var lines = _data.Vouchers.Where(v => v.BusinessId == businessId && v.IsPosted && v.Date.Date >= from.Date && v.Date.Date <= to.Date).SelectMany(v => v.Lines).ToList();
            decimal Balance(AccountClass cls) => _data.Accounts.Where(a => a.BusinessId == businessId && a.Class == cls).Sum(a =>
            {
                var accountLines = lines.Where(l => l.AccountId == a.Id);
                return cls == AccountClass.Revenue
                    ? accountLines.Where(l => l.Side == JournalSide.Credit).Sum(l => l.BaseAmount) - accountLines.Where(l => l.Side == JournalSide.Debit).Sum(l => l.BaseAmount)
                    : accountLines.Where(l => l.Side == JournalSide.Debit).Sum(l => l.BaseAmount) - accountLines.Where(l => l.Side == JournalSide.Credit).Sum(l => l.BaseAmount);
            });
            var revenue = Balance(AccountClass.Revenue);
            var expenses = Balance(AccountClass.Expense);
            return new ProfitLossReport(revenue, expenses, revenue - expenses);
        }
    }

    public BalanceSheetReport GetBalanceSheet(Guid businessId, DateTime? asOf = null)
    {
        var through = asOf?.Date ?? DateTime.Today;
        var trial = GetTrialBalance(businessId, through);
        var assets = trial.Accounts.Where(x => x.Class == AccountClass.Asset).Sum(x => x.Balance);
        var liabilities = trial.Accounts.Where(x => x.Class == AccountClass.Liability).Sum(x => x.Balance);
        var equity = trial.Accounts.Where(x => x.Class == AccountClass.Equity).Sum(x => x.Balance);
        var earnings = GetProfitLoss(businessId, DateTime.MinValue, through).NetProfit;
        return new BalanceSheetReport(assets, liabilities, equity, earnings, assets - liabilities - equity - earnings);
    }

    public IReadOnlyList<ExchangeRate> GetExchangeRates(Guid businessId, string currencyCode)
    {
        lock (_gate) return _data.ExchangeRates.Where(r => r.BusinessId == businessId && r.CurrencyCode == currencyCode).OrderByDescending(r => r.EffectiveAt).ToList();
    }

    private void SeedCurrencies()
    {
        var defaults = new[] {
            new CurrencyDefinition { Code = "YER", Name = "ريال يمني", DecimalPlaces = 2 },
            new CurrencyDefinition { Code = "USD", Name = "دولار أمريكي", DecimalPlaces = 2 },
            new CurrencyDefinition { Code = "SAR", Name = "ريال سعودي", DecimalPlaces = 2 },
            new CurrencyDefinition { Code = "EUR", Name = "يورو", DecimalPlaces = 2 },
            new CurrencyDefinition { Code = "AED", Name = "درهم إماراتي", DecimalPlaces = 2 }
        };
        foreach (var currency in defaults)
            if (!_data.Currencies.Any(c => c.Code == currency.Code)) _data.Currencies.Add(currency);
        Save();
    }

    private void SeedChart(Guid businessId)
    {
        var defaults = new (string Code, string Name, AccountClass Class)[] {
            ("1000", "الأصول", AccountClass.Asset), ("1100", "الصندوق والبنوك", AccountClass.Asset),
            ("2000", "الالتزامات", AccountClass.Liability), ("3000", "حقوق الملكية", AccountClass.Equity),
            ("4000", "الإيرادات", AccountClass.Revenue), ("5000", "المصروفات", AccountClass.Expense)
        };
        foreach (var item in defaults)
            _data.Accounts.Add(new ChartAccount { BusinessId = businessId, Code = item.Code, Name = item.Name, Class = item.Class });
    }

    private BusinessAccount RequireBusiness(Guid id) => _data.Businesses.FirstOrDefault(b => b.Id == id) ?? throw new InvalidOperationException("المنشأة أو الحساب غير موجود.");
    private CurrencyDefinition RequireCurrency(string code) => _data.Currencies.FirstOrDefault(c => c.Code.Equals(code?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidOperationException("العملة غير معرفة.");
    private string NextNumber(Guid businessId) => "JV-" + (_data.Vouchers.Count(v => v.BusinessId == businessId) + 1).ToString("D6");
    private void Save() => File.WriteAllText(_file, JsonSerializer.Serialize(_data, _json));
}
