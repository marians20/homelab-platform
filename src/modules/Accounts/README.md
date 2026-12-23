# Accounts

Who may use the platform: sign-in with an email and a password, or with Google, GitHub or Facebook; three roles
(Admin, User, Guest); and the rules that say which role may call which endpoint. Everything is stored in the
platform's own Postgres, with ASP.NET Core Identity. The module runs in the Api only.

Anyone can create an account, but a new account has **no role** and sees nothing until an admin gives it one on the
**Users** page. Such an account is called *pending*.

## Model

| Table | Holds |
|---|---|
| `users` | The account: email, password hash, display name (up to 64 characters), when it was created and last signed in, and the lockout state |
| `roles` | The three roles `Admin`, `User`, `Guest`, seeded by the migration |
| `user_roles` | The role of an account. An account has at most one; none means pending |
| `user_logins` | The provider logins of an account (Google, GitHub, Facebook): the provider's name and the user's key at the provider |
| `user_claims`, `user_tokens`, `role_claims` | Identity's standard tables. The platform does not use them yet |
| `data_protection_keys` | The keys that protect the sign-in cookie. Kept in the database, so a restart of the Api does not sign people out |

- An account that signs in with a provider has no password (`password_hash` is empty). An account made with a
  password may add providers later (see [Connect a provider](#connect-a-provider-to-an-account)). `Logins` in the API
  lists how an account signs in: `Local` for a password, then its providers.
- The user name of a provider account is `<Provider>:<key>`, e.g. `Google:1234`. Its email can be empty: GitHub does
  not give one when the person keeps it private.
- The password rules: at least 10 characters, nothing else. Five wrong passwords lock the account for 15 minutes.

## Roles and policies

An endpoint never checks a role itself. It names a **policy** (`Accounts.Policies`), and the policy lists the roles.

| Policy | Roles | Meant for |
|---|---|---|
| `Viewer` | Admin, User, Guest | Looking at the dashboard and the heating. Also the **fallback**: an endpoint that names no policy needs `Viewer` |
| `Operator` | Admin, User | Running the house: temperatures, schedules, zones, holidays, holds and boosts, heating on or off, switching actuators, exporting the configuration |
| `Administrator` | Admin | Accounts, the controller's settings, actuator kinds, discovery, importing a configuration, the OpenAPI document |

What each role can do in practice:

| Role | Can |
|---|---|
| Guest | Open the **Dashboard** and the **Heating** page, read-only: sensors, history, zones, targets, status, holidays, levels, settings |
| User | All of Guest, plus change levels, zones, programs, holidays, holds and boosts; turn heating on or off (`PUT heating/enabled`); switch actuators; read the devices and actuators lists; export the configuration |
| Admin | All of User, plus manage the accounts; change the controller's settings (`PUT heating/settings`); set an actuator's kind; run sensor and actuator discovery; import a configuration; read `/openapi/v1.json` |
| none (pending) | Nothing. Every call answers 403 |

Every action of every controller names its policy, or `[AllowAnonymous]`. `Api.Tests/AuthorizationTests` holds the
whole table (action to policy) and fails when an action is added without one, or with another policy than agreed.
The SignalR hub `/hubs/sensors` needs `Viewer`.

An unauthenticated call answers **401**, a call from an account with the wrong role (or none) answers **403**. The
Api never redirects to a login page.

## Sign-in

The browser keeps a cookie, `homelab.auth`:

| Property | Value |
|---|---|
| HttpOnly | yes: scripts cannot read it |
| SameSite | `Lax` |
| Secure | same as the request: set over https, not over plain http, so it also works on the LAN |
| Lifetime | 30 days, renewed while the person uses the app (sliding) |

**Role changes and deletions** take effect within a minute: Identity checks the account's security stamp every
minute, and a changed role or a deleted account fails the check. `GET /api/v1/auth/me` is faster for the person
concerned: when the role in the cookie differs from the one in the database, it renews the cookie at once.

### With an email and a password

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as Api (AuthController)
    participant DB as Postgres

    B->>A: POST /api/v1/auth/register { email, password, displayName }
    A->>DB: create account (no role)
    A-->>B: 200 account + Set-Cookie homelab.auth
    Note over B: A pending account sees the "waiting for approval" screen
    B->>A: POST /api/v1/auth/login { email, password }
    A->>DB: check password, count failures
    A-->>B: 200 account + cookie, or 401 ACC-0003 / ACC-0004
```

Registering also signs the new account in. A taken email answers 400 (`ACC-0001`), a rejected password 400
(`ACC-0002`).

### With Google, GitHub or Facebook

The browser goes to the Api, which sends it to the provider; the provider sends it back to a callback under
`/api/v1/auth/`.

```mermaid
sequenceDiagram
    participant B as Browser
    participant A as Api
    participant P as Provider (Google, GitHub, Facebook)

    B->>A: GET /api/v1/auth/external/Google?returnUrl=/heating
    A->>A: check the provider is set up and returnUrl is allowed
    A-->>B: 302 to the provider
    B->>P: the person signs in and agrees
    P-->>B: 302 to /api/v1/auth/signin-google?code=...
    B->>A: GET /api/v1/auth/signin-google
    A->>P: exchange the code for the person's profile
    A-->>B: 302 to /api/v1/auth/external/callback
    B->>A: GET /api/v1/auth/external/callback
    alt known login
        A-->>B: 302 to returnUrl + cookie
    else new login
        A->>A: create an account with no role
        A-->>B: 302 to returnUrl + cookie
    else the email belongs to another account
        A-->>B: 302 to returnUrl?loginError=...
    end
```

- The login screen only offers the providers that `GET /api/v1/auth/providers` lists, which are the ones set up.
- A **known login** (same provider and key) signs in its account. If the account is locked out, it is refused.
- A **new login** creates an account waiting for approval. Its name comes from the provider; its email too, if given.
- **Accounts are never merged by email.** A provider may not have checked the email, so trusting it would let
  someone take over an account. When the provider's email belongs to another account, the sign-in is refused with
  `ACC-0011` and the person is sent to sign in to that account and connect the provider (below).
- Failures of this flow cannot be a JSON answer, since the browser is navigating. They come back as the query
  parameter `loginError` of the return address, and the login screen shows it: `ACC-0011`, `ACC-0012`, `ACC-0013`.
- **Return addresses.** `returnUrl` is a path on the site (`/heating`), or an address on the site's own origin, or on
  an origin in `Cors:AllowedOrigins` (the Vite dev server). Anything else answers 400 (`ACC-0010`), so the Api cannot
  be used to send people to another site.

### Connect a provider to an account

A person who already has an account (for example with a password) can add a provider, so both ways reach the same
account. In the frontend, the account menu has **Connect Google** (and so on) for each provider that is set up and not
yet connected. It calls `GET /api/v1/auth/external/{provider}?link=true` while signed in. The flow is the one above,
but the callback adds the login to the signed-in account instead of signing in. The account that asked must still be
the one signed in when the provider answers; a login that belongs to another account is refused (`ACC-0013`).

### Setting a provider up

A provider is **off** while its client id or its client secret is empty. Nothing else is needed to keep it off. To
turn one on, register the platform as an app with the provider, enter the **redirect address** below, and put the id
and secret in `.env`. Then run `docker compose up -d --build api`.

The redirect address is `<address people use>/api/v1/auth/signin-<provider>`. It must be exactly the address in the
browser's address bar for the frontend, with the port if there is one, because the Api builds it from the
`Host` and `X-Forwarded-*` headers that nginx passes. For example, with the frontend at `http://localhost:8080`:
`http://localhost:8080/api/v1/auth/signin-google`.

| Provider | Register the app at | Redirect address to enter | `.env` keys |
|---|---|---|---|
| Google | [Google Cloud Console](https://console.cloud.google.com/) → APIs & Services → Credentials → Create credentials → OAuth client ID, type **Web application** (the OAuth consent screen is set up first) | **Authorized redirect URIs**: `<address>/api/v1/auth/signin-google` | `GOOGLE_CLIENT_ID`, `GOOGLE_CLIENT_SECRET` |
| GitHub | GitHub → Settings → Developer settings → OAuth Apps → New OAuth App | **Authorization callback URL**: `<address>/api/v1/auth/signin-github` | `GITHUB_CLIENT_ID`, `GITHUB_CLIENT_SECRET` |
| Facebook | [Meta for Developers](https://developers.facebook.com/) → My Apps → Create app, then add the **Facebook Login** product | **Valid OAuth Redirect URIs** (Facebook Login → Settings): `<address>/api/v1/auth/signin-facebook` | `FACEBOOK_APP_ID`, `FACEBOOK_APP_SECRET` (App settings → Basic) |

Things to know:

- **https.** Google and Facebook only accept an `https` redirect address, except for `http://localhost`. GitHub accepts
  `http`. The deployment address is not decided yet, so on the LAN only `localhost` works for Google and Facebook,
  and a real host name with a certificate is needed for the others. Until then, leave those providers empty.
- **Behind a TLS proxy.** If a proxy in front of the frontend's nginx ends https, it must send `X-Forwarded-Proto`
  and `X-Forwarded-Host`; nginx passes them on, and the Api uses them. Without them the Api would give the provider an
  `http` address that does not match.
- **Facebook** may need the app switched to *Live* mode before people other than its developers can sign in.
- **GitHub** is asked for the `user:email` scope. A person who keeps the email private ends up with an account
  without an email.
- Every other change (the app name, the logo, the people who may sign in) is the provider's own setting, not ours.

## The first admin

A new system has no admin, so nobody could approve anyone. `AdminBootstrapper` solves this at startup, after the
migrations. **While no account has the Admin role**, it takes the account with the email `Accounts:Admin:Email`:

- If the account does not exist, it is created with `Accounts:Admin:Password` and the name `Accounts:Admin:DisplayName`.
  An empty password logs a warning and creates nothing.
- If it exists, it is only given the Admin role. **An existing password is never changed.**
- In both cases the account ends with the Admin role.

Once there is an admin, it does nothing. So the two keys can stay in `.env`, and removing them later is safe. An empty
email creates no admin (it is logged).

## Managing accounts

The **Users** page (admin only) lists every account, oldest first, with how it signs in, and sets its role. A role of
`null` makes the account wait for approval again. Two rules protect the system:

- You cannot change or delete **your own** account (`ACC-0007`), so an admin cannot lock themselves out.
- You cannot demote or delete the **last admin** (`ACC-0006`).

A deleted account is signed out within a minute.

## Settings

Section `Accounts`, in `appsettings.json` or environment variables (`__` for nesting). Docker Compose sets the
variables from `.env`; every key is optional.

| Key | `.env` name | Default | Meaning |
|---|---|---|---|
| `Accounts:Admin:Email` | `ADMIN_EMAIL` | empty | The first admin's email. Empty: no admin is created |
| `Accounts:Admin:Password` | `ADMIN_PASSWORD` | empty | Its password (10 characters or more), only used when the account is created |
| `Accounts:Admin:DisplayName` | | `Admin` | Its name in the app |
| `Accounts:Google:ClientId` / `ClientSecret` | `GOOGLE_CLIENT_ID` / `GOOGLE_CLIENT_SECRET` | empty | Google sign-in. Off while either is empty |
| `Accounts:GitHub:ClientId` / `ClientSecret` | `GITHUB_CLIENT_ID` / `GITHUB_CLIENT_SECRET` | empty | GitHub sign-in. Off while either is empty |
| `Accounts:Facebook:ClientId` / `ClientSecret` | `FACEBOOK_APP_ID` / `FACEBOOK_APP_SECRET` | empty | Facebook sign-in (the app id and secret). Off while either is empty |
| `Accounts:ReturnOrigins` | | empty | Other origins a provider sign-in may return to. The Api adds `Cors:AllowedOrigins` to it |

The rest is fixed in code: the password length (10), the lockout (5 failures, 15 minutes), the cookie (30 days), the
security stamp check (every minute).

## API

All routes are under `/api/v1`. The first table is open to anybody; the second is for admins.

| Endpoint | Does |
|---|---|
| `GET /auth/me` | The signed-in account: `{ id, email, displayName, role, logins }`. 401 when nobody is signed in. `role` is `null` while pending |
| `GET /auth/providers` | The providers that are set up: `[{ "name": "Google", "displayName": "Google" }]` |
| `POST /auth/register` | `{ "email", "password", "displayName" }`. Creates a pending account and signs it in |
| `POST /auth/login` | `{ "email", "password" }`. Signs in; 401 for a wrong password or a locked account |
| `POST /auth/logout` | Signs out. 204 |
| `GET /auth/external/{provider}?returnUrl=&link=` | Starts a provider sign-in. A page to navigate to, not a call: answers 302 to the provider |
| `GET /auth/external/callback` | Where the provider's sign-in ends. 302 to the return address |
| `GET /auth/signin-google`, `signin-github`, `signin-facebook` | The providers' redirect addresses, answered by the provider handlers, not by a controller. Under `/api/` so nginx passes them to the Api |

| Endpoint | Does |
|---|---|
| `GET /users` | Every account with `role`, `logins`, `createdAt`, `lastLoginAt` |
| `PUT /users/{id}/role` | `{ "role": "User" }`, or `{ "role": null }` to make it wait again |
| `DELETE /users/{id}` | Deletes the account. 204 |

A wrong password or a locked account answers 401 (`ACC-0003`, `ACC-0004`). An unknown account answers 404
(`ACC-0005`); a provider that is not set up answers 404 (`ACC-0008`). A change that makes no sense answers 400: a
taken email, an unknown role, your own account, the last admin, a return address that is not allowed. Each answer
carries the error's `code`, listed in [errors.md](../../docs/errors.md#accounts-acc).

Swagger UI is a static page, but the OpenAPI document it loads (`/openapi/v1.json`) needs an **Admin** session. Sign
in on the frontend first. The cookie belongs to the host name, not the port, so it is also sent to the Api's own port
on the same host (`localhost:5080/swagger` after signing in at `localhost:8080`).

## Registration

Needs `AddPersistence`, called before.

```csharp
builder.Services.AddAccounts(builder.Configuration);   // Api: sign-in, policies, IAccounts, IUserAdministration, the first admin

// then, in the pipeline, in this order
app.UseForwardedHeaders();
app.UseAuthentication();
app.UseAuthorization();
```

`AddAccounts` also makes `Viewer` the default and fallback policy, so a controller that forgets `[Authorize]` is
closed, not open. The Api configures the forwarded headers itself (`Program.cs`): nginx and a TLS proxy in front are
trusted, because they are on the Docker network.

## Tests

- `src/tests/Accounts.Tests`: the module against a PostgreSQL container (needs Docker), through a fake browser that
  keeps cookies. It covers registering, the lockout, sign-out, the first admin, role changes and their timing, the
  protection of your own account and of the last admin, and the provider flows, with the provider's answer faked (a
  new account, a known login, an email that belongs to another account, connecting, return addresses).
- `src/tests/Api.Tests`: the full action-to-policy table (`AuthorizationTests`) and the answers of the Auth and Users
  controllers. These tests sign a request in with the header `X-Test-Role: Admin | User | Guest | Pending | Anonymous` (Admin
  when the header is missing); the real policies decide.
