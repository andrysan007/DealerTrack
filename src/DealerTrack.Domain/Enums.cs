namespace DealerTrack.Domain;

public enum UserRole
{
    Dealer,
    SalesAdmin,
    Warehouse
}

public enum OrderStatus
{
    Submitted,
    Processing,
    ReadyForFulfillment,
    Packing,
    Shipped,
    Delivered,
    Rejected
}

public enum OrderCommand
{
    StartProcessing,
    Handoff,
    Reject,
    Pack,
    Ship,
    Deliver
}

public static class UserRoleCodes
{
    public const string Dealer = "DEALER";
    public const string SalesAdmin = "SALES_ADMIN";
    public const string Warehouse = "WAREHOUSE";

    public static string ToCode(this UserRole role) => role switch
    {
        UserRole.Dealer => Dealer,
        UserRole.SalesAdmin => SalesAdmin,
        UserRole.Warehouse => Warehouse,
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    public static bool TryParse(string? value, out UserRole role)
    {
        switch (value)
        {
            case Dealer:
                role = UserRole.Dealer;
                return true;
            case SalesAdmin:
                role = UserRole.SalesAdmin;
                return true;
            case Warehouse:
                role = UserRole.Warehouse;
                return true;
            default:
                role = default;
                return false;
        }
    }

    public static string ToLabel(this UserRole role) => role switch
    {
        UserRole.Dealer => "Dealer",
        UserRole.SalesAdmin => "Admin Penjualan",
        UserRole.Warehouse => "Petugas Gudang",
        _ => "Pengguna"
    };
}

public static class OrderStatusCodes
{
    public const string Submitted = "SUBMITTED";
    public const string Processing = "PROCESSING";
    public const string ReadyForFulfillment = "READY_FOR_FULFILLMENT";
    public const string Packing = "PACKING";
    public const string Shipped = "SHIPPED";
    public const string Delivered = "DELIVERED";
    public const string Rejected = "REJECTED";

    public static string ToCode(this OrderStatus status) => status switch
    {
        OrderStatus.Submitted => Submitted,
        OrderStatus.Processing => Processing,
        OrderStatus.ReadyForFulfillment => ReadyForFulfillment,
        OrderStatus.Packing => Packing,
        OrderStatus.Shipped => Shipped,
        OrderStatus.Delivered => Delivered,
        OrderStatus.Rejected => Rejected,
        _ => throw new ArgumentOutOfRangeException(nameof(status))
    };

    public static bool TryParse(string? value, out OrderStatus status)
    {
        switch (value)
        {
            case Submitted:
                status = OrderStatus.Submitted;
                return true;
            case Processing:
                status = OrderStatus.Processing;
                return true;
            case ReadyForFulfillment:
                status = OrderStatus.ReadyForFulfillment;
                return true;
            case Packing:
                status = OrderStatus.Packing;
                return true;
            case Shipped:
                status = OrderStatus.Shipped;
                return true;
            case Delivered:
                status = OrderStatus.Delivered;
                return true;
            case Rejected:
                status = OrderStatus.Rejected;
                return true;
            default:
                status = default;
                return false;
        }
    }

    public static string ToLabel(this OrderStatus status) => status switch
    {
        OrderStatus.Submitted => "Pesanan Masuk",
        OrderStatus.Processing => "Diproses",
        OrderStatus.ReadyForFulfillment => "Siap Gudang",
        OrderStatus.Packing => "Dikemas",
        OrderStatus.Shipped => "Dikirim",
        OrderStatus.Delivered => "Selesai",
        OrderStatus.Rejected => "Ditolak",
        _ => "Status"
    };

    public static bool IsTerminal(this OrderStatus status) =>
        status is OrderStatus.Delivered or OrderStatus.Rejected;

    public static bool IsWarehouseVisible(this OrderStatus status) =>
        status is OrderStatus.ReadyForFulfillment or OrderStatus.Packing or OrderStatus.Shipped or OrderStatus.Delivered;
}
