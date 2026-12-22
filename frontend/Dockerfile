FROM node:20-alpine AS build
WORKDIR /app
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
ARG VITE_API_URL=/
ENV VITE_API_URL=$VITE_API_URL
RUN npm run build

FROM nginx:alpine
# Alvo padrão do proxy /api/ (produção no Railway). O docker-compose.yml sobrescreve
# com http://backend:8080 para o stack local/VPS. Substituído pelo envsubst do entrypoint.
ENV API_PROXY_PASS=https://carona-alvinegra-production.up.railway.app \
    API_PROXY_PROTO=https
COPY --from=build /app/dist /usr/share/nginx/html
COPY frontend/nginx.conf /etc/nginx/templates/default.conf.template
EXPOSE 80
