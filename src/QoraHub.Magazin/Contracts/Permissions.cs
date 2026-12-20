namespace QoraHub.Contracts;

/// <summary>
/// Store-level permissions. Source of truth: docs/DOMAIN_RULES.md §2.
/// Code checks permissions only — never role names. The owner role has every permission.
/// </summary>
public static class Permissions
{
    /// <summary>Sell at the till (cash, card, mixed).</summary>
    public const string SalesSell = "sales.sell";
    /// <summary>Discount on a line or on the whole receipt.</summary>
    public const string SalesDiscount = "sales.discount";
    /// <summary>Return goods of a sale (refund).</summary>
    public const string SalesReturn = "sales.return";

    /// <summary>Customers (masters, car services) and their debts.</summary>
    public const string CustomersView = "customers.view";
    public const string CustomersEdit = "customers.edit";
    /// <summary>Sell on credit (в долг) and take a debt payment.</summary>
    public const string DebtsManage = "debts.manage";

    public const string ShiftsOperate = "shifts.operate";

    public const string FinanceView = "finance.view";
    public const string FinanceAdjust = "finance.adjust";
    public const string ExpensesCreate = "expenses.create";

    /// <summary>Products: create, edit, prices.</summary>
    public const string ProductsManage = "products.manage";
    /// <summary>See purchase prices and profit (owner only by default).</summary>
    public const string ProductsCosts = "products.costs";
    /// <summary>Goods arrive from a supplier.</summary>
    public const string StockReceive = "stock.receive";
    /// <summary>Write goods off and correct the stock by hand; stock counts.</summary>
    public const string StockWriteOff = "stock.writeoff";

    public const string StaffView = "staff.view";
    public const string StaffManage = "staff.manage";

    public const string ReportsView = "reports.view";
    public const string SettingsManage = "settings.manage";
    public const string AuditView = "audit.view";

    public static readonly IReadOnlyList<string> All =
    [
        SalesSell, SalesDiscount, SalesReturn,
        CustomersView, CustomersEdit, DebtsManage,
        ShiftsOperate,
        FinanceView, FinanceAdjust, ExpensesCreate,
        ProductsManage, ProductsCosts, StockReceive, StockWriteOff,
        StaffView, StaffManage,
        ReportsView, SettingsManage, AuditView,
    ];

    public static bool IsKnown(string permission) => All.Contains(permission);

    /// <summary>Default "Manager" template: everything except staff/settings/finance.adjust and purchase prices.</summary>
    public static readonly IReadOnlyList<string> ManagerTemplate =
        All.Where(p => p is not (StaffManage or SettingsManage or FinanceAdjust or ProductsCosts)).ToArray();

    /// <summary>Default "Seller" template (продавец).</summary>
    public static readonly IReadOnlyList<string> SellerTemplate =
    [
        SalesSell,
        CustomersView, CustomersEdit, DebtsManage,
        ShiftsOperate,
        ExpensesCreate,
    ];
}
