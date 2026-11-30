# 🛒 E-Store — Backend API

RESTful Web API for an e-commerce application, built with **ASP.NET Core**, **Entity Framework Core**, and **SQL Server**. It handles authentication, products, orders, and payment.

🔗 **Live API:** https://estoree.runasp.net
🔗 **Frontend repo:** https://github.com/Ibra7im3del/Ecommerce-Frontend
🔗 **Live demo:** https://e-store-psi-five.vercel.app

## ✨ Features

- JWT authentication
- Role-based authorization (Admin / User)
- RESTful endpoints for products, cart, and orders
- Payment integration with Paymob (card) and cash on delivery
- Entity Framework Core with SQL Server
- CORS configured for the React frontend

## 🛠️ Tech Stack

- C#, .NET, ASP.NET Core Web API
- Entity Framework Core
- SQL Server
- JWT Bearer authentication
- Paymob payment gateway
- Hosted on MonsterASP.NET

## 🚀 Getting Started

### Prerequisites
- [.NET SDK](https://dotnet.microsoft.com/download)
- SQL Server (or LocalDB)

### Setup

```bash
# 1. Clone the repo
git clone https://github.com/Ibra7im3del/Ecommerce-Backend.git
cd Ecommerce-Backend

# 2. Configure appsettings.json (placeholders shown)
```

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "YOUR_CONNECTION_STRING"
  },
  "Jwt": {
    "Key": "YOUR_LONG_RANDOM_SECRET_KEY",
    "Issuer": "YOUR_ISSUER",
    "Audience": "YOUR_AUDIENCE"
  },
  "Paymob": {
    "ApiKey": "YOUR_PAYMOB_API_KEY",
    "IntegrationId": "YOUR_INTEGRATION_ID",
    "IframeId": "YOUR_IFRAME_ID",
    "HmacSecret": "YOUR_HMAC_SECRET"
  }
}
```

```bash
# 3. Apply migrations
dotnet ef database update

# 4. Run
dotnet run
```

> ⚠️ Never commit real secrets. Use `dotnet user-secrets` or environment variables for local development and server settings in production.

> Adjust the config section names above to match your actual `appsettings.json`.

## 🔐 Authentication

Protected endpoints require a JWT in the header:

```
Authorization: Bearer <your_token>
```

## 📚 API Documentation

Swagger UI: `/swagger` (once enabled on the server).

## 👤 Author

**Ibrahim Adel** — Full-Stack .NET Developer
[GitHub](https://github.com/Ibra7im3del) · [LinkedIn](https://linkedin.com/in/ibra7imadel)
