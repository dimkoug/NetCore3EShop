---
name: check-in-browser
description: Try a change in a real browser against a separate shop with demo data. Use for changes to pages, scripts, sign-in or anything the HTTP tests cannot see.
---

1. `scripts/preview.sh up` starts a second shop and prints its addresses and accounts.
2. Write a Playwright script outside the repository, for example in the scratch folder, and run it in a container in
   the network of that shop:

   ```
   MSYS_NO_PATHCONV=1 docker run --rm --network shop-preview_default -v "<folder>:/work" -w /work \
     mcr.microsoft.com/playwright:v1.55.0-noble sh -c "npm init -y >/dev/null; npm i playwright@1.55.0 >/dev/null; node check.js"
   ```

   Inside that network the shops are `http://web:8080` and `http://frontend:8080`, emails `http://mailpit:8025`.
3. Wait for the element you need, not for a time. Collect console errors and failed requests too.
4. `scripts/preview.sh down` when you are finished, also after a failure.
