# IşıkPass

IşıkPass bitirme projesinin reposu.

## Web arayüzü

Öğrenci, yönetici ve admin ekranları `src/IsikPass.Web/wwwroot` içinde. Saf HTML/CSS/JS, derleme adımı yok; sayfaları API sunar, ayrı bir sunucu gerekmez. Backend'in döndürmesi gereken yanıt biçimleri [API-CONTRACT.md](API-CONTRACT.md) dosyasında.

## Backend ile çalıştırma

Gereken: .NET 10 SDK.

```bash
dotnet run --project src/IsikPass.Api
```

Tarayıcıda `http://localhost:5080` adresini aç. API web arayüzünü de sunar, bu yüzden oturum çerezi aynı adreste kalır. Development ortamında ilk çalıştırmada demo verisi eklenir. Veritabanı `src/IsikPass.Api/App_Data/isikpass.db` dosyasındadır; silersen bir sonraki çalıştırmada yeniden oluşur. Şema değiştiğinde (ör. yeni bir sürüme geçince) bu klasörü silmek gerekir.

Testler:

```bash
dotnet test
```

Backend kodu `src/IsikPass.Api` altında, özellik bazlı klasörlerle (`Features/Auth`, `Clubs`, `Events`, `Registrations`, `Payments`, `Tickets`, `Reviews`, `Admin`) düzenlendi.

### Production notları

`ASPNETCORE_ENVIRONMENT=Production` ile çalışınca HTTPS zorunludur (HSTS, HTTPS yönlendirmesi, `Secure` oturum çerezi). Reverse proxy arkasında `X-Forwarded-For` / `X-Forwarded-Proto` yalnızca aynı makinedeki proxy'den kabul edilir. Şema `EnsureCreated` ile kurulur; şema değişirse veritabanı dosyasını silmek gerekir.

### Demo hesapları

Şifre `src/IsikPass.Api/Hosting/DemoData.cs` içinde.

- Öğrenci: `ayse.demir@isik.edu.tr` (geçmiş Git atölyesine katıldı, henüz yorum yazmadı)
- Öğrenci (biletli): `burak.aydin@isik.edu.tr`
- Etkinlik yöneticisi: `can.yildiz@isik.edu.tr` (Computer Science Club)
- Yönetici (admin): `elif.kaya@isik.edu.tr`

Kapı sayfasında `IP-GAME-0001` kodu Game Jam için geçerli, `IP-ROBO-0002` başka kulübe ait olduğu için geçersiz döner.

## Özellikler

- **Öğrenci:** etkinlik arama ve kulüp filtresi, kayıt, banka havalesi ya da nakit ödeme, QR bilet, katıldığı etkinliğe puan (1–5) ve yorum.
- **Etkinlik yöneticisi:** etkinlik oluşturma ve düzenleme, ödeme onayı, katılımcı listesi, kapıda QR ile bilet kontrolü.
- **Yönetici (`admin.html`):** genel istatistikler, kullanıcı arama, yönetici hesabı açma, rol ve kulüp değiştirme, kulüp ekleme ve düzenleme, tüm etkinlikleri görme ve iptal etme, yorum moderasyonu.

### Etkinlik fotoğrafları

Etkinlik yöneticisi etkinlik formunda fotoğraf yükler (JPG, PNG ya da WebP, en fazla 5 MB); kartlarda ve etkinlik sayfasında gösterilir. Fotoğraflar `src/IsikPass.Api/App_Data/event-images` klasöründe saklanır. Demo etkinliklerin varsayılan fotoğrafları Unsplash'tan (Unsplash lisansı) alındı, kaynakları `src/IsikPass.Api/Hosting/DemoImages/CREDITS.md` dosyasında.

### Tasarım

Renkler Işık Üniversitesi'nin sitesinden: Işık mavisi `#0A118E`, parlak mavi `#373FD8` ve beyaz; turuncu sadece "az koltuk kaldı" gibi vurgularda. Fontlar Poppins ve Space Grotesk; ikisi de SIL Open Font License ile `wwwroot/fonts` içinde, dışarıdan bir şey yüklenmez.

### Dekont kontrolü

Öğrenci havale dekontu yüklediğinde sistem dekontta ödeme kodunu (ör. `IP-2026-00012`) arar ve sonucu yöneticiye rozet olarak gösterir: *Code found*, *Code not in receipt* ya da *Receipt not readable*. PDF dekontlar doğrudan okunur (PdfPig). Fotoğraf ya da taranmış dekontlar için makinede [Tesseract](https://github.com/tesseract-ocr/tesseract) kurulu olmalı (`brew install tesseract` / `apt install tesseract-ocr`); yoksa "okunamadı" olarak işaretlenir ve elle bakılır. Ödeme hiçbir zaman otomatik onaylanmaz, çünkü dekont düzenlenebilir; yönetici parayı yine banka hesabında kontrol eder. OCR programı `IsikPass:OcrCommand` ayarıyla değiştirilebilir, boş bırakılırsa kapanır.
