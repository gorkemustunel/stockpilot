# StockPilot

StockPilot, stok, satış, satın alma, iade, raporlama, workflow onayları, tahminleme ve operasyon görünürlüğü için hazırlanmış katmanlı bir ASP.NET Core ERP uygulamasıdır.

Amaç; sadece çalışan bir uygulama sunmak değil, aynı zamanda portfolyoda ve mülakatta rahat anlatılabilecek, gerçek iş akışları içeren tutarlı bir sistem göstermek.

## Bir Bakışta

- Kimlik doğrulama ve role dayalı erişim
- Canlı dashboard, KPI, insight, bildirim ve aktivite akışı
- Ürün, kategori, marka, tedarikçi, depo, stok ve stok hareketleri
- Siparişler, satın alma siparişleri ve iadeler
- Raporlar, audit, ayarlar, tahminleme ve içe aktarma merkezleri
- Swagger API, JWT, Redis cache, Hangfire ve Docker Compose desteği

## Bu Projeyi Güçlü Gösteren Noktalar

- Katmanlı mimari net şekilde ayrılmıştır.
- İş kuralları controller içinde değil, servis katmanında yönetilir.
- Dashboard, listeler, formlar ve empty state ekranları aynı görsel dili paylaşır.
- Health check, structured logging, cache invalidation, recurring job ve API desteği vardır.
- Proje, ekran görüntüsü, canlı demo ve mimari anlatım için uygundur.

## Teknoloji Yığını

- ASP.NET Core MVC
- ASP.NET Core Web API
- Entity Framework Core
- SQL Server
- Redis
- Hangfire
- SignalR
- Chart.js
- Bootstrap 5
- Razor Views
- Serilog
- Docker
- GitHub Actions

## Mimari

StockPilot katmanlı mimari ile geliştirilmiştir:

- `StockPilot.Web`: MVC arayüzü, API controller’lar, hub yapıları, view’lar, layout ve uygulama başlangıcı
- `StockPilot.Application`: DTO’lar, servisler, doğrulama ve kullanım senaryoları
- `StockPilot.Domain`: entity’ler, enum’lar, identity tipleri ve çekirdek iş kavramları
- `StockPilot.Infrastructure`: EF Core, persistence, cache, entegrasyonlar, background job’lar ve veri erişimi
- `StockPilot.Shared`: ortak sabitler, helper’lar, modeller ve sonuç tipleri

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

- **Purchase -> Stock In**: onaylanan satın alma akışları stok hareket katmanı ile stok artırır.
- **Order -> Stock Out**: sevk edilen siparişler stok hareketleri üzerinden stok düşürür.
- **Return -> Stock In / Scrap**: onaylanan iadeler stoğa geri eklenebilir veya hurdaya ayrılabilir.
- **Stock Adjustment Approval**: stok düzeltmeleri uygulanmadan önce onay sürecinden geçebilir.

## Modüller

- Kimlik doğrulama ve rol yönetimi
- Dashboard, KPI insight ve canlı güncellemeler
- Ürün, kategori, marka ve tedarikçi yönetimi
- Depo, stok ve stok hareketleri
- Sipariş, satın alma siparişi ve iadeler
- Raporlar ve export ekranları
- Forecast ve yeniden sipariş önerileri
- Audit, bildirim, ayarlar, import merkezleri ve background job’lar

## Demo Hesaplar

Local geliştirme ortamında demo kullanıcılar seed edilir.

| Kullanıcı | Rol |
| --- | --- |
| `admin` | Admin |
| `manager` | Manager |
| `warehouse` | Warehouse |
| `sales` | Sales |
| `accounting` | Accounting |

Şifreler development ortamında giriş ekranında gösterilir; bu yüzden burada açık şekilde tutulmaz.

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
2. Connection string’i environment variable veya user-secrets ile ayarlayın.
3. Web projesini repository kökünden çalıştırın:

```powershell
dotnet run --project StockPilot.Web/StockPilot.Web.csproj
```

## Environment Variables

Yaygın kullanılan değişkenler:

| Değişken | Amaç |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | SQL Server bağlantısı |
| `ASPNETCORE_ENVIRONMENT` | Ortam seçimi |
| `Serilog__MinimumLevel__Default` | Log seviyesi |
| `Serilog__WriteTo__0__Args__path` | Rolling file log yolu |
| `Redis__ConnectionString` | Redis bağlantısı |
| `Hangfire__DashboardPath` | Hangfire dashboard yolu |

Gerçek secret değerleri repoya eklemeyin.

## API Kullanımı

API katmanı `/api/v1` altında versiyonlanmıştır.

Tipik akış:

1. `/api/v1/auth/login` ile JWT alın
2. `Authorization: Bearer <token>` başlığı ile istek gönderin
3. `/api/v1/auth/refresh` ile access token yenileyin
4. `/api/v1/auth/revoke` ile token iptal edin

Swagger development ortamında açıktır ve JWT authorize desteği vardır.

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
- HTTPS, yetkilendirme, health check ve global hata yönetimi uygulamanın parçasıdır.

## Roadmap

- Forecast ve reorder önerilerini genişletmek
- UI polish ve erişilebilirlik iyileştirmelerini sürdürmek
- API kapsamını daha fazla ERP işlemiyle genişletmek
- Daha fazla operasyonel export ve zamanlanmış görev eklemek

## Lisans

Bu proje iç kullanım ve geliştirme amaçlıdır. Dağıtım modeli netleştiğinde resmi lisans bölümü eklenmelidir.
