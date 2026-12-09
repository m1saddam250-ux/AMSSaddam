using CreativeAccountant.Core;

var folder = Path.Combine(Path.GetTempPath(), "CreativeAccountant-Smoke-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(folder);
try
{
    var path = Path.Combine(folder, "ledger.json");
    var store = new AccountingLedgerStore(path);
    var business = store.CreateBusiness("اختبار المنشأة", "YER");
    var accounts = store.GetAccounts(business.Id);
    var cash = accounts.Single(a => a.Code == "1100");
    var equity = accounts.Single(a => a.Code == "3000");
    var revenue = store.AddAccount(business.Id, "4100", "إيرادات المبيعات", AccountClass.Revenue);
    var expense = store.AddAccount(business.Id, "5100", "مصروفات تشغيل", AccountClass.Expense);

    store.PostVoucher(business.Id, "OPEN-1", DateTime.Today, "رأس المال الافتتاحي", new[]
    {
        new JournalLine { AccountId = cash.Id, Side = JournalSide.Debit, Amount = 1000m, CurrencyCode = "YER", RateToBase = 1m },
        new JournalLine { AccountId = equity.Id, Side = JournalSide.Credit, Amount = 1000m, CurrencyCode = "YER", RateToBase = 1m }
    });
    store.PostVoucher(business.Id, "SALE-1", DateTime.Today, "مبيعات بالدولار", new[]
    {
        new JournalLine { AccountId = cash.Id, Side = JournalSide.Debit, Amount = 1m, CurrencyCode = "USD", RateToBase = 250m },
        new JournalLine { AccountId = revenue.Id, Side = JournalSide.Credit, Amount = 250m, CurrencyCode = "YER", RateToBase = 1m }
    });
    store.PostVoucher(business.Id, "EXP-1", DateTime.Today, "مصروف", new[]
    {
        new JournalLine { AccountId = expense.Id, Side = JournalSide.Debit, Amount = 50m, CurrencyCode = "YER", RateToBase = 1m },
        new JournalLine { AccountId = cash.Id, Side = JournalSide.Credit, Amount = 50m, CurrencyCode = "YER", RateToBase = 1m }
    });

    var trial = store.GetTrialBalance(business.Id);
    if (!trial.IsBalanced || trial.TotalDebit != trial.TotalCredit) throw new Exception("Trial balance must balance.");
    var pnl = store.GetProfitLoss(business.Id, DateTime.Today.AddDays(-1), DateTime.Today.AddDays(1));
    if (pnl.Revenue != 250m || pnl.Expenses != 50m || pnl.NetProfit != 200m) throw new Exception("Profit and loss calculation is incorrect.");
    var balanceSheet = store.GetBalanceSheet(business.Id, DateTime.Today);
    if (balanceSheet.Assets != 1200m || balanceSheet.Equity != 1000m ||
        balanceSheet.CurrentEarnings != 200m || balanceSheet.Difference != 0m)
        throw new Exception("Balance sheet calculation is incorrect.");

    var rejected = false;
    try
    {
        store.PostVoucher(business.Id, "BAD-1", DateTime.Today, "قيد غير متوازن", new[]
        {
            new JournalLine { AccountId = cash.Id, Side = JournalSide.Debit, Amount = 5m, CurrencyCode = "YER", RateToBase = 1m },
            new JournalLine { AccountId = equity.Id, Side = JournalSide.Credit, Amount = 4m, CurrencyCode = "YER", RateToBase = 1m }
        });
    }
    catch (InvalidOperationException) { rejected = true; }
    if (!rejected) throw new Exception("Unbalanced voucher was not rejected.");

    var reopened = new AccountingLedgerStore(path);
    if (reopened.GetTrialBalance(business.Id).Accounts.Count == 0) throw new Exception("Persistence check failed.");

    var receiverPath = Path.Combine(folder, "receiver.json");
    var receiver = new AccountingLedgerStore(receiverPath);
    receiver.MergeData(reopened.ExportData());
    receiver.MergeData(reopened.ExportData());
    if (receiver.GetBusinesses().Count != 1 || receiver.GetVouchers(business.Id).Count != 3)
        throw new Exception("Ledger sync merge or duplicate protection failed.");
    if (!receiver.GetTrialBalance(business.Id).IsBalanced) throw new Exception("Synced trial balance must remain balanced.");

    Console.WriteLine("PASS: multi-business accounts, foreign currency, balanced posting, trial balance, P&L, balance sheet, unbalanced-voucher rejection, persistence and idempotent ledger sync.");
}
finally
{
    Directory.Delete(folder, true);
}
