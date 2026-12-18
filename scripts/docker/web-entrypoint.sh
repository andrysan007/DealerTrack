#!/bin/sh
set -eu

sa_password="$(cat /run/demo-secrets/MSSQL_SA_PASSWORD)"
certificate_password="$(cat /run/demo-secrets/HTTPS_CERT_PASSWORD)"

export ASPNETCORE_Kestrel__Certificates__Default__Password="$certificate_password"
export ConnectionStrings__DealerTrack="Server=127.0.0.1,14331;Database=DealerTrack_Training;User ID=sa;Password=$sa_password;Encrypt=True;TrustServerCertificate=True;MultipleActiveResultSets=True"

exec dotnet DealerTrack.Web.dll
