# StockPilot

StockPilot, depo, sipariş, iade, satın alma, raporlama, workflow ve stok operasyonlarını yöneten katmanlı bir ASP.NET Core MVC ERP uygulamasıdır.

Amacı; günlük operasyonları sade, okunabilir ve bakımı kolay bir yapıda sunmaktır.

## Öne Çıkanlar

- Role bazlı kimlik doğrulama ve yetkilendirme
- Gerçek zamanlı dashboard, insight, bildirim ve aktivite akışı
- Ürün, kategori, marka, tedarikçi, depo, stok ve stok hareketleri
- Satış siparişleri, satın alma siparişleri ve iadeler
- Raporlar, audit, workflow, forecast ve health check desteği
- Docker, Redis, Hangfire, Swagger ve API katmanı

## Kullanılan Teknolojiler

- ASP.NET Core MVC
- ASP.NET Core Web API
- Entity Framework Core
- SQL Server
- Redis
- Hangfire
- SignalR
- Bootstrap 5
- Chart.js
- Razor Views
- Serilog
- Docker
- GitHub Actions

## Mimari

StockPilot katmanlı mimari ile geliştirilmiştir:

- `StockPilot.Web`: MVC arayüzü, API controller’lar, view’lar, hub yapıları, layout ve uygulama başlangıcı
- `StockPilot.Application`: servisler, DTO’lar, doğrulama ve kullanım senaryoları
- `StockPilot.Domain`: entity’ler, enum’lar, identity tipleri ve çekirdek iş kavramları
- `StockPilot.Infrastructure`: EF Core, persistence, cache, entegrasyonlar, background job’lar ve veri erişimi
- `StockPilot.Shared`: ortak sabitler, modeller, helper’lar ve sonuç tipleri

```mermaid
flowchart LR
    Web["StockPilot.Web"]
    App["StockPilot.Application"]
    Domain["StockPilot.Domain"]
    Infra["StockPilot.Infrastructure"]
    Shared["StockPilot.Shared"]
    Sql["SQL Server"]
    Redis["Redis"]
    Hangfire["Hangfire"]
    SignalR["SignalR"]
    Api["External API Clients"]

    Web --> App
    Web --> Infra
    Web --> Shared
    App --> Domain
    App --> Shared
    Infra --> Domain
    Infra --> Shared
    Infra --> Sql
    Infra --> Redis
    Infra --> Hangfire
    Web --> SignalR
    Infra --> Api
```

## Ana İş Akışları

- **Purchase -> Stock In**: onaylanan satın alma akışları stok hareket katmanı ile stok artırır
- **Order -> Stock Out**: sevk edilen siparişler stok hareketleri üzerinden stok düşürür
- **Return -> Stock In / Scrap**: onaylanan iadeler stoğa geri eklenebilir veya hurdaya ayrılabilir
- **Stock Adjustment Approval**: stok düzeltmeleri uygulanmadan önce onay sürecinden geçebilir

## Modüller

- Kimlik doğrulama ve rol yönetimi
- Dashboard ve KPI insight alanı
- Ürün, kategori, marka ve tedarikçi yönetimi
- Depo, stok ve stok hareketleri
- Sipariş ve satın alma siparişleri
- İade ve workflow onayları
- Raporlar ve export ekranları
- Audit, bildirim, ayarlar, forecast ve import merkezleri

## Kurulum

### Docker ile

1. `.env.example` dosyasını `.env` olarak kopyalayın.
2. Repository kökünde stack’i başlatın:

```powershell
docker compose up -d
```

3. Şu adresleri açın:

- `http://localhost:5099`
- `http://localhost:5099/health`

### Local Kurulum

1. SQL Server Express veya uyumlu bir SQL Server instance’ının çalıştığından emin olun.
2. Yerel connection string’i environment variable veya user-secrets ile ayarlayın.
3. Web projesini repository kökünden çalıştırın:

```powershell
dotnet run --project StockPilot.Web/StockPilot.Web.csproj
```

## Environment Variables

Yaygın kullanılan değişkenler:

- `ConnectionStrings__DefaultConnection`
- `ASPNETCORE_ENVIRONMENT`
- `Serilog__MinimumLevel__Default`
- `Serilog__WriteTo__0__Args__path`
- `Redis__ConnectionString`
- `Hangfire__DashboardPath`

Gerçek secret değerleri repoya eklemeyin.

## Demo Hesaplar

Development ortamında demo kullanıcılar seed edilir:

- Admin
- Manager
- Warehouse
- Sales
- Accounting

Giriş ekranı demo kullanıcı bilgilerini gösterir.

## API Kullanımı

API katmanı `/api/v1` altında versiyonlanmıştır.

Tipik akış:

1. `/api/v1/auth/login` ile JWT alın
2. `Authorization: Bearer <token>` başlığı ile istek gönderin
3. `/api/v1/auth/refresh` ile token yenileyin
4. `/api/v1/auth/revoke` ile oturumu sonlandırın

### Swagger

- Swagger development ortamında kullanılabilir.
- JWT authorize butonu ile korumalı endpoint’ler test edilebilir.
- API hataları `ProblemDetails` formatında döner.

## Test Çalıştırma

Repository kökünde:

```powershell
dotnet build StockPilot.sln
dotnet test StockPilot.sln --no-build
```

## Ekran Görüntüleri

### Login

_Login ekran görüntüsü için placeholder_

### Dashboard

_Dashboard ekran görüntüsü için placeholder_

### Products

_Products ekran görüntüsü için placeholder_

### Purchase Orders

_Purchase Orders ekran görüntüsü için placeholder_

### Workflow Approval

_Workflow Approval ekran görüntüsü için placeholder_

### Reports

_Reports ekran görüntüsü için placeholder_

### Forecast

_Forecast ekran görüntüsü için placeholder_

### Swagger

_Swagger ekran görüntüsü için placeholder_

### Hangfire

_Hangfire ekran görüntüsü için placeholder_

## Demo Script

Kısa demo akışı için [`docs/demo-script.md`](docs/demo-script.md) dosyasına bakın.

## Proje Yapısı

- `StockPilot.Web`
- `StockPilot.Application`
- `StockPilot.Domain`
- `StockPilot.Infrastructure`
- `StockPilot.Shared`
- `StockPilot.Tests`

## Güvenlik Notları

- Parola, token ve connection string repoya eklenmez.
- Production secret’lar environment variable veya secret store üzerinden sağlanır.
- HTTPS, yetkilendirme ve global hata yönetimi uygulamanın parçasıdır.

## Roadmap

- Forecast ve reorder içgörülerini genişletmek
- UI polish ve erişilebilirlik iyileştirmelerini sürdürmek
- API kapsamını daha fazla ERP işlemiyle genişletmek
- Daha fazla operasyonel export ve zamanlanmış görev eklemek

## Lisans

Bu proje iç kullanım ve geliştirme amaçlıdır. Dağıtım modeli netleştiğinde resmi lisans bölümü eklenmelidir.
