namespace DealerTrack.Domain;

public class Dealer
{
    public long DealerId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<User> Users { get; set; } = new List<User>();
    public ICollection<Order> Orders { get; set; } = new List<Order>();
}

public class User
{
    public long UserId { get; set; }
    public string Phone { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public long? DealerId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedUtc { get; set; }

    public Dealer? Dealer { get; set; }
    public ICollection<Session> Sessions { get; set; } = new List<Session>();
}

public class OtpChallenge
{
    public Guid ChallengeId { get; set; }
    public string Phone { get; set; } = string.Empty;
    public long? UserId { get; set; }
    public byte[] BindingHash { get; set; } = Array.Empty<byte>();
    public byte[] CodeMac { get; set; } = Array.Empty<byte>();
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public DateTime? ConsumedUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }
    public short Attempts { get; set; }

    public User? User { get; set; }
}

public class RateLimitEvent
{
    public long EventId { get; set; }
    public string EventKind { get; set; } = string.Empty;
    public string ScopeKind { get; set; } = string.Empty;
    public byte[] ScopeKey { get; set; } = Array.Empty<byte>();
    public DateTime OccurredUtc { get; set; }
}

public class Session
{
    public byte[] SessionKeyHash { get; set; } = Array.Empty<byte>();
    public long UserId { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime LastSeenUtc { get; set; }
    public DateTime AbsoluteExpiresUtc { get; set; }
    public DateTime? RevokedUtc { get; set; }

    public User? User { get; set; }
}

public class Product
{
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;

    public ICollection<OrderItem> OrderItems { get; set; } = new List<OrderItem>();
}

public class Order
{
    public long OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public long DealerId { get; set; }
    public long CreatedByUserId { get; set; }
    public Guid ClientRequestId { get; set; }
    public OrderStatus Status { get; set; }
    public string ShippingAddress { get; set; } = string.Empty;
    public int TotalQty { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public Dealer? Dealer { get; set; }
    public User? CreatedByUser { get; set; }
    public Shipment? Shipment { get; set; }
    public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    public ICollection<OrderHistory> History { get; set; } = new List<OrderHistory>();
}

public class OrderItem
{
    public long OrderItemId { get; set; }
    public long OrderId { get; set; }
    public long ProductId { get; set; }
    public string ProductCodeSnapshot { get; set; } = string.Empty;
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string UnitSnapshot { get; set; } = string.Empty;
    public int Qty { get; set; }

    public Order? Order { get; set; }
    public Product? Product { get; set; }
}

public class OrderHistory
{
    public long HistoryId { get; set; }
    public long OrderId { get; set; }
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public long ChangedByUserId { get; set; }
    public string? Note { get; set; }
    public DateTime ChangedUtc { get; set; }

    public Order? Order { get; set; }
    public User? ChangedByUser { get; set; }
}

public class Shipment
{
    public long ShipmentId { get; set; }
    public long OrderId { get; set; }
    public string TrackingNo { get; set; } = string.Empty;
    public long ShippedByUserId { get; set; }
    public DateTime ShippedUtc { get; set; }
    public long? DeliveredByUserId { get; set; }
    public DateTime? DeliveredUtc { get; set; }

    public Order? Order { get; set; }
    public User? ShippedByUser { get; set; }
    public User? DeliveredByUser { get; set; }
}

public class AuditEvent
{
    public long AuditId { get; set; }
    public long? ActorUserId { get; set; }
    public string EventCode { get; set; } = string.Empty;
    public string ResourceType { get; set; } = string.Empty;
    public string? ResourceId { get; set; }
    public string Outcome { get; set; } = string.Empty;
    public string CorrelationId { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; }
    public string? Detail { get; set; }

    public User? ActorUser { get; set; }
}
