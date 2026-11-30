# Overdracht: Dokploy bouwt zelf (main = staging, master = productie)

Datum: 30 november 2026
Branch: `ci/update-docker-YML-files`, gebaseerd op commit `4199f11`
Status bij schrijven: alle wijzigingen zijn **uncommitted**; er is niets gecommit of gepusht.

## 1. Samenvatting

1. Dokploy bouwt en deployt zelf: `main` is staging, `master` is productie (Autodeploy, On Push).
2. Productie gaat alleen via een PR `main` → `master` met minstens 1 goedkeuring.
3. GitHub Actions deployt niet meer en controleert alleen PR's, ook of beide Docker-images bouwen.
4. De website is bereikbaar via Nginx Proxy Manager (NPM) op een vaste poort per omgeving. Traefik van Dokploy wordt niet gebruikt.

Deze opzet vervangt de eerdere variant met GHCR-images en de Dokploy-API.

## 2. Gewijzigde bestanden

| Bestand | Wijziging |
| --- | --- |
| `docker-compose.prod.yml` | `server` en `client` hebben een `build:`-blok in plaats van een GHCR-image. `client` publiceert de verplichte `CLIENT_PORT`. |
| `docker-compose.build.yml` | Verwijderd: overbodig nu `docker-compose.prod.yml` zelf bouwt. |
| `.github/workflows/docker.yml` | Bouwt alleen nog, zonder push of deploy, op PR's naar `main` en `master`. |
| `.github/workflows/ci.yml` | Draait nu ook op PR's naar `master`. |
| `Client/nginx.conf` | Alleen commentaar: Traefik is Nginx Proxy Manager geworden. |
| `README.MD` | 1.8, hoofdstuk 2 en 3.2 herschreven voor de nieuwe opzet. |

## 3. Instellingen

| | Staging | Productie |
| --- | --- | --- |
| Branch in Dokploy | `main` | `master` |
| Compose-service in Dokploy | `medisharp-staging` | `medisharp` |
| Domein | `staging.medisharp.itsmichal.dev` | `medisharp.itsmichal.dev` |
| `CLIENT_PORT` en Forward Port | `8091` | `8090` |
| `ASPNETCORE_ENVIRONMENT` | `Staging` | `Production` |

## 4. Aandachtspunten

- **Andere build:** productie bouwt opnieuw uit dezelfde code. Het is niet exact de image van staging.
- **Geen automatische rem meer:** de PR-goedkeuring op `master` is de enige. Niets controleert of de staging-deploy is gelukt.
- **Nooit los op `master` committen**, en `main` met een merge commit in `master` mergen (geen squash).
- **Rollback:** revert op `main`, daarna PR naar `master`. Zie README 2.6. Migraties worden niet teruggedraaid.
- **RAM:** twee SQL Servers gebruiken samen ongeveer 4 GB, en de builds komen daar bovenop.
- **Nu al actief:** zolang Autodeploy op `master` aan staat, deployt elke push naar `master` naar productie.
- **CONTRIBUTING.md** beschrijft nog de oude opzet (`main` = acceptatie en productie). Dat is niet aangepast.
- **Lokaal:** `CLIENT_PORT` moet in `.env.prod` staan, bijvoorbeeld `CLIENT_PORT=8080`.

## 5. Nog te doen

Dokploy
- [ ] Staging-service: branch `main`, Autodeploy aan, trigger On Push, compose path `./docker-compose.prod.yml`
- [ ] Production-service: volgens de controle al `master` met Autodeploy aan; nalopen
- [ ] `IMAGE_TAG` verwijderen en `CLIENT_PORT` zetten (8091 staging, 8090 productie)
- [ ] Domains-tab leegmaken

GitHub
- [ ] Ruleset op `master`: PR verplicht, 1 goedkeuring, geen directe of force push, geen bypass, verplichte status checks
- [ ] Verplichte status checks op `main`
- [ ] Environments `acceptance` en `production` opruimen als niets ze meer gebruikt, met `DOKPLOY_WEBHOOK_URL`, `DOKPLOY_API_KEY`, `DOKPLOY_URL` en `DOKPLOY_COMPOSE_ID`
- [ ] GHCR-packages mogen blijven of weg

Michal
- [ ] Twee proxy hosts in NPM (`http`, IP van de Dokploy-server, Let's Encrypt, Force SSL)
- [ ] Poorten 8090 en 8091 alleen bereikbaar vanaf NPM (Docker-poorten kunnen ufw omzeilen)
- [ ] Cloudflare: staging op *DNS only*

Uitrollen
- [ ] Wijzigingen nakijken en committen
- [ ] Via PR naar `main`, staging testen, dan PR `main` → `master`. Dokploy gebruikt de wijzigingen pas als ze op die branch staan

## 6. Niet getest

- De workflow heeft nog niet gedraaid in GitHub Actions.
- De images zijn niet gebouwd en de stack is niet gestart.
- Dokploy, NPM, DNS, firewall en GitHub-instellingen zijn vanaf deze computer niet bekeken.
