namespace Nexus.Models
{
    public static class RoleNames
    {
        public const string Admin = "Admin";
        public const string Retail = "RetailEmployee";
        public const string Technical = "TechnicalStaff";
        public const string Accounts = "Accounts";
        public const string Customer = "Customer";
    }

    public enum CustomerType { Individual, Corporate }
    public enum OrderStatus { Pending, UnderFeasibility, Feasible, NotFeasible, Provisioning, Completed, Cancelled }
    public enum ConnectionStatus { Active, Inactive }
    public enum EquipmentType { Modem, Router }
    public enum BillingMode { Hourly, UnlimitedMonthly, UnlimitedQuarterly, LandlineRental }
    public enum InvoiceStatus { Unpaid, Paid, Overdue }
    public enum PaymentType { SecurityDeposit, Bill }
}
