using System;
using System.Collections.Generic;

namespace TindaTrack
{
    /// <summary>One row of dbo.Users. Role is always Admin or Staff.</summary>
    internal sealed class User
    {
        public int UserID { get; set; }
        public string Username { get; set; }
        public string PasswordHash { get; set; }
        public string Role { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }

        public bool IsAdmin
        {
            get { return UserRoles.IsAdmin(Role); }
        }

        public string RoleLabel
        {
            get { return IsAdmin ? UserRoles.Admin : UserRoles.Staff; }
        }

        public string StatusLabel
        {
            get { return IsActive ? "Active" : "Inactive"; }
        }

        public override string ToString()
        {
            return Username ?? string.Empty;
        }
    }

    /// <summary>One row of dbo.Products, as used by the products page and POS.</summary>
    internal sealed class Product
    {
        public int ProductID { get; set; }
        public string ProductName { get; set; }
        public string Category { get; set; }
        public decimal CostPrice { get; set; }
        public decimal SellingPrice { get; set; }
        public int CurrentStock { get; set; }
        public int ReorderLevel { get; set; }
        public string Unit { get; set; }
        public bool IsActive { get; set; }

        public bool IsLowStock
        {
            get { return CurrentStock <= ReorderLevel; }
        }

        public string StockLabel
        {
            get { return CurrentStock + " left"; }
        }

        public override string ToString()
        {
            return ProductName ?? string.Empty;
        }
    }

    /// <summary>
    /// A customer registry entry plus their current utang balance and the dates
    /// of their last credit sale and payment.
    /// </summary>
    internal sealed class Customer
    {
        public const decimal DefaultCreditLimit = 500m;

        public Customer()
        {
            CreditLimit = DefaultCreditLimit;
        }

        public int CustomerID { get; set; }
        public string Name { get; set; }
        public string Phone { get; set; }
        public string Address { get; set; }
        public string Notes { get; set; }
        public bool IsActive { get; set; }
        public decimal CreditLimit { get; set; }
        public decimal Outstanding { get; set; }
        public DateTime? LastPurchase { get; set; }
        public DateTime? LastPayment { get; set; }

        public bool HasBalance
        {
            get { return Outstanding > 0m; }
        }

        public decimal AvailableCredit
        {
            get { return CreditLimit - Outstanding; }
        }

        /// <summary>
        /// Share of the credit limit currently used. Values above 1 mean the
        /// customer is over their limit. A zero limit counts as fully used.
        /// </summary>
        public decimal CreditUsage
        {
            get
            {
                if (CreditLimit <= 0m)
                {
                    return Outstanding > 0m ? 1m : 0m;
                }

                return Outstanding / CreditLimit;
            }
        }

        public bool IsAtOrOverLimit
        {
            get { return Outstanding >= CreditLimit; }
        }

        public string StatusLabel
        {
            get { return HasBalance ? "Has balance" : "Paid up"; }
        }

        public override string ToString()
        {
            return Name ?? string.Empty;
        }
    }

    /// <summary>One row of dbo.CreditLedger.</summary>
    internal sealed class CreditLedgerEntry
    {
        public long LedgerID { get; set; }
        public int CustomerID { get; set; }
        public DateTime EntryDate { get; set; }
        public string EntryType { get; set; }
        public string Reference { get; set; }
        public int? SaleID { get; set; }
        public decimal Amount { get; set; }
        public string Note { get; set; }
        public string PerformedBy { get; set; }
        public string ApprovedBy { get; set; }
        public decimal RunningBalance { get; set; }

        public bool IsPayment
        {
            get { return string.Equals(EntryType, "Payment", StringComparison.OrdinalIgnoreCase); }
        }

        public string TypeLabel
        {
            get { return IsPayment ? "Payment" : "Utang from POS"; }
        }

        public string AmountLabel
        {
            get
            {
                string sign = Amount < 0m ? "\u2212" : "+";
                return sign + Money.Format(Math.Abs(Amount));
            }
        }
    }

    internal sealed class CustomerSummary
    {
        public decimal TotalUtang { get; set; }
        public int CustomersWithBalance { get; set; }
        public decimal CollectedThisMonth { get; set; }
    }

    /// <summary>Everything shown on the small receipt after a payment is saved.</summary>
    internal sealed class PaymentReceipt
    {
        public long LedgerID { get; set; }
        public string CustomerName { get; set; }
        public decimal Amount { get; set; }
        public DateTime PaidOn { get; set; }
        public string Note { get; set; }
        public string PerformedBy { get; set; }
        public decimal NewBalance { get; set; }
    }

    internal enum PaymentMethod
    {
        Cash,
        Utang
    }

    /// <summary>One product line in the POS cart.</summary>
    internal sealed class CartLine
    {
        public Product Product { get; set; }
        public int Quantity { get; set; }

        public decimal UnitPrice
        {
            get { return Product == null ? 0m : Product.SellingPrice; }
        }

        public decimal LineTotal
        {
            get { return UnitPrice * Quantity; }
        }
    }

    /// <summary>Everything needed to post a sale in one transaction.</summary>
    internal sealed class SaleRequest
    {
        public SaleRequest()
        {
            Lines = new List<CartLine>();
        }

        public List<CartLine> Lines { get; private set; }
        public PaymentMethod Payment { get; set; }
        public string CustomerName { get; set; }
        public string Cashier { get; set; }
        public decimal AmountReceived { get; set; }

        /// <summary>
        /// Set only when an active Admin approved an over-limit utang sale.
        /// The repository verifies the account again before accepting it.
        /// </summary>
        public string OverrideApprovedBy { get; set; }
    }

    /// <summary>
    /// Raised when an utang sale would push a customer past their credit
    /// limit. The POS uses the values to offer a payment or an Admin override.
    /// </summary>
    internal sealed class CreditLimitExceededException : Exception
    {
        public CreditLimitExceededException(
            string customerName,
            decimal owed,
            decimal limit,
            decimal projected,
            decimal saleTotal)
            : base(CreditLimitMessage.For(customerName, owed, limit, projected))
        {
            CustomerName = customerName;
            Owed = owed;
            Limit = limit;
            Projected = projected;
            SaleTotal = saleTotal;
        }

        public string CustomerName { get; private set; }
        public decimal Owed { get; private set; }
        public decimal Limit { get; private set; }
        public decimal Projected { get; private set; }
        public decimal SaleTotal { get; private set; }
    }

    internal sealed class SaleLineResult
    {
        public string Name { get; set; }
        public int Quantity { get; set; }
        public decimal UnitPrice { get; set; }

        public decimal LineTotal
        {
            get { return UnitPrice * Quantity; }
        }
    }

    /// <summary>The receipt data returned after a sale commits.</summary>
    internal sealed class SaleResult
    {
        public SaleResult()
        {
            Lines = new List<SaleLineResult>();
            LowStock = new List<Product>();
        }

        public int SaleID { get; set; }
        public DateTime When { get; set; }
        public decimal Total { get; set; }
        public decimal AmountReceived { get; set; }
        public decimal Change { get; set; }
        public string Cashier { get; set; }
        public string CustomerName { get; set; }
        public decimal CustomerOutstanding { get; set; }
        public PaymentMethod Payment { get; set; }
        public List<SaleLineResult> Lines { get; private set; }
        public List<Product> LowStock { get; private set; }
    }

    internal enum InventoryStatus
    {
        InStock,
        LowStock,
        OutOfStock
    }

    internal enum InventoryFilter
    {
        All,
        LowStock,
        OutOfStock
    }

    internal sealed class Supplier
    {
        public int SupplierID { get; set; }
        public string SupplierName { get; set; }
        public string ContactPerson { get; set; }
        public string Phone { get; set; }
        public string Address { get; set; }
        public string Notes { get; set; }
        public bool IsActive { get; set; }
        public int ProductCount { get; set; }
        public DateTime? LastDelivery { get; set; }

        public string StatusLabel
        {
            get { return IsActive ? "Active" : "Inactive"; }
        }

        public override string ToString()
        {
            return SupplierName ?? string.Empty;
        }
    }

    internal sealed class SupplierDelivery
    {
        public int StockInID { get; set; }
        public DateTime ReceivedOn { get; set; }
        public string ProductName { get; set; }
        public int Quantity { get; set; }
        public decimal CostPrice { get; set; }
        public string Note { get; set; }
        public string PerformedBy { get; set; }

        public decimal Total
        {
            get { return Quantity * CostPrice; }
        }
    }

    internal sealed class SupplierDetail
    {
        public SupplierDetail()
        {
            Products = new List<Product>();
            Deliveries = new List<SupplierDelivery>();
        }

        public Supplier Supplier { get; set; }
        public List<Product> Products { get; private set; }
        public List<SupplierDelivery> Deliveries { get; private set; }

        public decimal TotalPurchased
        {
            get
            {
                decimal total = 0m;
                for (int i = 0; i < Deliveries.Count; i++)
                {
                    total += Deliveries[i].Total;
                }

                return total;
            }
        }

        public int TotalUnits
        {
            get
            {
                int total = 0;
                for (int i = 0; i < Deliveries.Count; i++)
                {
                    total += Deliveries[i].Quantity;
                }

                return total;
            }
        }
    }

    internal sealed class InventoryRow
    {
        public Product Product { get; set; }

        public decimal StockValue
        {
            get
            {
                return Product == null ? 0m : Product.CurrentStock * Product.CostPrice;
            }
        }

        public InventoryStatus Status
        {
            get
            {
                if (Product == null || Product.CurrentStock <= 0)
                {
                    return InventoryStatus.OutOfStock;
                }

                return Product.CurrentStock <= Product.ReorderLevel
                    ? InventoryStatus.LowStock
                    : InventoryStatus.InStock;
            }
        }

        public string StatusLabel
        {
            get
            {
                switch (Status)
                {
                    case InventoryStatus.OutOfStock:
                        return "Out of stock";
                    case InventoryStatus.LowStock:
                        return "Low stock";
                    default:
                        return "In stock";
                }
            }
        }
    }

    internal sealed class InventorySummary
    {
        public int TotalProducts { get; set; }
        public decimal StockValue { get; set; }
        public int LowStockCount { get; set; }
        public int OutOfStockCount { get; set; }
    }

    internal sealed class StockMovement
    {
        public long MovementID { get; set; }
        public int ProductID { get; set; }
        public string ProductName { get; set; }
        public string MovementType { get; set; }
        public int QuantityDelta { get; set; }
        public int QuantityBefore { get; set; }
        public int QuantityAfter { get; set; }
        public decimal? UnitCost { get; set; }
        public string Reason { get; set; }
        public string ReferenceType { get; set; }
        public int? ReferenceID { get; set; }
        public string Note { get; set; }
        public string PerformedBy { get; set; }
        public DateTime OccurredOn { get; set; }

        public string TypeLabel
        {
            get
            {
                if (MovementType == "StockIn")
                {
                    return "Stock In";
                }

                if (MovementType == "Sale")
                {
                    return "Sale (Stock Out)";
                }

                return "Adjustment";
            }
        }

        public string QuantityLabel
        {
            get
            {
                return (QuantityDelta > 0 ? "+" : string.Empty) +
                       QuantityDelta.ToString();
            }
        }

        public string ByLabel
        {
            get
            {
                return string.IsNullOrWhiteSpace(PerformedBy) ? "Staff" : PerformedBy;
            }
        }
    }

    internal sealed class StockInRequest
    {
        public int ProductID { get; set; }
        public int Quantity { get; set; }
        public int? SupplierID { get; set; }
        public decimal CostPrice { get; set; }
        public DateTime ReceivedOn { get; set; }
        public string Note { get; set; }
        public string PerformedBy { get; set; }
    }

    internal sealed class StockAdjustmentRequest
    {
        public int ProductID { get; set; }
        public string Reason { get; set; }
        public int Quantity { get; set; }
        public bool IsRecount { get; set; }
        public string Note { get; set; }
        public string PerformedBy { get; set; }
    }

    internal sealed class LowStockItem
    {
        public int ProductID { get; set; }
        public string ProductName { get; set; }
        public int CurrentStock { get; set; }
        public int ReorderLevel { get; set; }
        public string Unit { get; set; }
        public string SupplierName { get; set; }

        public InventoryStatus Status
        {
            get
            {
                if (CurrentStock <= 0)
                {
                    return InventoryStatus.OutOfStock;
                }

                return CurrentStock <= ReorderLevel
                    ? InventoryStatus.LowStock
                    : InventoryStatus.InStock;
            }
        }

        public string StockLabel
        {
            get
            {
                string unit = string.IsNullOrWhiteSpace(Unit) ? string.Empty : " " + Unit;
                return CurrentStock + unit + " / " + ReorderLevel + " reorder";
            }
        }
    }

    internal sealed class RestockItem
    {
        public int ProductID { get; set; }
        public string ProductName { get; set; }
        public string Category { get; set; }
        public string Unit { get; set; }
        public int CurrentStock { get; set; }
        public int ReorderLevel { get; set; }
        public decimal CostPrice { get; set; }
        public string SupplierName { get; set; }
        public int SuggestedQuantity { get; set; }

        public decimal EstimatedCost
        {
            get { return SuggestedQuantity * CostPrice; }
        }
    }

    internal sealed class RestockGroup
    {
        public RestockGroup()
        {
            Items = new List<RestockItem>();
        }

        public string SupplierName { get; set; }
        public List<RestockItem> Items { get; private set; }

        public decimal EstimatedTotal
        {
            get
            {
                decimal total = 0m;
                for (int i = 0; i < Items.Count; i++)
                {
                    total += Items[i].EstimatedCost;
                }

                return total;
            }
        }
    }

    internal sealed class SupplierPurchase
    {
        public string SupplierName { get; set; }
        public int Deliveries { get; set; }
        public int Units { get; set; }
        public decimal Total { get; set; }
    }

    internal sealed class StockValuePoint
    {
        public DateTime Day { get; set; }
        public decimal Value { get; set; }
    }
}
