# DFD & Threat Modeling | STRIDE
Status: design baseline; validate against implementation. Threat actor: unauthorized local user, authenticated dealer or staff misusing role, browser on same machine, malicious input, misconfiguration, developer accidentally committing secret. Scope excludes external attack/testing, real logistics or SMS.

## Context DFD
```mermaid
flowchart LR
 D[Dealer] -->|phone OTP request / order| W[DealerTrack local MVC]
 A[Admin Penjualan] -->|review / status command| W
 G[Petugas Gudang] -->|fulfillment / resi| W
 W -->|catalog / own tracking / permitted views| D
 W -->|sales views| A
 W -->|warehouse views| G
 W <-->|parameterized data access| DB[(SQL Server training)]
 W -->|OTP response same browser only| D
 W -->|OTP response same browser only| A
 W -->|OTP response same browser only| G
```

## Level 1 DFD and trust boundaries
```mermaid
flowchart LR
 subgraph TB1[TB1 Browser / untrusted input]
 B[Browser user]
 end
 subgraph TB2[TB2 ASP.NET Core loopback HTTPS process]
 P1[1 Auth + OTP simulation]
 P2[2 Catalog and order]
 P3[3 Sales / fulfillment]
 P4[4 Scoped dashboard / history]
 P5[5 Audit service]
 end
 subgraph TB3[TB3 SQL Server training / runtime principal]
 S1[(D1 Auth and rate limits)]
 S2[(D2 Catalog / sales / logistics)]
 S3[(D3 Audit)]
 end
 subgraph TB4[TB4 Local secrets / restricted ACL]
 K[(OTP key / rate key / DP keys)]
 end
 B -->|F1 phone / challenge / code| P1
 P1 -->|F2 one-time response / auth cookie| B
 B -->|F3 create and list| P2
 B -->|F4 transition and tracking| P3
 B -->|F5 scope queries| P4
 P1 <-->|F6 challenge/session state| S1
 P1 <-->|F7 keys| K
 P2 <-->|F8 order data| S2
 P3 <-->|F9 state and shipment| S2
 P4 -->|F10 scoped reads| S2
 P2 --> P5
 P3 --> P5
 P1 --> P5
 P4 -->|denied events| P5
 P5 -->|F11 sanitized event| S3
 P2 -->|view| B
 P3 -->|view| B
 P4 -->|view| B
```
TB1->TB2: authenticate, CSRF, authorize, validate, encode. TB2->TB3: parameterize, encrypted connection, least privilege, transactions. TB2->TB4: local secret store, never output keys. Developer/Git boundary (TB5, outside runtime): review source/evidence, secret scan, no real data. OTP simulator is in P1 and never an external SMS service.

## Risk method
Likelihood L and Impact I: 1 low, 2 medium, 3 high; score L*I, 1-2 low, 3-4 medium, 6-9 high. Initial risk assumes controls absent; residual target is estimate, not tested. Actual risk after verification must be assessed in release gate.

| Threat | STRIDE | Boundary / scenario | Initial LxI | Controls / requirements | Test | Target residual |
|---|---|---|---|---|---|---|
| TH-01 | S/I | TB1/2 OTP replay/brute force, resend from another browser, or panel exposed | 3x3=9 | SEC-01..05 | ST-01..10 | 1x3=3 |
| TH-02 | S/E | TB1/2 session fixation, stolen cookie, disabled user | 2x3=6 | SEC-06,15 | ST-11,12,26 | 1x3=3 |
| TH-03 | I/E | TB1/2 dealer A accesses B order by ID or tampered filters | 3x3=9 | SEC-07,08,12 | ST-13..16 | 1x3=3 |
| TH-04 | T/E | TB1/2 user skips business stage or mass assigns role/status | 3x3=9 | SEC-07,12,13 | ST-14,20,21 | 1x3=3 |
| TH-05 | T | TB1/2 forged command via CSRF | 2x3=6 | SEC-09,06 | ST-17 | 1x3=3 |
| TH-06 | T/I/E | TB2/3 injection through search/route/input | 2x3=6 | SEC-10,16 | ST-18,27 | 1x3=3 |
| TH-07 | I/T | TB1/2 reflected/stored XSS steals session or changes UI | 2x3=6 | SEC-11,14 | ST-19,22 | 1x3=3 |
| TH-08 | R/T | TB2/3 status dispute, audit tampering, concurrent update | 2x3=6 | SEC-13,16,17 | ST-21,25,27,28 | 1x2=2 |
| TH-09 | D | TB1/2/3 flood OTP or query resources | 3x2=6 | SEC-04,18 | ST-08,09,29 | 2x2=4 |
| TH-10 | I | TB4/5 secrets in logs, repository or evidence | 2x3=6 | SEC-02,15,19,20 | ST-23,26,30,31 | 1x3=3 |
| TH-11 | T | TB2/3 duplicate order/resi or partial shipment writes | 2x3=6 | SEC-13,17 | ST-24,25 | 1x2=2 |
| TH-12 | D/I | TB3/5 loss of training DB or leaked backup | 2x2=4 | SEC-16,20 | ST-27,31 | 1x2=2 |

## Priority presentation case
TH-03 Broken Access Control / IDOR. Dealer A must not see Dealer B detail even if ID is known; compare authorized own order and foreign order with separate sessions, confirm list/dashboard/history scope and unchanged DB. Show sanitized evidence and test ID, not sensitive request data. Alternative priority TH-01 OTP exposure/replay. Residual simulation risk remains: a person controlling the local browser can see its OTP by design; this is not a real proof of phone possession. Local-only restriction cannot protect against a malicious machine administrator. Production requires real trusted OTP channel and a new threat review.
