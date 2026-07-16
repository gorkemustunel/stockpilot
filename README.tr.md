# StockPilot

StockPilot, depo, sipariş, iade ve stok operasyonlarını yöneten katmanlı bir ASP.NET Core MVC uygulamasıdır. Günlük ERP akışlarını sade, anlaşılır ve bakım kolaylığı sağlayacak bir yapıda toplamayı hedefler.

## Temel Modüller

- Kimlik doğrulama ve role bazlı erişim
- Dashboard ve operasyon özeti
- Ürünler, kategoriler, markalar ve tedarikçiler
- Depolar, stoklar ve stok hareketleri
- Satış siparişleri ve iadeler
- Raporlar
- Bildirim, workflow ve onay desteği

## Kullanılan Teknolojiler

- ASP.NET Core MVC
- Entity Framework Core
- SQL Server
- Bootstrap 5
- Razor Views
- Docker
- GitHub Actions

## Mimari Katmanlar

StockPilot katmanlı mimari ile geliştirilmiştir:

- **StockPilot.Web**: MVC kullanıcı arayüzü, controller, view, layout ve web başlangıcı
- **StockPilot.Application**: uygulama servisleri, DTO’lar, doğrulama ve kullanım senaryoları
- **StockPilot.Domain**: entity’ler, enum’lar ve çekirdek iş kavramları
- **StockPilot.Infrastructure**: EF Core, persistence, entegrasyonlar ve veri erişimi
- **StockPilot.Shared**: ortak modeller, sonuç tipleri ve paylaşılan abstractions

## Ana İş Akışları

- **Purchase -> Stock In**: satın alma işlemleri stok hareket katmanı üzerinden stok artırabilir
- **Order -> Stock Out**: sevk edilen siparişler stok hareketleri üzerinden stok düşürür
- **Return -> Stock In / Scrap**: iadeler, akışa göre stok geri ekleme veya hurdaya ayırma olarak yönetilebilir
- **Stock Adjustment Approval**: stok düzeltmeleri uygulanmadan önce onay sürecinden geçebilir

## Kurulum

### Docker ile

1. `.env.example` dosyasını `.env` olarak kopyalayın ve yerel değerleri girin.
2. Repository kökünde stack’i başlatın:

```powershell
docker compose up -d
```

3. Şu adresleri açın:

- `http://localhost:5099`
- `http://localhost:5099/health`

### Local Kurulum

1. SQL Server Express veya uyumlu bir SQL Server instance’ının çalıştığından emin olun.
2. Yerel connection string’i environment üzerinden veya appsettings override ile ayarlayın.
3. Web projesini repository kökünden çalıştırın:

```powershell
dotnet run --project StockPilot.Web/StockPilot.Web.csproj
```

## Test Çalıştırma

Repository kökünde:

```powershell
dotnet build StockPilot.sln
dotnet test StockPilot.sln --no-build
```

## Varsayılan Roller

- Admin
- Manager
- Warehouse
- Sales
- Accounting

## Ekran Görselleri

### Dashboard

_Dashboard ekran görüntüsü için placeholder_

### Products

_Products ekran görüntüsü için placeholder_

### Orders

_Orders ekran görüntüsü için placeholder_

### Reports

_Reports ekran görüntüsü için placeholder_

## Roadmap

- Workflow tabanlı onay akışlarını genişletmek
- Raporlama yeteneklerini geliştirmek
- Daha fazla operasyonel export ve import aracı eklemek
- UI polish ve erişilebilirlik iyileştirmelerini sürdürmek

## Lisans

Bu proje iç kullanım ve geliştirme amaçlıdır. Dağıtım modeli netleştiğinde resmi lisans bölümü eklenmelidir.
