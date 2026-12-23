#!/usr/bin/env bash
# A second shop with demo data on ports of its own, to try changes in a browser without touching the real one.
#   scripts/preview.sh up      builds and starts it
#   scripts/preview.sh down    removes it with its data
cd "$(dirname "$0")/.." || exit 1

export API_PORT=15081 FRONTEND_PORT=15082 MAILPIT_PORT=15083 PGBOUNCER_PORT=16432
export SEED_DEMO_DATA=true SEED_OWNER_EMAIL=owner@example.com SEED_CLIENT_EMAIL=client@example.com
export SEED_OWNER_PASSWORD='Passw0rd!23' SEED_CLIENT_PASSWORD='Passw0rd!23'
# The demo owner has no phone. Set it to true to try the management area as in a real shop.
export SHOP_OWNERS_NEED_TWO_STEP="${SHOP_OWNERS_NEED_TWO_STEP:-false}"
# Nothing may reach real people from here.
export SMTP_HOST=mailpit SMTP_PORT=1025 SMTP_SECURITY=None SMTP_USER= SMTP_PASSWORD=
export FRONTEND_ADDRESS=http://localhost:15082
shop="docker compose -p shop-preview"

case $1 in
    up)
        $shop up -d --build --quiet-pull > /dev/null 2>&1 || { $shop logs --tail 40; exit 1; }
        for url in 15081/api/products 15082; do
            for _ in $(seq 60); do curl -fso /dev/null "http://localhost:$url" && continue 2; sleep 1; done
            echo "http://localhost:$url does not answer"; $shop logs --tail 40; exit 1
        done
        echo "Shop http://localhost:15082, management /manage, API :15081, emails :15083"
        echo "Sign in as owner@example.com or client@example.com with $SEED_OWNER_PASSWORD"
        ;;
    down) $shop down -v --rmi local ;;
    *) sed -n '2,4p' "$0"; exit 1 ;;
esac
