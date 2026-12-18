# Evidence folder
No test or scan executed at starter-kit stage. Suggested structure created by agent as work progresses:
```
evidence/
  build/<commit>/build.txt
  unit/<commit>/results.trx
  integration/<commit>/results.trx
  runtime/<env>/summary.md
  security/ST-xx/<UTC>-sanitized.md
  uat/UAT-xx/<UTC>-sanitized.md
  sast-initial.json
  sast-rescan.json
  release/<commit>/summary.md
```
Every evidence artifact includes test ID, UTC, commit, environment, tool/version, steps/command (redact secrets), expected, actual, result and reviewer. Use masked phone, fictional resource IDs; redact raw OTP, cookie, Authorization, antiforgery value, connection string, machine secrets. Do not save full HTTP captures of login. Screenshot panel with OTP field redacted, then show authorized session separately. Keep failed results and retests separately. Raw sensitive outputs stay in approved restricted local storage; submit sanitized copy. Never fabricate evidence. Use NOT RUN/BLOCKED when prerequisites are absent.
