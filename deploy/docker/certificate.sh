#!/bin/sh
# Runs before nginx starts. Creates a certificate for this computer when there is
# none, and a new one when ours is about to end. To use your own, put tls.crt and
# tls.key into the volume "certificates"; this script then leaves them alone.
set -eu
cd /certs

# The certificate is public; only the key is a secret.
trap 'chmod 644 tls.crt' EXIT

ours() { openssl x509 -in tls.crt -noout -subject | grep -q "Network Management Platform"; }

if [ -f tls.crt ] && [ -f tls.key ]; then
    ours || exit 0
    openssl x509 -in tls.crt -noout -checkend 2592000 >/dev/null && exit 0
fi

name=${WEB_HOSTNAME:-localhost}
case $name in
    *[!0-9.]*) entry="DNS:$name" ;;
    *) entry="IP:$name" ;;
esac

umask 077
openssl req -x509 -newkey ec -pkeyopt ec_paramgen_curve:P-256 -nodes -sha256 -days 397 \
    -subj "/CN=Network Management Platform" -keyout tls.key -out tls.crt \
    -addext "subjectAltName=DNS:localhost,IP:127.0.0.1,$entry" \
    -addext "keyUsage=critical,digitalSignature" -addext "extendedKeyUsage=serverAuth" 2>/dev/null
echo "Created a certificate for $name"
