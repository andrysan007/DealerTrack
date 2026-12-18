#!/bin/bash
set -euo pipefail

sqlcmd=/opt/mssql-tools18/bin/sqlcmd
password="$(cat /run/demo-secrets/MSSQL_SA_PASSWORD)"

"$sqlcmd" -S database -U sa -P "$password" -C -b \
    -Q "IF DB_ID(N'DealerTrack_Training') IS NULL CREATE DATABASE DealerTrack_Training;"

"$sqlcmd" -S database -U sa -P "$password" -C -d DealerTrack_Training -f 65001 -b -i /database/001_schema.sql
"$sqlcmd" -S database -U sa -P "$password" -C -d DealerTrack_Training -f 65001 -b -i /database/002_constraints_indexes.sql
"$sqlcmd" -S database -U sa -P "$password" -C -d DealerTrack_Training -f 65001 -b -i /database/003_seed_demo.sql
"$sqlcmd" -S database -U sa -P "$password" -C -d DealerTrack_Training -f 65001 -b -i /database/004_verify.sql

printf '%s\n' 'Local demo database initialized from reviewed project scripts.'
