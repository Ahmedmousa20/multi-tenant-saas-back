# multi-tenant-saas — backend

.NET 10 Web API + PostgreSQL. Same layering as `scega-admin-backend`:

| Project | Namespace | Contains |
|---|---|---|
| `mtsaas-api` | `WebApi` | Controllers, middlewares, `Program.cs` |
| `mtsaas.application` | `Services` | Generic service, services per module, auth, mapping, DI registration |
| `mtsaas.infrastructure` | `Infrastructure` | `ApplicationDBContext`, EF configuration, repositories, migrations |
| `mtsaas-core` | `Core` | Entities, models (DTOs), filter params, exceptions |

Request cycle: **controller → service → repository**. Controllers hold no logic, services never touch the `DbContext`.

## Status of this delivery (Phases 1 to 4)

This code was written without a .NET SDK at hand: **it has not been compiled or run yet**, and no migration
is generated. The first three commands below do both. If `dotnet build` reports errors, send them back.

Migrations: Phase 4 added no table and no column. If nothing was generated on your machine yet, one
`InitialCreate` migration covers everything. If `InitialCreate` exists from Phase 1 / 2 only, add the Phase 3
tables (`categories`, `products`, `product_images`, `orders`, `order_lines`) with a second migration:

```bash
dotnet ef migrations add MerchantTables --project mtsaas.infrastructure --startup-project mtsaas-api
dotnet ef database update --project mtsaas.infrastructure --startup-project mtsaas-api
```

## Run

Requirements: .NET SDK 10.0.301, PostgreSQL, `dotnet-ef` 10 (`dotnet tool install --global dotnet-ef`).

```bash
cd back
dotnet build

# 1) create the database objects (migrations only — no SQL scripts, no EnsureCreated)
dotnet ef migrations add InitialCreate --project mtsaas.infrastructure --startup-project mtsaas-api --output-dir Migrations
dotnet ef database update --project mtsaas.infrastructure --startup-project mtsaas-api

# 2) start the API on http://localhost:5003
dotnet run --project mtsaas-api
```

Check the generated migration before applying it:

- every table and column is lowercase `snake_case` (`tenants`, `brand_name`, `users`, `normalized_user_name`, ...)
- `CreateTable("tenants")` has **no** `xmin` column (the concurrency token uses the PostgreSQL system column)
- the two roles (`PlatformOwner`, `Merchant`) are inserted

On first start the API creates the platform owner account from `PlatformOwner:UserName` / `PlatformOwner:Password`
(skipped when an owner already exists) and generates the JWT key pair in `mtsaas-api/Keys/`.

## Configuration

| Key | Meaning |
|---|---|
| `ConnectionStrings:myConnection` | PostgreSQL connection string |
| `Tenancy:BaseDomain` | `localhost` in development; the real domain in production. Tenants live at `{subdomain}.{BaseDomain}` |
| `Tenancy:PlatformSubdomain` | Subdomain of the platform owner area (`admin`) |
| `PlatformOwner:UserName` / `Password` | Credentials of the seeded owner. Password: at least 8 characters with a digit |
| `App:TimeZone` | The time zone of "today" (today's orders, report days, overdue subscriptions). Default `Africa/Cairo` |
| `Uploads:RootPath` | Folder of the product images, one sub folder per tenant. Relative to the application folder, or absolute. Use a persistent path in production and include it in the backups |
| `Uploads:MaxFileSizeMb` | Largest accepted image (default 5) |
| `RateLimiting:PublicOrders:PermitLimit` / `WindowMinutes` | Orders accepted from one client address on one store in the window (default 10 orders in 10 minutes) |
| `JWT:KeysPath` | Folder of `private_key.pem` / `public_key.pem`. Use a persistent absolute path in production, otherwise every redeploy logs everybody out |

`appsettings.Development.json` holds local development values only. In production set the secrets through environment
variables (`ConnectionStrings__myConnection`, `PlatformOwner__Password`, ...), not in files.

## How the tenant is resolved

`TenantResolutionMiddleware` reads the request host:

| Host | Result |
|---|---|
| `admin.localhost` | platform owner area |
| `brand1.localhost` | the tenant whose `subdomain` is `brand1` |
| anything else | `404 STORE_NOT_FOUND` for every `/api` call |

Browsers resolve `*.localhost` to `127.0.0.1` by themselves, so no hosts-file change is needed.
(If a tool does not resolve it, add `127.0.0.1 admin.localhost brand1.localhost` to the hosts file.)

Isolation is enforced in `ApplicationDBContext`, not in the queries: every entity that implements `ITenantEntity`
gets a global filter on `tenant_id`, `tenant_id` is filled on insert, and an update or delete of a row that belongs
to another tenant is rejected.

## Test Phase 1

Swagger: <http://admin.localhost:5003/swagger>. JSON is `snake_case` in both directions.

1. `GET http://admin.localhost:5003/api/store` → `{"data":{"host_type":"platform","brand_name":null,"is_active":true},"error":null}`
2. `GET http://localhost:5003/api/store` → `404`, `error.message_key = "STORE_NOT_FOUND"`
3. `POST http://admin.localhost:5003/api/auth/login` with `{"user_name":"owner","password":"Owner12345"}` →
   `data.is_authenticated = true`, and four cookies `mtsaas_*` are set for the host `admin.localhost`
4. Same login with a wrong password → `401`, `AUTH_INVALID_CREDENTIALS`
5. `POST /api/auth/change-credentials` with `{"current_password":"Owner12345","new_password":"NewPass123"}` → `200`;
   without the cookies → `401`, `AUTH_ACCESS_DENIED`
## Test Phase 2 (tenants)

All calls are made on the platform host while logged in as the owner. The screen for the same steps is
`http://admin.localhost:4200/tenants` (see `front/README.md`).

1. `POST /api/tenants` → creates the tenant and its merchant account in one transaction:

   ```json
   {
     "brand_name": "Brand One", "subdomain": "brand1", "is_active": true,
     "monthly_fee": 300, "paid_until": "2027-01-01",
     "merchant_user_name": "brand1.owner", "merchant_password": "Secret123"
   }
   ```

   - same subdomain again → `409 TENANT_SUBDOMAIN_EXISTS`; subdomain `admin` → `400 TENANT_SUBDOMAIN_RESERVED`
   - a password without a digit → `400 AUTH_WEAK_PASSWORD`, and no tenant row is left behind
2. `POST /api/tenants/GetWithPaging?page_number=1&page_size=10` with body `{}` → the list, every row has `is_overdue`.
   Body `{"is_overdue": true}` → only the tenants whose `paid_until` is empty or before today (Cairo time)
3. `PUT /api/tenants` with the object returned by step 1 (it must contain `id` and `row_version`) → saved;
   sending an old `row_version` → `409 RECORD_MODIFIED_BY_ANOTHER_USER`
4. `GET http://brand1.localhost:5003/api/store` → `host_type = "tenant"`, `brand_name = "Brand One"`, `is_active = true`
5. Merchant login: `POST http://brand1.localhost:5003/api/auth/login` with the merchant account → `200`.
   The same account on `admin.localhost` and the owner account on `brand1.localhost` → `401 AUTH_INVALID_CREDENTIALS`
6. `PUT /api/tenants/{id}/status` with `{"is_active": false}`, then:
   - merchant login on `brand1.localhost` → `403 SUBSCRIPTION_SUSPENDED`
   - `GET http://brand1.localhost:5003/api/store` → `is_active = false`
   - `{"is_active": true}` restores everything; no data was deleted
7. A merchant cookie on `/api/tenants` → `401` (the token belongs to another host), and `GET http://brand2.localhost:5003/api/store` → `404 STORE_NOT_FOUND`

## Test Phase 3 (merchant area)

All calls are made on a store host (`http://brand1.localhost:5003`) while logged in with the merchant account
created in Phase 2. The screens for the same steps are under `http://brand1.localhost:4200/admin` (see `front/README.md`).

End points (all of them: role `Merchant`, and only the rows of the current tenant):

| End point | Use |
|---|---|
| `POST /api/categories/GetWithPaging`, `GET /api/categories`, `GET /api/categories/{id}`, `POST`, `PUT /api/categories` | categories |
| `GET /api/categories/lookup` | active categories only (`id`, `name`) |
| `POST /api/fileupload/Upload` | saves one image, returns `file_name` and `url` |
| `POST /api/products/GetWithPaging`, `GET /api/products/{id}`, `POST`, `PUT /api/products` | products (the only end points that return `stock_quantity`) |
| `POST /api/orders/GetWithPaging`, `GET /api/orders/{id}` | orders list (`today_only`, `status`, `date_from`, `date_to`, ...) and details |
| `PUT /api/orders/{id}/status` | status change with the stock rules |
| `GET /api/orders/dashboard` | `today_orders_count` |
| `POST /api/orders/report` | `orders_count` for `date_from`, `date_to`, `category_id` (all optional) |
| `POST /api/auth/change-credentials` | the merchant changes the user name / password (from Phase 1) |

1. Categories: `POST /api/categories` with `{"name": "Perfumes", "is_active": true}` twice (two categories), then
   `PUT` the second one with `"is_active": false` (send back `id` and `row_version`).
   `GET /api/categories/lookup` → only the active one.
2. Image: `POST /api/fileupload/Upload` with `{"name": "a.png", "mime_type": "image/png", "stream": "<base64>"}`
   → `file_name`, `url`. Open the `url` on the same host: the image is served. A file appears in `uploads/{tenant_id}/`.
   - a text file sent as `image/png` → `400 FILE_TYPE_NOT_ALLOWED` (the content is checked, not only the declared type)
3. Product: `POST /api/products`

   ```json
   {
     "name": "Oud 100 ml", "description": null, "price": 450, "category_id": 1,
     "stock_quantity": 12, "is_active": true, "images": [{ "file_name": "<file_name from step 2>" }]
   }
   ```

   - `category_id` of the inactive category → `400 PRODUCT_CATEGORY_INACTIVE`
   - a `file_name` that was not uploaded by this tenant → `400 PRODUCT_IMAGE_NOT_FOUND`
   - `PUT` with `"images": []` → the image row is deleted and the file is removed from the disk
4. Orders are placed from the storefront (Phase 4). Until then insert one by hand (use your tenant id and product id):

   ```sql
   with o as (
     insert into orders (tenant_id, order_number, customer_name, phone, governorate, city, address, status, total_amount, stock_deducted, created_at)
     values (1, 1, 'Test Customer', '01000000000', 'Cairo', 'Nasr City', '12 Test St', 'new', 900, false, now())
     returning id
   )
   insert into order_lines (tenant_id, order_id, product_id, product_name, unit_price, quantity, created_at)
   select 1, o.id, 1, 'Oud 100 ml', 450, 2, now() from o;
   ```

5. `POST /api/orders/GetWithPaging?page_number=1&page_size=10` with `{}` → the order with its `lines`;
   with `{"today_only": true}` → today's orders (day of `App:TimeZone`). `GET /api/orders/dashboard` → `today_orders_count = 1`
6. Status and stock (`PUT /api/orders/{id}/status`, body `{"status": "..."}`; check `stock_quantity` with `GET /api/products/{id}`):

   | Step | Result |
   |---|---|
   | `confirmed`, then `shipped` | status changes, stock stays 12 |
   | `delivered` | stock becomes 10 |
   | `delivered` again | nothing changes (still 10) |
   | `shipped` | `400 ORDER_DELIVERED_STATUS_LOCKED` |
   | `returned` | stock is back to 12 |
   | `cancelled`, `new`, ... | free again, stock stays 12 |
   | `xyz` | `400 ORDER_INVALID_STATUS` |

7. `POST /api/orders/report` with `{"date_from": "2026-12-01", "date_to": "2026-12-31", "category_id": 1}` → `orders_count`.
   `date_from` after `date_to` → `400 ORDER_REPORT_INVALID_RANGE`
8. Isolation: create a second tenant, log in on its host and call `GET /api/products/1`, `PUT /api/orders/1/status`
   with the ids of the first tenant → `404 RESOURCE_NOT_FOUND`. `POST /api/orders` is not an end point (`404` / `405`): the merchant does not create orders.
9. On `admin.localhost` with the owner account: `GET /api/products` → `403`.

## Test Phase 4 (public storefront)

No login. All calls are made on a store host (`http://brand1.localhost:5003`). The pages for the same steps are
`http://brand1.localhost:4200` (see `front/README.md`).

| End point | Use |
|---|---|
| `POST /api/store/products/GetWithPaging?page_number=1&page_size=12` | active products in active categories, newest first. Body: `{}` or `{"category_id": 1}` |
| `GET /api/store/products/{id}` | one product (hidden or unknown → `404`) |
| `GET /api/store/categories` | active categories (`id`, `name`) |
| `POST /api/store/orders` | places an order (rate limited) |
| `GET /p/{id}` | the HTML page of the product with its Open Graph tags (not under `/api`) |

1. Listing: only active products of active categories come back, and **no response contains `stock_quantity`**
   (the public DTO `StoreProductModel` does not have it). Deactivate a product or its category in the merchant
   area → it disappears from the listing and `GET /api/store/products/{id}` answers `404`.
2. Order: `POST /api/store/orders`

   ```json
   {
     "product_id": 1, "quantity": 2, "customer_name": "Test Customer", "phone": "01012345678",
     "governorate": "القاهرة", "city": "Nasr City", "address": "12 Test Street", "notes": null
   }
   ```

   → `order_number` (1, 2, 3 ... per store), `product_name`, `quantity`, `unit_price`, `total_amount`.
   The order appears in the merchant area (`/admin/orders`, "Today" tab) with status `new`; the stock does not
   change until the merchant marks it as delivered.
   - `"phone": "123"` → `400 ORDER_INVALID_PHONE`; `"٠١٠ ١٢٣٤ ٥٦٧٨"` and `"+201012345678"` are accepted and stored as `01012345678`
   - a governorate that is not in the list (`Core/Constants/EgyptGovernorates.cs`) → `400 ORDER_INVALID_GOVERNORATE`
   - `"quantity": 0`, a missing name or address → `400 VALIDATION_FAILED`
   - a hidden product → `400 STORE_PRODUCT_NOT_AVAILABLE`
   - change the product name or price afterwards → the order keeps the old `product_name` / `unit_price`
3. Rate limit: send the order 11 times within 10 minutes → the 11th answers `429 TOO_MANY_REQUESTS`.
   The other end points are not limited.
4. Suspended store: `PUT /api/tenants/{id}/status` with `{"is_active": false}` (as the owner), then on the store
   host every `/api/store/...` call (the order included) answers `403 STORE_UNAVAILABLE`, and `GET /api/store`
   says `is_active = false` (the front end shows the neutral "store unavailable" page). Nothing is deleted.
5. Link preview: `curl http://brand1.localhost:5003/p/1` → the HTML contains `og:title` (product name),
   `og:description` (price + description), `og:image` (full address of the main image), `og:url`,
   `product:price:amount`. An unknown product → the page without these tags.
   In development (no Angular build in `wwwroot`) this address returns a small page that has only the tags.
   On the real domain check it with the Facebook Sharing Debugger; Facebook reads the page from the internet,
   so it cannot be tested on `localhost`.

## Deploy (one origin)

The API serves the Angular build too, so the application, the API, the uploaded images and the product pages
with their link-preview tags all share one origin per store. No Node server is needed.

1. Build the front end and copy it into the API project:

   ```bash
   cd front && npm ci && npm run build
   mkdir -p ../back/mtsaas-api/wwwroot
   cp -r dist/multi-tenant-saas-front/browser/. ../back/mtsaas-api/wwwroot/
   cd ../back && dotnet publish mtsaas-api -c Release -o publish
   ```

2. Settings as environment variables (nothing secret is in `appsettings.json`):

   | Variable | Value |
   |---|---|
   | `ConnectionStrings__myConnection` | the PostgreSQL connection string |
   | `Tenancy__BaseDomain` | the real domain, for example `mosadev.com` |
   | `PlatformOwner__UserName` / `PlatformOwner__Password` | the owner account (created on first start) |
   | `JWT__KeysPath` | an absolute folder that survives redeploys |
   | `Uploads__RootPath` | an absolute folder that survives redeploys (and is backed up) |
   | `ASPNETCORE_URLS` | for example `http://127.0.0.1:5003` |

3. Apply the migrations on the production database (`dotnet ef database update`, or a migration bundle).
4. DNS: `mosadev.com` and `*.mosadev.com` to the server; a wildcard TLS certificate for `*.mosadev.com`.
5. A reverse proxy in front of the API, on the same machine, that keeps the host. Example for nginx (adjust it):

   ```nginx
   server {
     listen 443 ssl;
     server_name .mosadev.com;               # every subdomain
     client_max_body_size 10m;               # product images are sent inside JSON (a 5 MB image is about 7 MB)

     location / {
       proxy_pass http://127.0.0.1:5003;
       proxy_set_header Host $host;
       proxy_set_header X-Forwarded-Host $host;
       proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
       proxy_set_header X-Forwarded-Proto $scheme;
     }
   }
   ```

   The tenant is read from the host, and the order rate limit from the client address: both come from these
   headers. Forwarded headers are trusted only from a proxy on the same machine (the ASP.NET Core default).
   If the proxy is on another machine, add it to `ForwardedHeadersOptions.KnownProxies` in `Program.cs`,
   otherwise every request looks like it has an unknown host.

Result: `https://admin.mosadev.com` (owner), `https://brand1.mosadev.com` (storefront),
`https://brand1.mosadev.com/admin` (merchant), `https://brand1.mosadev.com/p/1` (a product link to share).

