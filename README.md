# Multi-Tenant SaaS Store - Backend

ASP.NET Core 10 Web API with PostgreSQL.

Frontend repo: [multi-tenant-saas-front](https://github.com/Ahmedmousa20/multi-tenant-saas-front)

## Stack

- ASP.NET Core 10, C#
- PostgreSQL, EF Core 10 (Npgsql), code-first migrations
- EFCore.NamingConventions (snake_case tables and columns)
- ASP.NET Core Identity
- JWT with RSA keys, HttpOnly cookies, refresh tokens
- AutoMapper
- Rate limiting, memory cache
- Swagger

## Projects

    mtsaas-core            entities, DTOs, filter params, exceptions
    mtsaas.infrastructure  DbContext, EF configurations, repositories, migrations
    mtsaas.application     services, auth, tenancy, file upload, mapping
    mtsaas-api             controllers, middlewares, Program.cs

A request goes controller -> service -> repository. Controllers don't have logic,
and services don't use the DbContext directly.

## Generics

### Entities

    EntityBase             Id
    TransactionEntityBase  Id, CreatedAt, UpdatedAt, CreatedBy, UpdatedBy, RowVersion
    TenantEntityBase       the same plus TenantId

Any entity that extends `TenantEntityBase` gets the tenant filter and the audit fields automatically.

### GenericRepository<TEntity>

Basic CRUD, `FindByCondition`, `GetPagedAsync` (filter, sort, page and includes, all done in SQL)
and transactions (`BeginTransactionAsync`, `CommitAsync`, `RollbackAsync`).

### GenericService<TEntity, TDto, TRepository, TFilter>

Paging, lookup, get by id, add and update. Every module service inherits it and only overrides
what's different. The main virtual methods are:

- `ValidateEntityForCreation` / `ValidateEntityForUpdate`
- `BuildFilter`
- `GetLookupFilter`
- `GetPagingIncludes`
- `ConvertToDto` / `ConvertToEntity`

The default `BuildFilter` goes over the filter DTO with reflection. Any property that has a value
and has the same name as an entity property becomes a condition: `Contains` for strings and `==`
for everything else. It's built with expression trees, so EF turns it into SQL.

### GenericBaseController<TEntity, TDto, TService, TFilter>

Gives the endpoints `POST GetWithPaging`, `GET lookup`, `GET`, `GET {id}`, `POST` and `PUT`.
Every response is wrapped in `ApiResponse<T>`.

```csharp
[Authorize(Roles = UserRoles.Merchant)]
[Route("api/categories")]
public class CategoriesController
    : GenericBaseController<Category, CategoryModel, ICategoryService, CategoryFilterParams>
{
    public CategoriesController(ICategoryService service) : base(service) { }
}
```

## Multi-tenancy

- `TenantResolutionMiddleware` gets the tenant from the subdomain.
- In `ApplicationDBContext`, every entity that implements `ITenantEntity` gets
  `HasQueryFilter(e => e.TenantId == CurrentTenantId)`. This is applied with a generic method
  called through reflection, so new entities don't need any extra code.
- `SaveChangesAsync` sets the TenantId and the audit fields, and blocks changes to rows
  that belong to another tenant.

## Security

- JWT signed with RSA keys, sent in HttpOnly cookies
- Refresh tokens, and the security stamp is checked after a password change
- Roles: PlatformOwner and Merchant
- `xmin` row version for concurrency
- Rate limit on placing orders (per IP and store)
- Uploaded images are checked by their file signature, not only the extension

## Run

You need the .NET 10 SDK, PostgreSQL and `dotnet-ef`.
Set the connection string and the platform owner login in `mtsaas-api/appsettings.Development.json`.

Configuration is read from `appsettings.json` (shared values) and then from `appsettings.{Environment}.json`,
which overrides it. The environment comes from `ASPNETCORE_ENVIRONMENT`:

- `Development` (set by `Properties/launchSettings.json`, so `dotnet run` and Visual Studio use it): `appsettings.Development.json`, domain `localhost`
- `Production` (the default when the variable is not set, e.g. on the server): `appsettings.Production.json`, domain `mosatec.com`

Do not commit production secrets (connection string, CAPTCHA secret, owner password) to `appsettings.Production.json`:
set them on the server as environment variables, which override the files, e.g.
`ConnectionStrings__myConnection`, `Captcha__SecretKey`, `PlatformOwner__Password`.

    dotnet ef migrations add InitialCreate --project mtsaas.infrastructure --startup-project mtsaas-api
    dotnet ef database update --project mtsaas.infrastructure --startup-project mtsaas-api
    dotnet run --project mtsaas-api

The API runs on http://localhost:5003. The JWT keys are created in `mtsaas-api/Keys/` on the first run.
