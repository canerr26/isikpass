# IşıkPass

IşıkPass bitirme projesinin reposu.

## Web arayüzü

Öğrenci ekranları ve kapı tarama sayfası `src/IsikPass.Web/wwwroot` içinde. Saf HTML/CSS/JS, derleme adımı yok. Backend'in döndürmesi gereken yanıt biçimleri [API-CONTRACT.md](API-CONTRACT.md) dosyasında.

## Backend ile çalıştırma

Gereken: .NET 10 SDK.

```bash
dotnet run --project src/IsikPass.Api
```

Tarayıcıda `http://localhost:5080` adresini aç. API web arayüzünü de sunar, bu yüzden oturum çerezi aynı adreste kalır. Development ortamında ilk çalıştırmada demo verisi eklenir. Veritabanı `src/IsikPass.Api/App_Data/isikpass.db` dosyasındadır; silersen bir sonraki çalıştırmada yeniden oluşur.

Testler:

```bash
dotnet test
```

Backend kodu `src/IsikPass.Api` altında, özellik bazlı klasörlerle (`Features/Auth`, `Events`, `Registrations`, `Payments`, `Tickets`) düzenlendi.

### Production notları

`ASPNETCORE_ENVIRONMENT=Production` ile çalışınca HTTPS zorunludur (HSTS, HTTPS yönlendirmesi, `Secure` oturum çerezi). Reverse proxy arkasında `X-Forwarded-For` / `X-Forwarded-Proto` yalnızca aynı makinedeki proxy'den kabul edilir. Şema `EnsureCreated` ile kurulur; şema değişirse veritabanı dosyasını silmek gerekir.

## Mock modda çalıştırma (backend gerekmez)

Önce `js/config.js` içinde `USE_MOCK: true` yap.

```bash
cd src/IsikPass.Web/wwwroot
python -m http.server 8081
```

Tarayıcıda `http://localhost:8081` adresini aç. Python yoksa aynı klasörde `npx serve -l 8081` de çalışır.

### Demo hesapları

Şifre: `Demo1234`

- Öğrenci: `ayse.demir@isik.edu.tr`
- Öğrenci (biletli): `burak.aydin@isik.edu.tr`
- Etkinlik yöneticisi: `can.yildiz@isik.edu.tr`

Kapı sayfasında `IP-GAME-0001` kodu Game Jam için geçerli, `IP-ROBO-0002` başka kulübe ait olduğu için geçersiz döner.

### USE_MOCK ayarı

`src/IsikPass.Web/wwwroot/js/config.js` içindeki `USE_MOCK` ayarı:

- `true`: Sunucu gerekmez. Veriler tarayıcının localStorage'ında tutulur. Sıfırlamak için konsolda `MockApi._reset()` çalıştırıp sayfayı yenile.
- `false`: Sayfalar gerçek backend'in `/api` uç noktalarını çağırır.
