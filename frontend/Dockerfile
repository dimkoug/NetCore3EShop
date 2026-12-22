FROM node:24-slim AS source
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .

# docker compose run --rm --build frontend-tests
FROM source AS test
CMD ["npm", "test"]

FROM source AS build
RUN npm run build

# The running shop: plain files on nginx, without Node.
FROM nginxinc/nginx-unprivileged:1.30-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
