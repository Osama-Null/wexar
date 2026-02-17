# OvensHug Production Deployment Checklist

## 🔐 Security Configuration

### Secrets Management (CRITICAL)
- [ ] **JWT Key**: Replace with a secure 256-bit key stored in environment variable or Azure Key Vault
  ```bash
  # Generate a secure key
  openssl rand -base64 32
  ```
- [ ] **Connection String**: Use environment variable `ConnectionStrings__DefaultConnection`
- [ ] **UPayments Credentials**: Store all credentials in environment variables or secrets manager
  - `Upayments__MerchantId`
  - `Upayments__Username`
  - `Upayments__Password`
  - `Upayments__ApiKey`
  - `Upayments__EncryptedApiKey`

### HTTPS & TLS
- [ ] Enforce HTTPS in production (already configured via `UseHttpsRedirection`)
- [ ] Configure valid SSL certificate (Let's Encrypt or commercial CA)
- [ ] Set HSTS header for strict transport security

### CORS Configuration
- [ ] Update `Cors:AllowedOrigins` in `appsettings.Production.json` with actual frontend domain(s)
- [ ] Remove wildcard `*` from allowed origins
- [ ] Verify only trusted origins are allowed

### Allowed Hosts
- [ ] Update `AllowedHosts` in `appsettings.Production.json` with actual domain(s)
- [ ] Remove wildcard `*`

## 🗄️ Database

### Connection & Migrations
- [ ] Configure production SQL Server connection string
- [ ] Run pending migrations before deployment:
  ```bash
  dotnet ef database update --connection "YOUR_PROD_CONNECTION_STRING"
  ```
- [ ] Verify database backup strategy is in place
- [ ] Test connection with read replica if using one

### Data Seeding
- [ ] Ensure roles and permissions are seeded (automatic on startup)
- [ ] Create initial admin/owner account
- [ ] Verify categories exist for products

## 📊 Monitoring & Logging

### Health Checks
- [x] Health endpoints configured at `/health/live` and `/health/ready`
- [ ] Configure external health monitoring (Azure Monitor, Pingdom, etc.)

### Logging
- [ ] Configure structured logging for production (Serilog, Application Insights)
- [ ] Ensure logs don't contain sensitive data (passwords, tokens)
- [ ] Set up log aggregation and alerting

### Metrics
- [ ] Consider adding Application Insights or Prometheus metrics
- [ ] Monitor rate limiting hits
- [ ] Track payment success/failure rates

## ⚡ Performance

### Rate Limiting
- [x] Rate limiting configured (100 requests/minute per IP)
- [ ] Adjust limits based on expected traffic
- [ ] Consider different limits for authenticated vs anonymous users

### Caching
- [x] Product caching enabled (5-minute cache)
- [ ] Consider Redis for distributed caching if scaling horizontally
- [ ] Configure cache invalidation strategy

### Response Caching
- [x] Response caching middleware enabled
- [ ] Verify cache headers are appropriate for each endpoint

## 🚀 Deployment

### Environment Variables
```bash
# Required environment variables
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__DefaultConnection=Server=...;Database=OvensHugDb;...
Jwt__Key=<your-secure-256-bit-key>
Upayments__MerchantId=<merchant-id>
Upayments__Username=<username>
Upayments__Password=<password>
Upayments__ApiKey=<api-key>
Upayments__EncryptedApiKey=<encrypted-api-key>
Upayments__CallbackUrl=https://api.yourdomain.com/api/v1/payments/callback
```

### Pre-Deployment
- [ ] Run all tests: `dotnet test`
- [ ] Build in Release mode: `dotnet build -c Release`
- [ ] Publish: `dotnet publish -c Release -o ./publish`

### Post-Deployment Verification
- [ ] Verify `/health/live` returns 200
- [ ] Verify `/health/ready` returns 200
- [ ] Test authentication flow (register, login)
- [ ] Test product listing (public)
- [ ] Test order creation (authenticated)
- [ ] Test payment flow (if possible in sandbox)

## 🔄 Ongoing Maintenance

### Database
- [ ] Schedule regular backups
- [ ] Monitor IdempotencyKey cleanup job (7-day retention)
- [ ] Monitor database growth

### Security
- [ ] Rotate JWT key periodically
- [ ] Review and update dependencies for security patches
- [ ] Monitor for failed login attempts

### Updates
- [ ] Plan for zero-downtime deployments
- [ ] Test migrations in staging before production

## ⚠️ Known Limitations

1. **In-Memory Cache**: Product cache is in-memory; will be lost on restart. Consider Redis for production.
2. **Background Jobs**: IdempotencyKey cleanup runs as a hosted service; ensure it's running.
3. **Payment Webhooks**: Verify UPayments can reach your callback URL.

## 📞 Support Contacts

- UPayments Support: https://developers.upayments.com/support
- Azure Support: (if using Azure)

---

**Last Updated**: December 2024
**Version**: 1.0
