# Memento Organizer

Personal notes, kanban boards, and encrypted image storage built with ASP.NET Core (.NET 10 LTS), MongoDB, AWS S3, and Next.js 16 (React 19).

## Architecture & Stack

- **Backend (`api/src/MementoOrganizer`)**: ASP.NET Core Web API targeting `.NET 10` (`net10.0`), structured in `Application` (middlewares, FluentValidation, DI setup), `Controllers`, `Domain` (entities, models, services, interfaces), and `Infrastructure` (MongoDB repositories, AWS S3 image storage, `ObjectId` identity provider). Also configured for AWS Lambda (`Amazon.Lambda.AspNetCoreServer.Hosting`) via AWS SAM (`api/template.yaml`).
  - **Persistence**: MongoDB (`MongoDB.Driver` 3.x) for `users`, `notes`, and `kanbans` collections.
  - **File Storage**: AWS S3 (`AWSSDK.S3` 4.x) for note images, encrypted with AES-256 before upload.
  - **Security**: PBKDF2 key derivation, AES-256 encryption for note content and stored images, and JWT authentication (`JWT.Net` 12.x).
- **Frontend (`web/memento-organizer-next`)**: Next.js 16.5 (App Router, Turbopack), React 19, TypeScript, Tailwind CSS, Slate rich-text editor (`slate`, `slate-react`, `slate-history`), `react-hook-form`, `axios`.
- **Tests (`api/tests/MementoOrganizer.Tests`)**: xUnit + Shouldly + NSubstitute unit tests and `Testcontainers.MongoDb` integration tests (pinned `mongo:8.0` digest).

## Implemented Features

- **Users & Admin (`/Users`)**:
  - `POST /Users/new`, `POST /Users/new/admin`
  - `POST /Users/login`, `POST /Users/login/admin`
  - `GET /Users/find`, `GET /Users/isAdmin`, `GET /Users/list`, `GET /Users/list/admins`
  - `PUT /Users/update`, `PUT /Users/update/{id}`
  - `DELETE /Users/delete`, `DELETE /Users/delete/{id}`
- **Notes (`/Notes`)**:
  - `POST /Notes/new`, `GET /Notes/find`, `GET /Notes/find/{id}`, `PUT /Notes/update/{id}`, `DELETE /Notes/delete/{id}`
  - Note content is encrypted/decrypted per user with AES-256.
- **Kanbans (`/Kanbans`)**:
  - `POST /Kanbans/new`, `GET /Kanbans/find`, `GET /Kanbans/find/{id}`, `GET /Kanbans/find/{id}/tasks`, `GET /Kanbans/find/tasks/{id}`
  - `PUT /Kanbans/update/{id}`, `PUT /Kanbans/update/{id}/columns`, `PUT /Kanbans/update/{id}/tasks`, `DELETE /Kanbans/delete/{id}`
- **Encrypted Image Storage (`/Storage`)**:
  - `POST /Storage/images/new`, `GET /Storage/images/find/{urlResourceAccess}`, `DELETE /Storage/images/delete/{urlResourceAccess}`
- **Web Routes (`web/memento-organizer-next/src/app`)**:
  - `/` (landing), `/login`, `/login/admin`, `/signup`
  - `/dashboard/home`, `/dashboard/notes`, `/dashboard/notes/[id]`, `/dashboard/kanbans`, `/dashboard/kanbans/[id]`, `/dashboard/user/config`, `/dashboard/admin/users`, `/dashboard/admin/sudos`

## Running Locally

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js 24+ LTS](https://nodejs.org/)
- Docker (for local MongoDB via Compose and Testcontainers integration tests)
- An AWS S3 bucket and credentials (only required if exercising `/Storage` image endpoints)

### 1. Database (MongoDB)

Create `api/.env` from `api/.env.example` and start MongoDB:

```bash
cd api
cp .env.example .env
# Fill in MementoDbaUser, MementoDbaPassword, and connection/S3 variables
docker compose up -d
```

`api/docker-compose.yml` uses `mongo:8.0` pinned by SHA-256 digest.

### 2. Backend API

```bash
cd api
dotnet restore MementoOrganizer.sln
dotnet build MementoOrganizer.sln -warnaserror
dotnet run --project src/MementoOrganizer/MementoOrganizer.csproj
```

### 3. Frontend Web App

```bash
cd web/memento-organizer-next
cp .env.example .env
# Set mementoOrganizerApiUrl (e.g., http://localhost:5000)
npm ci
npm run dev
```

## Tests & Security Checks

```bash
# Backend unit tests (offline)
dotnet test api/MementoOrganizer.sln --filter "Category!=Integration"

# Backend integration tests (requires Docker for Testcontainers.MongoDb)
dotnet test api/MementoOrganizer.sln --filter "Category=Integration"

# NuGet vulnerability scan
dotnet list api/MementoOrganizer.sln package --vulnerable --include-transitive

# Frontend security audit and production build
cd web/memento-organizer-next
npm audit --audit-level=low
npm run build
```

## CI & Security Pipelines

GitHub Actions (`.github/workflows/ci.yml`) runs on pull requests and pushes with least-privilege `GITHUB_TOKEN` permissions and SHA-pinned actions:

- `api`: `.NET 10` build (`-warnaserror`), offline unit tests with Cobertura coverage, and blocking NuGet vulnerability scan.
- `integration`: `Testcontainers.MongoDb` integration tests against pinned `mongo:8.0`.
- `web`: `npm ci`, blocking `npm audit --audit-level=low`, and Next.js 16 production build.
- `iac-trivy`: Trivy config scan (`CRITICAL`/`HIGH` blocking) on `api/`.
- `secret-scan`: Gitleaks repository scan.
- `codeql`: CodeQL analysis for `csharp` and `javascript-typescript`.
- `dependency-review`: Blocking dependency review on pull requests.

## Known Deployment Notes (`api/template.yaml`)

- `api/template.yaml` still specifies `Runtime: dotnet6` and accepts static AWS access keys (`MementoAwsAccessKeyId` / `MementoAwsSecretAccessKey`) as Lambda environment variables; before any AWS SAM production deploy, update the Lambda runtime to a supported .NET 10 / `provided.al2023` target and migrate S3 access to an IAM execution role.
