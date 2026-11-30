#!/bin/bash

# Creează directorul pentru persistenta datelor
mkdir -p /opt/postgres/data

# Rulează containerul PostgreSQL
docker run -d \
  --name postgres \
  -e POSTGRES_USER=root \
  -e POSTGRES_PASSWORD=parola_ta \
  -e POSTGRES_DB=maindb \
  -v /opt/postgres:/var/lib/postgresql \
  -p 5432:5432 \
  --restart unless-stopped \
  postgres:18
