# Electronic Invoicing Microservice

## Overview

The Electronic Invoicing microservice issues electronic documents (invoices, credit notes and debit notes) on behalf of
an issuer through a technology provider authorized by the tax authority. It knows about **issuers, buyers, documents
and opaque references**; it does not know which product or module asked for a document.

> **Status:** skeleton. The service builds, runs its three entry points and carries a minimal
> `ElectronicDocumentAggregate` as a placeholder. Issuers, numbering ranges, the provider strategy and the status
> jobs arrive with the first phase.

## Ubiquitous Language

| Term | Definition |
| --- | --- |
| Issuer | Who issues the document before the tax authority: a tenant, or the platform's issuer. |
| Platform issuer | The company that runs the platform and invoices what it sells (for example, a license sold to a tenant, which is the buyer). It is not a tenant: it is a scope of its own, kept under the tenant id reserved by this service, `00000000-e1ec-0000-0000-000000000001` (`PlatformScope`), which no tenant can have or name. |
| Electronic document | An invoice, credit note or debit note sent to the tax authority through a provider. |
| Reference | Opaque text of the caller (for example `orders:order:{id}`) that comes back in the events, so each caller can tell which documents are its own. |
| Technology provider | The company that signs and sends the documents to the tax authority on behalf of the issuer. |

## Domain Model

### ElectronicDocumentAggregate

| Field | Type | Description |
| --- | --- | --- |
| `Id` | `Guid` | Given by the caller, derived from its own source: repeating the request does not issue twice. |
| `Tenant` | `Guid` | The tenant of the issuer; the reserved id of `PlatformScope` for the platform's issuer. |
| `Reference` | `string` (up to 200) | The caller's opaque reference. |

## Event Catalog

### Events Produced

| Event | When |
| --- | --- |
| `ElectronicDocumentCreatedDomainEvent` | A document was created. |
| `NumberingRangeCorrectedDomainEvent` | A numbering range was corrected by hand; it carries what it was and what it is. The corrected resolution goes out again as `NumberingRangeRegisteredDomainEvent`. |
| `NumberingRangeDeactivatedDomainEvent` | A numbering range was taken out of use. |
| `NumberingRangeActivatedDomainEvent` | A numbering range was put back into use. |

### Events Consumed

| Event | Source | What it does |
| --- | --- | --- |
| `TenantPurgedDomainEvent` | ms-tenants | Deletes every document of the purged tenant. |

## API Reference

### REST (`/ms-electronicinvoicing/api/`)

Each group exists twice with the same actions and bodies: the tenant's controller works with the issuer of the tenant
of the session, and its `Platform` twin works with the platform's issuer, without depending on the tenant of the
session. The controller fixes the scope; the body cannot change it. Who may call each one is decided by the RBAC by
controller (the platform's ones, for whoever runs the platform); this service does not check roles.

| Method | Tenant route | Platform route | Description |
| --- | --- | --- | --- |
| `GET` | `Issuer` | `PlatformIssuer` | The issuer with its capabilities and its quota; 204 when it has none. |
| `POST` | `Issuer` | `PlatformIssuer` | Registers the issuer (fiscal data and provider). |
| `PUT` | `Issuer` | `PlatformIssuer` | Replaces its fiscal data, in its provider first once it exists there. Without `taxRegimeCode` it keeps the regime it has. |
| `POST` | `Issuer/sync-fiscal-profile` | — | Aligns it now with the fiscal data managed from outside it (204). |
| `PUT` | `Issuer/provider` | `PlatformIssuer/provider` | Changes the provider before the issuer exists in one. |
| `POST` | `Issuer/mandate` | `PlatformIssuer/mandate` | Records the accepted mandate. |
| `POST` | `Issuer/provision` | `PlatformIssuer/provision` | Creates the issuer in its provider. |
| `POST` | `Issuer/testing` | `PlatformIssuer/testing` | Starts the enablement tests with the test set. |
| `POST` | `Issuer/enable` | `PlatformIssuer/enable` | Enables it for an environment. |
| `POST` | `Issuer/suspend` | `PlatformIssuer/suspend` | Suspends it. |
| `GET` | `NumberingRange` | `PlatformNumberingRange` | Its numbering ranges, the inactive ones too (`isActive`). |
| `POST` | `NumberingRange` | `PlatformNumberingRange` | Registers a range by hand. |
| `POST` | `NumberingRange/sync` | `PlatformNumberingRange/sync` | Brings a range from the provider. |
| `PUT` | `NumberingRange/{id}` | `PlatformNumberingRange/{id}` | Corrects the technical key, the first and last numbers and the validity of a range (204). Without a technical key it keeps the one it has; the next number never goes back. |
| `PATCH` | `NumberingRange/{id}/deactivate` | `PlatformNumberingRange/{id}/deactivate` | Takes a range out of use (204); it numbers nothing until it is activated. |
| `PATCH` | `NumberingRange/{id}/activate` | `PlatformNumberingRange/{id}/activate` | Puts a range back into use (204). |
| `GET` | `ElectronicDocument` | `PlatformElectronicDocument` | Its documents, by criteria. |
| `GET` | `ElectronicDocument/{id}` | `PlatformElectronicDocument/{id}` | A document. |
| `POST` | `ElectronicDocument/{id}/retry` | `PlatformElectronicDocument/{id}/retry` | Brings a waiting document forward. |

`IssuerDto` and `ElectronicDocumentDto` carry `platformIssuer` (`true` for the platform's issuer).

### Fiscal data managed from outside the issuer

The tax regime and some of the fiscal responsibilities of a tenant's issuer can be decided by the service that owns
those facts, which sends here the whole history with `SetManagedFiscalProfile` (in Kappali, ms-accounting turns the
condition of VAT declared by the copropiedad into the codes of the tax authority). This service does not know why: it
keeps the history (`ManagedFiscalProfileAggregate`, one per tenant, even before the issuer is registered) and the issuer
follows the version in force today in the time zone of the history. The responsibilities the history does not manage stay
the issuer's own, and `IssuerOptions:Countries:{country}:NoResponsibilityCode` (`R-99-PN` in Colombia) is kept only when
the issuer has no other.

- The provider gets the data first (`UpdateIssuerAsync`; in Alanube `PATCH companies/{id}` without identification or
  name). If it refuses, the issuer keeps what the provider has, records `FiscalDataRejectionCode` and does not issue until
  the provider accepts them; a provider that does not answer records nothing.
- `ManagedFiscalProfileJob` (every hour, at minute 20) applies the versions whose day came and tries again the refused
  ones.
- `GET Issuer` carries `fiscalProfileMismatch` (`issuer` and `fiscalProfile`, each with `taxRegimeCode` and
  `taxResponsibilities`) when the issuer differs from the version in force, and `fiscalDataRejectionCode`.
  `GET Issuer/options` carries `fiscalProfileResponsibilities` (the codes the history decides) and `fiscalProfile` (what
  rules today; null without a version in force).
- `POST` and `PUT Issuer` take the regime and the managed responsibilities from the version in force and ignore the ones
  of the request; `POST` without regime and without history is refused (error 228), and `sync-fiscal-profile` without a
  version in force answers error 229. The provider
webhooks arrive at `ProviderEvents/{provider}` (anonymous, checked by the adapter).

### The provider's plan

`ElectronicInvoicing:ProviderPlan` is the plan contracted with the provider and shared by every issuer: the documents it
includes in each calendar month (`DocumentsPerMonth`, counted in `TimeZoneId`; what a month does not use is lost), the
period of the contract (`ValidFrom`, `ValidUntil`) and the price of the documents a month goes over them
(`OverageTiers`, each with the last document of the month it prices, `UpTo`, and its `UnitPrice` in minor units of
`Currency`; the tiers add up). A month counts the documents the tax authority validated for the issuers of that
provider in production, which are the ones the provider bills.

Going over the included documents never blocks an issue: `ProviderPlanWatchJob` keeps the usage of each month
(`ProviderPlanUsageAggregate`) and announces each threshold of `AlertPercentages` once in the month
(`ProviderPlanThresholdReachedDomainEvent`, with the overage and its estimated cost) and the end of the contract
(`ProviderPlanExpiringDomainEvent`). What blocks is the quota of each tenant, which comes from its license.

| Method | Route | Answer |
| --- | --- | --- |
| `GET` | `api/PlatformProviderPlan?month=yyyy-MM-dd` | 200 with the month of that day (the current one without `month`), measured now: `includedDocuments`, `used`, `overage`, `estimatedOverageCost` and `currency`; 204 when the contract does not cover it. |

### gRPC (`ElectronicInvoicing`)

Anonymous and internal to the cluster. The request alone decides the issuer; the tenant of the caller's context is
never read:

| The request carries | Issuer |
| --- | --- |
| A tenant, `platform_issuer = false` | The issuer of that tenant. |
| No tenant (with or without `platform_issuer = true`) | The platform's issuer. |
| A tenant and `platform_issuer = true` | Refused: `INVALID_ARGUMENT` (error 218). |
| The reserved id of the platform as a tenant | Refused: `INVALID_ARGUMENT` (error 219). |

| RPC | Description |
| --- | --- |
| `IssueDocument` | Issues a document (`issuer_tenant`, `platform_issuer`). For example, ms-licenses invoices a license it sold with `platform_issuer = true`, no `issuer_tenant`, and the tenant that bought it in `content.buyer`. |
| `GetDocument` | A document (`tenant`, `platform_issuer`); `tenant` comes back empty and `platform_issuer = true` for the platform's. |
| `RetryDocument` | Corrects a rejected document or looks at a waiting one (`tenant`, `platform_issuer`). |
| `GetIssuer` | The issuer, its capabilities and its quota (`tenant`, `platform_issuer`). |
| `SetManagedFiscalProfile` | Replaces the history of the regime and the responsibilities the issuer of a tenant must follow (`tenant` required). |

The events of a document of the platform's issuer carry the reserved id as their `Tenant`.

## Configuration and secrets

The repository is public: it only carries local example values (`root`, `pass`, `localhost`). Real values come from
Vault (`security-codedesignplus-keyvalue/ms-electronicinvoicing`), among them the token of the main company of
Alanube under `Alanube:Master:Token` and the secret of its webhooks under `Alanube:Webhooks:Secret`, whose keys are
declared empty in `appsettings.json`. `tools/vault/config-vault.sh` reads them from the `ALANUBE_CO_TOKEN` and
`ALANUBE_WEBHOOK_SECRET` environment variables for a local Vault. In `Development`, `Alanube:Master:TokenKey` points to `ALANUBE_CO_TOKEN`, so the token of the sandbox is read
from the environment.

The platform's issuer is not configured: there is no tenant to set. Its quota is
`ElectronicInvoicing:PlatformIssuer:ReservedDocuments`, out of the provider's plan, and it never reads a license.

### Providers

Every adapter is registered; `ElectronicInvoicing:Routing` says which ones each country allows, and the first one is
the default of a new issuer (each issuer keeps the code of its provider).

| Code | Provider | Notes |
| --- | --- | --- |
| `Alanube` | Alanube (API of Alegra as electronic provider) | Main company with associated companies; this service numbers; synchronous emission with an `Idempotency-Key`; test sets sent by Alanube; webhooks trusted by a secret header. The base URL chooses the environment: sandbox or production. |
| `Simulated` | None | Answers by configuration, for development and for the tenants allowed to test. Its graphic representation is a real PDF of one or more pages, with what the document says and the mark that it is a test without fiscal validity, written in the language of `Simulated:Language` (`es`, `en`, `pt` or `fr`; the texts are `Resources/simulated.<language>.json` of the infrastructure). It has no mail, so once a document is validated and its files are kept it writes the email that delivers it to the buyer and this service asks ms-emails for it (`SendEmailDomainEvent`, template `ElectronicInvoicing:BuyerNoticeEmailTemplate`, the PDF and the XML attached from ms-filestorage); the subject and the body say it is a test. A buyer without email gets nothing, and `Simulated:NotifyBuyerByEmail` (`true` by default) turns it off. The real adapters deliver by themselves and are not asked. |

`ElectronicInvoicing:TestProviders` lists the adapters that never reach a tax authority (`["Simulated"]`). One that the
routing of a country does not list can only be chosen, by its code, by the issuer of a tenant with the permission
(`TestProviderGrantAggregate`); it is never the default and the platform's issuer never uses it. Whoever runs the
platform reads, grants and revokes the permission of a tenant by its id:

| Verb | Route | Answer |
| --- | --- | --- |
| `GET` | `api/TestProviderGrant/{tenant}` | 200 with the permission; not granted when the tenant never had one. |
| `PUT` | `api/TestProviderGrant/{tenant}` | 204; granting again repeats nothing. |
| `DELETE` | `api/TestProviderGrant/{tenant}` | 204; the issuer stops receiving documents (`225`), what it issued stays. |

An issuer with a test provider never goes to production (`153`), and the issuer the service shows says it
(`testProvider`), so the screens mark its documents as tests. A test provider the routing does list (as in
Development) is allowed to everyone, without the permission.

## Running locally

```bash
dotnet build CodeDesignPlus.Net.Microservice.ElectronicInvoicing.sln
dotnet test CodeDesignPlus.Net.Microservice.ElectronicInvoicing.sln
```

The repository tests under `tests/integration` start a disposable Mongo container and need Docker. The tests of the
sandbox of Alanube (`AlanubeSandboxTest`) send documents to the provider, so they run only when
`RUN_PROVIDER_SANDBOX_TESTS=1` is set together with the token of the sandbox (`ALANUBE_CO_TOKEN`); a token alone does
not run them, and they are skipped otherwise.
