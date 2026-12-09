namespace CreativeAccountant.Core;

public sealed class LedgerAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    // Asset, Liability, Equity, Income, Expense
    public string Type { get; set; } = "Asset";
    public bool IsActive { get; set; } = true;
    public LedgerAccount Clone() => new() { Id=Id, Code=Code, Name=Name, Type=Type, IsActive=IsActive };
}

public sealed class JournalLine
{
    public Guid AccountId { get; set; }
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public string Memo { get; set; } = "";
    public JournalLine Clone() => new() { AccountId=AccountId, Debit=Debit, Credit=Credit, Memo=Memo };
}

public sealed class JournalEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Number { get; set; } = "";
    public DateTime Date { get; set; } = DateTime.Now;
    public string Description { get; set; } = "";
    public string Currency { get; set; } = "YER";
    public decimal ExchangeRate { get; set; } = 1m;
    public bool IsPosted { get; set; }
    public List<JournalLine> Lines { get; set; } = new();
    public JournalEntry Clone() => new() { Id=Id, Number=Number, Date=Date, Description=Description, Currency=Currency, ExchangeRate=ExchangeRate, IsPosted=IsPosted, Lines=Lines.Select(x=>x.Clone()).ToList() };
}

public sealed class CurrencyDefinition
{
    public string Code { get; set; } = "YER";
    public string Name { get; set; } = "ريال يمني";
    public int DecimalPlaces { get; set; } = 2;
    public CurrencyDefinition Clone() => new() { Code=Code, Name=Name, DecimalPlaces=DecimalPlaces };
}

public sealed class ExchangeRate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FromCurrency { get; set; } = "USD";
    public string ToCurrency { get; set; } = "YER";
    public decimal Rate { get; set; }
    public DateTime EffectiveDate { get; set; } = DateTime.Today;
    public ExchangeRate Clone() => new() { Id=Id, FromCurrency=FromCurrency, ToCurrency=ToCurrency, Rate=Rate, EffectiveDate=EffectiveDate };
}

public sealed class AccountBalanceRow
{
    public string Code { get; set; } = "";
    public string Account { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal Balance { get; set; }
}

public sealed partial class AccountingData
{
    public List<LedgerAccount> Accounts { get; set; } = new();
    public List<JournalEntry> JournalEntries { get; set; } = new();
    public List<CurrencyDefinition> Currencies { get; set; } = new()
    {
        new() { Code="YER", Name="ريال يمني", DecimalPlaces=2 },
        new() { Code="USD", Name="دولار أمريكي", DecimalPlaces=2 },
        new() { Code="SAR", Name="ريال سعودي", DecimalPlaces=2 }
    };
    public List<ExchangeRate> ExchangeRates { get; set; } = new();
}

public sealed partial class AccountingStore
{
    public List<LedgerAccount> GetAccounts()
    {
        lock (_gate) return _data.Accounts.OrderBy(x=>x.Code).Select(x=>x.Clone()).ToList();
    }

    public void AddAccount(string code, string name, string type)
    {
        string[] allowed = { "Asset", "Liability", "Equity", "Income", "Expense" };
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name)) throw new ArgumentException("رمز الحساب واسمه مطلوبان.");
        if (!allowed.Contains(type)) throw new ArgumentException("نوع الحساب غير صحيح.");
        lock (_gate)
        {
            if (_data.Accounts.Any(x=>x.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("رمز الحساب مستخدم مسبقاً.");
            _data.Accounts.Add(new LedgerAccount { Code=code.Trim(), Name=name.Trim(), Type=type });
            Save();
        }
    }

    public List<CurrencyDefinition> GetCurrencies()
    {
        lock (_gate) return _data.Currencies.Select(x=>x.Clone()).ToList();
    }

    public void AddCurrency(string code, string name, int decimalPlaces=2)
    {
        code=(code??"").Trim().ToUpperInvariant();
        if (code.Length is < 3 or > 8 || string.IsNullOrWhiteSpace(name)) throw new ArgumentException("أدخل رمز عملة صحيحاً واسمها.");
        if (decimalPlaces is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(decimalPlaces));
        lock (_gate)
        {
            if (_data.Currencies.Any(x=>x.Code==code)) throw new InvalidOperationException("العملة موجودة مسبقاً.");
            _data.Currencies.Add(new CurrencyDefinition { Code=code, Name=name.Trim(), DecimalPlaces=decimalPlaces });
            Save();
        }
    }

    public void SetExchangeRate(string from, string to, decimal rate, DateTime? date=null)
    {
        from=(from??"").Trim().ToUpperInvariant(); to=(to??"").Trim().ToUpperInvariant();
        if (from==to || rate<=0) throw new ArgumentException("حدد عملتين مختلفتين وسعر صرف أكبر من صفر.");
        lock (_gate)
        {
            if (!_data.Currencies.Any(x=>x.Code==from) || !_data.Currencies.Any(x=>x.Code==to)) throw new InvalidOperationException("يجب تعريف العملتين أولاً.");
            var effective=(date??DateTime.Today).Date;
            var existing=_data.ExchangeRates.FirstOrDefault(x=>x.FromCurrency==from && x.ToCurrency==to && x.EffectiveDate.Date==effective);
            if (existing is null) _data.ExchangeRates.Add(new ExchangeRate { FromCurrency=from, ToCurrency=to, Rate=rate, EffectiveDate=effective });
            else existing.Rate=rate;
            Save();
        }
    }

    public decimal ConvertAmount(decimal amount, string from, string to, DateTime? date=null)
    {
        if (amount<0) throw new ArgumentOutOfRangeException(nameof(amount));
        from=from.Trim().ToUpperInvariant(); to=to.Trim().ToUpperInvariant();
        if (from==to) return amount;
        lock (_gate)
        {
            var day=(date??DateTime.Today).Date;
            var direct=_data.ExchangeRates.Where(x=>x.FromCurrency==from && x.ToCurrency==to && x.EffectiveDate.Date<=day).OrderByDescending(x=>x.EffectiveDate).FirstOrDefault();
            if (direct is not null) return amount*direct.Rate;
            var inverse=_data.ExchangeRates.Where(x=>x.FromCurrency==to && x.ToCurrency==from && x.EffectiveDate.Date<=day).OrderByDescending(x=>x.EffectiveDate).FirstOrDefault();
            if (inverse is not null) return amount/inverse.Rate;
            throw new InvalidOperationException($"لا يوجد سعر صرف معرف من {from} إلى {to} في التاريخ المحدد.");
        }
    }

    public JournalEntry PostJournal(string description, IEnumerable<JournalLine> lines, string currency="YER", decimal exchangeRate=1m, DateTime? date=null)
    {
        var items=lines?.Select(x=>x.Clone()).ToList() ?? new();
        if (items.Count<2) throw new InvalidOperationException("القيد يجب أن يحتوي على سطرين على الأقل.");
        if (items.Any(x=>x.Debit<0 || x.Credit<0 || (x.Debit>0 && x.Credit>0) || (x.Debit==0 && x.Credit==0))) throw new InvalidOperationException("كل سطر يجب أن يكون مديناً أو دائناً فقط وبقيمة موجبة.");
        if (items.Sum(x=>x.Debit)!=items.Sum(x=>x.Credit)) throw new InvalidOperationException("القيد غير متوازن: إجمالي المدين يجب أن يساوي إجمالي الدائن.");
        if (exchangeRate<=0) throw new ArgumentOutOfRangeException(nameof(exchangeRate));
        lock (_gate)
        {
            var ids=_data.Accounts.Where(x=>x.IsActive).Select(x=>x.Id).ToHashSet();
            if (items.Any(x=>!ids.Contains(x.AccountId))) throw new InvalidOperationException("يوجد حساب غير موجود أو غير نشط.");
            var entry=new JournalEntry { Number=$"JV-{DateTime.Now:yyyyMMdd}-{_data.JournalEntries.Count+1:0000}", Description=(description??"").Trim(), Currency=currency.Trim().ToUpperInvariant(), ExchangeRate=exchangeRate, Date=date??DateTime.Now, Lines=items, IsPosted=true };
            _data.JournalEntries.Add(entry);
            Save();
            return entry.Clone();
        }
    }

    public List<AccountBalanceRow> GetTrialBalance(DateTime? from=null, DateTime? to=null)
    {
        lock (_gate)
        {
            return _data.Accounts.OrderBy(x=>x.Code).Select(a =>
            {
                var lines=_data.JournalEntries.Where(j=>j.IsPosted && (!from.HasValue || j.Date.Date>=from.Value.Date) && (!to.HasValue || j.Date.Date<=to.Value.Date)).SelectMany(j=>j.Lines.Where(l=>l.AccountId==a.Id)).ToList();
                var debit=lines.Sum(x=>x.Debit); var credit=lines.Sum(x=>x.Credit);
                return new AccountBalanceRow { Code=a.Code, Account=a.Name, Type=a.Type, Debit=debit, Credit=credit, Balance=debit-credit };
            }).ToList();
        }
    }

    public (decimal Income, decimal Expenses, decimal NetProfit) GetProfitAndLoss(DateTime from, DateTime to)
    {
        var rows=GetTrialBalance(from,to);
        var income=rows.Where(x=>x.Type=="Income").Sum(x=>-x.Balance);
        var expenses=rows.Where(x=>x.Type=="Expense").Sum(x=>x.Balance);
        return (income, expenses, income-expenses);
    }

    public (decimal Assets, decimal Liabilities, decimal Equity, decimal Difference) GetBalanceSheet(DateTime? asOf=null)
    {
        var rows=GetTrialBalance(null,asOf);
        var assets=rows.Where(x=>x.Type=="Asset").Sum(x=>x.Balance);
        var liabilities=rows.Where(x=>x.Type=="Liability").Sum(x=>-x.Balance);
        var equity=rows.Where(x=>x.Type=="Equity").Sum(x=>-x.Balance);
        return (assets, liabilities, equity, assets-liabilities-equity);
    }

    public List<JournalEntry> GetJournalEntries(DateTime? from=null, DateTime? to=null)
    {
        lock (_gate) return _data.JournalEntries.Where(x=>(!from.HasValue || x.Date.Date>=from.Value.Date) && (!to.HasValue || x.Date.Date<=to.Value.Date)).OrderByDescending(x=>x.Date).Select(x=>x.Clone()).ToList();
    }
}
