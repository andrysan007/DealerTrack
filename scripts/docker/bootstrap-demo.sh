#!/bin/sh
set -eu

secret_directory=/run/demo-secrets
sa_password_file="$secret_directory/MSSQL_SA_PASSWORD"
certificate_password_file="$secret_directory/HTTPS_CERT_PASSWORD"
certificate_file="$secret_directory/localhost.crt"
pfx_file="$secret_directory/localhost.pfx"

if [ -s "$sa_password_file" ] && [ -s "$certificate_password_file" ] \
    && [ -s "$certificate_file" ] && [ -s "$pfx_file" ]; then
    printf '%s\n' 'Local demo credentials and HTTPS certificate are ready.'
    exit 0
fi

if [ -e "$sa_password_file" ] || [ -e "$certificate_password_file" ] \
    || [ -e "$certificate_file" ] || [ -e "$pfx_file" ]; then
    printf '%s\n' 'Incomplete demo secret volume; refusing to overwrite partial state.' >&2
    exit 1
fi

umask 027
temporary_directory="$(mktemp -d)"
trap 'rm -rf "$temporary_directory"' EXIT

sa_password="Aa1!$(openssl rand -hex 32)"
certificate_password="Aa1!$(openssl rand -hex 32)"

openssl req \
    -x509 \
    -newkey rsa:2048 \
    -sha256 \
    -nodes \
    -days 365 \
    -keyout "$temporary_directory/localhost.key" \
    -out "$temporary_directory/localhost.crt" \
    -subj '/CN=localhost' \
    -addext 'subjectAltName=DNS:localhost,IP:127.0.0.1' \
    -addext 'extendedKeyUsage=serverAuth' \
    -addext 'keyUsage=digitalSignature,keyEncipherment'

openssl pkcs12 \
    -export \
    -out "$temporary_directory/localhost.pfx" \
    -inkey "$temporary_directory/localhost.key" \
    -in "$temporary_directory/localhost.crt" \
    -passout "pass:$certificate_password" \
    -name localhost

printf '%s' "$sa_password" > "$temporary_directory/MSSQL_SA_PASSWORD"
printf '%s' "$certificate_password" > "$temporary_directory/HTTPS_CERT_PASSWORD"

mkdir -p "$secret_directory"
mv "$temporary_directory/MSSQL_SA_PASSWORD" "$sa_password_file"
mv "$temporary_directory/HTTPS_CERT_PASSWORD" "$certificate_password_file"
mv "$temporary_directory/localhost.crt" "$certificate_file"
mv "$temporary_directory/localhost.pfx" "$pfx_file"
chgrp 2000 "$sa_password_file" "$certificate_password_file" "$certificate_file" "$pfx_file"
chmod 0640 "$sa_password_file" "$certificate_password_file" "$pfx_file"
chmod 0644 "$certificate_file"

printf '%s\n' 'Generated isolated local demo credentials and a self-signed localhost HTTPS certificate.'
