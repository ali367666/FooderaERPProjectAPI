# Integra ERP — mərkəzi server (VPS)

Ubuntu 22.04 / 24.04, ən azı 2 nüvə, 4 GB RAM. Domenin `panel` A yazısı serverin IP ünvanına baxmalıdır
(https sertifikatı yalnız bundan sonra verilir).

## Quraşdırma (bir dəfə)

Öz kompüterinizdə, repo qovluğunda:

```powershell
.\deploy\cloud\send.ps1 -Server <IP> -FirstTime
```

Server parolunu `ssh` özü soruşur (bir neçə dəfə). Skript domen, superadmin və e-poçt məlumatını soruşur.
Gizli lisenziya açarı serverdə yalnız ayar faylında qalır: `/opt/foodera/config/appsettings.Local.json`.

## Yeniləmə

Dəyişiklikləri commit edin, sonra:

```powershell
.\deploy\cloud\send.ps1 -Server <IP>
```

Yeniləmədən əvvəl avtomatik ehtiyat nüsxə alınır.

## Ehtiyat nüsxə

Hər gün 03:00-da `/opt/foodera/backups` (bazanın son 14 nüsxəsi, fayl və şəkillərin son 3 günü). **Onlar serverin özündədir**: həftədə bir kompüterinizə köçürün.
Nüsxələr şifrəli deyil və içində gizli açar var.

```powershell
scp "root@<IP>:/opt/foodera/backups/*" C:\foodera-nusxeler\
```

Bazanı qaytarmaq (serverdə):

```bash
cd /opt/foodera/src/deploy/cloud
dc="docker compose --env-file /opt/foodera/.env -f docker-compose.yml"
$dc stop api
$dc exec -T db pg_restore -U postgres -d foodera --clean --if-exists < /opt/foodera/backups/foodera-TARIX.dump
$dc start api
```

## Restoran yeniləmələri

`deploy/local/publish-update.ps1` ilə imzalanmış üç faylı `/opt/foodera/data/releases` qovluğuna köçürün.

## Yoxlamaq

```bash
docker ps
docker logs --tail 100 foodera-api-1
```
