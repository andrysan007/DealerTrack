# Business Flow & Authorization Matrix

```mermaid
flowchart TD
 A[Login OTP lokal] --> B{Role}
 B -->|Dealer| C[Katalog dan buat order]
 C --> D[SUBMITTED]
 B -->|Admin| D
 D --> E[PROCESSING]
 E --> F[READY_FOR_FULFILLMENT]
 D --> R[REJECTED]
 E --> R
 B -->|Gudang| F
 F --> G[PACKING]
 G --> H[SHIPPED + resi]
 H --> I[DELIVERED]
 D -.-> J[Dealer tracking order sendiri]
 E -.-> J
 F -.-> J
 G -.-> J
 H -.-> J
 I -.-> J
 R -.-> J
```

| Command | From | To | Actor | Validasi tambahan |
|---|---|---|---|---|
| Create | none | SUBMITTED | DEALER | Ownership from session, valid product/qty/idempotency |
| StartProcessing | SUBMITTED | PROCESSING | SALES_ADMIN | RowVersion |
| Handoff | PROCESSING | READY_FOR_FULFILLMENT | SALES_ADMIN | RowVersion |
| Reject | SUBMITTED/PROCESSING | REJECTED | SALES_ADMIN | Reason 5..300, RowVersion |
| Pack | READY_FOR_FULFILLMENT | PACKING | WAREHOUSE | RowVersion |
| Ship | PACKING | SHIPPED | WAREHOUSE | Tracking unique SIM format, RowVersion |
| Deliver | SHIPPED | DELIVERED | WAREHOUSE | Shipment exists, RowVersion |

Every other transition denied; no reopen, delete, generic update, or status mass assignment. Invalid state or stale version -> 409. Wrong role -> 403. Missing/scoped-out record -> 404. UI follows server truth and reloads on conflict.

| Resource/action | Dealer | Sales admin | Warehouse |
|---|---|---|---|
| Dashboard | own only | all sales scope | fulfillment scope |
| Active catalog | read | no dedicated access | no dedicated access |
| Create order | yes | no | no |
| List/detail/history | own only | all | only READY/PACKING/SHIPPED/DELIVERED |
| Process/handoff/reject | no | yes, state-limited | no |
| Pack/ship/deliver | no | no | yes, state-limited |
| Audit global | no | no | no |

Admin dapat melihat status pengiriman read-only pada detail order. Gudang melihat history order yang masuk scope-nya; tidak dapat melihat SUBMITTED/PROCESSING/REJECTED. Dealer history menampilkan status, timestamp dan label role, bukan user phone, internal audit detail atau user ID. Rejection reason yang aman boleh ditampilkan ke dealer. Dashboard aggregates harus memakai query scope yang sama dengan list.
