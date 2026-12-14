FROM node:24-alpine AS build-env
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
ARG VITE_API_BASE_URL=/api/v1
ARG VITE_AUTH_MODE=cookie
ARG VITE_DATA_MODE=api
ARG VITE_API_TIMEOUT_MS=15000
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL
ENV VITE_AUTH_MODE=$VITE_AUTH_MODE
ENV VITE_DATA_MODE=$VITE_DATA_MODE
ENV VITE_API_TIMEOUT_MS=$VITE_API_TIMEOUT_MS
RUN npm run build

FROM nginx:1.27-alpine
RUN rm /etc/nginx/conf.d/default.conf
COPY nginx.conf /etc/nginx/templates/default.conf.template
COPY docker-entrypoint.d/05-require-api-upstream.sh /docker-entrypoint.d/05-require-api-upstream.sh
RUN chmod +x /docker-entrypoint.d/05-require-api-upstream.sh
COPY --from=build-env /app/dist /usr/share/nginx/html
EXPOSE 80
CMD ["nginx", "-g", "daemon off;"]
