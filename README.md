# Wexar - ASP.NET Core MVC E-Commerce Platform

## ⚠️ CRITICAL: FIRST TIME SETUP

**BEFORE RUNNING `dotnet build`, YOU MUST DO THIS:**

### Option 1: Use the Cleanup Script (Easiest)
```cmd
CLEAN-BUILD.bat
```

### Option 2: Manual Cleanup
```cmd
rmdir /s /q obj
rmdir /s /q bin
dotnet clean
dotnet build
```

### Why Is This Required?
The `obj/` and `bin/` folders contain corrupted Razor compilation cache. **You must delete them before building!**

---

## Quick Start

1. **Extract the archive**
2. **Run cleanup script:** `CLEAN-BUILD.bat`
3. **Update connection string** in `appsettings.json`
4. **Run migrations:**
   ```cmd
   dotnet ef migrations add InitialCreate
   dotnet ef database update
   ```
5. **Run application:**
   ```cmd
   dotnet run
   ```

---

## Demo Accounts

**Admin:** admin@wexar.com / Admin@123  
**Customer:** customer@test.com / Customer@123

---

## Common Issues

### RZ1034 Error
**Delete obj/ and bin/ folders first!**
```cmd
CLEAN-BUILD.bat
```

See `ERRORS_LOG.md` for all error patterns.

---

## Technology Stack

ASP.NET Core 8.0 MVC | EF Core | Identity | Bootstrap 5
