# MVC HTTP Contract
HTML-first same-origin. All POST form encoded + antiforgery (including anonymous login). Successful mutations redirect 303 to safe local GET; request OTP returns HTML 200 with challenge and one-time visible code, not redirect. Errors return corresponding status and safe view. Use named routes, route constraints, explicit DTOs. No public REST/JWT necessary for MVP.

| Method / Route | Authorization | Input / result |
|---|---|---|
| GET /auth/login | anonymous | login view; unavailable 404 when sim off |
| POST /auth/otp/request | anonymous local sim only | Phone; challenge ID and OTP in response view, no-store |
| POST /auth/otp/resend | anonymous local sim only | ChallengeId; current browser binding cookie; fresh challenge and OTP only in no-store response; same request rate limits/cooldown |
| POST /auth/otp/verify | anonymous local sim only | ChallengeId, Code; binding cookie; success auth cookie -> dashboard; generic invalid 400 |
| POST /auth/logout | authenticated | revoke session, clear cookie, redirect login |
| GET /dashboard | all roles | scoped aggregates |
| GET /dealer/catalog | DEALER | q,page,pageSize |
| GET /dealer/orders/new | DEALER | new form, client request ID; seed address |
| POST /dealer/orders | DEALER | ClientRequestId, Items[{ProductId,Qty}]; no DealerId/Status/Actor fields |
| GET /dealer/orders | DEALER | q,status,from,to,page,pageSize |
| GET /dealer/orders/{id:long} | DEALER | scoped detail with tracking/history |
| GET /sales/inbox | SALES_ADMIN | SUBMITTED list; q,page,pageSize |
| GET /sales/orders | SALES_ADMIN | q,status,from,to,page,pageSize |
| GET /sales/orders/{id:long} | SALES_ADMIN | detail |
| POST /sales/orders/{id:long}/process | SALES_ADMIN | RowVersion (base64 exactly 8 bytes) |
| POST /sales/orders/{id:long}/handoff | SALES_ADMIN | RowVersion |
| POST /sales/orders/{id:long}/reject | SALES_ADMIN | RowVersion, Reason |
| GET /warehouse/queue | WAREHOUSE | READY/PACKING; q,page,pageSize |
| GET /warehouse/shipments | WAREHOUSE | SHIPPED/DELIVERED; q,status,page,pageSize |
| GET /warehouse/orders/{id:long} | WAREHOUSE | scoped detail |
| POST /warehouse/orders/{id:long}/pack | WAREHOUSE | RowVersion |
| POST /warehouse/orders/{id:long}/ship | WAREHOUSE | RowVersion, TrackingNo |
| POST /warehouse/orders/{id:long}/deliver | WAREHOUSE | RowVersion |

## Response semantics
401 for unauthenticated protected request (browser GET may redirect to login); 403 authenticated wrong role; 404 missing/scoped-out object and disabled simulation; 400 validation/antiforgery/invalid OTP or invalid resend challenge; 409 stale rowversion, duplicate tracking, mismatched idempotency or invalid transition; 429 throttle with Retry-After; 500 generic error + correlation ID. No stack/SQL/secret in response. Do not disclose foreign object existence. Safe local return URL only. Auth responses, dealer/order views and all protected pages `Cache-Control: no-store`. Verify and resend requests bind browser challenge token server-side, not just ChallengeId; a resend revokes its previous active challenge only after rate limiting succeeds.

## Validation
q <=100, valid status enum, date range start <= end, page>=1, pageSize<=100, cap page offset; form request body <=128KB for application forms (validate antiforgery overhead); max item rows 20; qty integer 1..999; reject reason 5..300; tracking normalized uppercase ASCII pattern `^SIM-[A-Z0-9]{6,20}$`. Validate all on server. Explicit allowlist sorting. Use server UTC and user-facing WIB. Request DTO rejects or ignores unexpected fields but never maps to protected state. Test overposting.
