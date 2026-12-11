# Interfaz de Cycling Coach (estática, servida con nginx). Contexto de construcción: ./frontend
FROM node:22-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
# URL del backend tal y como la ve el NAVEGADOR (no el contenedor).
ARG VITE_API_URL=http://localhost:5162
ENV VITE_API_URL=$VITE_API_URL
RUN npm run build

FROM nginx:1.27-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
