# Application Tier & Data Classification
Status: usulan awal, review instruktur/tim pending. Brief meminta tier dan justifikasi, tidak mendefinisikan skala resmi; gunakan skala internal sementara Tier 1 critical, Tier 2 moderate, Tier 3 low. Jika skala organisasi berbeda, mapping ulang sebelum release.

## Asset dan classification
| Asset ID | Data/asset | Klasifikasi usulan | CIA concern |
|---|---|---|---|
| AS-01 | Seed nama/produk/alamat/phone fiktif | Internal training | Integrity role mapping; confidentiality low |
| AS-02 | Order/items/tracking/history fiktif | Internal training | Integrity high for exercise; confidentiality medium antar dealer |
| AS-03 | OTP, HMAC keys, browser challenge token | Restricted security | Confidentiality/integrity high, short-lived |
| AS-04 | Session cookie/key, user-role mapping | Restricted security | Impersonation, privilege escalation |
| AS-05 | SQL credentials, Data Protection keys | Restricted security | DB or session compromise |
| AS-06 | Audit, source code, SAST/evidence | Internal restricted | Tampering, accidental secret exposure |
| AS-07 | Local app, database, development machine | Internal infrastructure | Availability demo and isolation |

## Impact assessment
| Dimension | Rating | Justification |
|---|---|---|
| Confidentiality | Medium | No real customer data; live OTP/session secrets still sensitive; cross-dealer access invalidates exercise |
| Integrity | Medium | Unauthorized status/order or audit changes undermine business workflow and evaluation |
| Availability | Low | Local demo disruption can be recovered; no actual revenue/production delivery dependency |
| External/financial | Low | No real payment, fulfillment, SMS or ERP integration |

Recommendation: **Tier 2 (moderate)** on provisional scale because application exercises auth and role isolation although data is fictional and availability impact low. Scope: local training only. If credentials or real data enter environment, reassess immediately. No production assurance from this classification.

## Controls by asset
AS-01/02: scope enforcement, DTO validation, rowversion, transaction. AS-03/04/05: keys outside repo, HMAC, rate limit, TLS, revocation, no-store. AS-06: append-only audit, restricted evidence, secret scan. AS-07: loopback, separate DB, least privilege, backup and review. See security requirements and STRIDE.
