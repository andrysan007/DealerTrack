namespace DealerTrack.Domain;

public static class BusinessLimits
{
    public const int MinOrderItems = 1;
    public const int MaxOrderItems = 20;
    public const int MinQty = 1;
    public const int MaxQty = 999;
    public const int MaxTotalQty = 19980;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 100;
    public const int RejectReasonMinLength = 5;
    public const int RejectReasonMaxLength = 300;
    public const int OtpValiditySeconds = 120;
    public const int OtpMaxAttempts = 5;
    public const int SessionIdleMinutes = 30;
    public const int SessionAbsoluteHours = 8;
    public const int OrderNoMaxLength = 40;
    public const int TrackingNoMaxLength = 24;
}

public static class OrderWorkflow
{
    public static OrderStatus? GetNextStatus(OrderStatus from, OrderCommand command) => command switch
    {
        OrderCommand.StartProcessing when from == OrderStatus.Submitted => OrderStatus.Processing,
        OrderCommand.Handoff when from == OrderStatus.Processing => OrderStatus.ReadyForFulfillment,
        OrderCommand.Reject when from is OrderStatus.Submitted or OrderStatus.Processing => OrderStatus.Rejected,
        OrderCommand.Pack when from == OrderStatus.ReadyForFulfillment => OrderStatus.Packing,
        OrderCommand.Ship when from == OrderStatus.Packing => OrderStatus.Shipped,
        OrderCommand.Deliver when from == OrderStatus.Shipped => OrderStatus.Delivered,
        _ => null
    };

    public static UserRole GetRequiredRole(OrderCommand command) => command switch
    {
        OrderCommand.StartProcessing or OrderCommand.Handoff or OrderCommand.Reject => UserRole.SalesAdmin,
        OrderCommand.Pack or OrderCommand.Ship or OrderCommand.Deliver => UserRole.Warehouse,
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };

    public static bool CanExecute(UserRole role, OrderCommand command) => role == GetRequiredRole(command);

    public static bool IsAllowedTransition(OrderStatus from, OrderStatus to, OrderCommand command) =>
        GetNextStatus(from, command) == to;

    public static string ToAuditEventCode(OrderCommand command) => command switch
    {
        OrderCommand.StartProcessing => "ORDER_PROCESSING_STARTED",
        OrderCommand.Handoff => "ORDER_HANDED_OFF",
        OrderCommand.Reject => "ORDER_REJECTED",
        OrderCommand.Pack => "ORDER_PACKED",
        OrderCommand.Ship => "ORDER_SHIPPED",
        OrderCommand.Deliver => "ORDER_DELIVERED",
        _ => throw new ArgumentOutOfRangeException(nameof(command))
    };
}

public static class OrderNumberGenerator
{
    public static string NewOrderNumber() => "DT-" + Guid.NewGuid().ToString("N").ToUpperInvariant();
}
