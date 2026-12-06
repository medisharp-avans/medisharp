# Build stage: compile the Vue app into static files
FROM node:24-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
# API calls go to the same site (/api/...); nginx forwards them to the server.
ENV VITE_API_URL=/
# Test or Staging shows a label in the header (Testing / Acceptance); Production shows none.
ARG APP_ENVIRONMENT=Production
ENV VITE_APP_ENVIRONMENT=$APP_ENVIRONMENT
RUN npm run build

# Runtime stage: serve the static files with nginx
FROM nginx:1.27-alpine AS final
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
