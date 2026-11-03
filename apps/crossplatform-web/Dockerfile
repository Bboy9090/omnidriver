# OmniDriver 2.0 - Google Cloud Run / Container Deployment
FROM node:20-alpine

WORKDIR /app

# Copy application sources
COPY package.json ./
COPY server.js ./
COPY scan_devices.ps1 ./
COPY public ./public

ENV PORT=8080
ENV NODE_ENV=production
ENV GCP_PROJECT_ID=omnidriver-cloud

EXPOSE 8080

CMD ["node", "server.js"]
