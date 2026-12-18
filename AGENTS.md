# EPR live service tool

An internal Azure Function App for the engineers who support the EPR live service. It runs SQL against production and shows the results as HTML, so we can answer support tickets without a SQL client. Others may open links we send them, so a page should make sense without explanation.

Read [docs/glossary.md](docs/glossary.md) before writing SQL, page text, tickets or specs. Several terms here have a narrower meaning than you'd expect.

## Principles

- **Surface the facts.** Show what the data says and where it came from. If sources disagree, show both. If there is no evidence, say so. Never guess a status, a cause or a reason.
- **Never hide what we don't recognise.** Show it as "Other", with the raw values.
- **Keep it simple.** Two or three similar SQL files are better than a framework.

## Production data

- **This repo is public.** Don't commit production figures, real people or organisations, credentials, or details of live incidents or security weaknesses. Those belong in Jira.
- The databases hold real people's data, and our access is read-only. SQL in this repo must only read.
- Two existing features do cause changes, both outside our SQL: user details change calls the organisation service API, and resend invitation sends an email through GOV.UK Notify. Don't add another without agreeing it first.
- Production can't be reached from a development machine, so agents can't run SQL against it. Write the query, and an engineer will run it and share the result. Ask for counts, not rows with names or email addresses.
- Use made-up data in tests, examples, tickets and commits.
- Don't open or commit `local.settings.json` or any other file that holds credentials.

## Commands

Run from `src/`. The projects target .NET 10.

```bash
dotnet build EPR.LiveService.slnx
dotnet test EPR.LiveService.slnx
```

## How it fits together

| Folder in `src/EPR.LiveService.FunctionApp` | What it does |
| --- | --- |
| `Functions/` | HTTP endpoints |
| `Queries/` | Query definitions, their SQL, and the code that loads them |
| `Pages/` | Pages that use several SQL files, such as an organisation and its timeline |
| `Accounts/` | Rules about accounts data that pages share, such as user status |
| `Formatting/` | Output formats and Scriban templates. Shared styles are in `Styles.sbn`. |
| `Sql/` | Opens a connection to a named target: `accounts`, `payments` or `synapse` |
| `Authorisation/`, `Middleware/` | Role checks |

SQL and templates are embedded resources. The `.csproj` lists their folders. Everything under `Pages/` is included, but other new folders aren't until you add them.

### Queries

Use a query for one SQL statement shown as a table or list. Add `Queries/Definitions/{id}.json` and `Queries/Scripts/{id}.sql`. The definition's `id` must match the script's file name. No C# is needed. The [README](README.md) has an example.

### Pages

Use a page when you need several SQL statements, logic, or links to other pages. A page is a C# class that owns a folder under `Pages/`, containing its template, models and `Sql/<target>/*.sql`. Start by copying the shape of `Pages/Organisation`.

- Run SQL with `IPageSql<TPage>`, and render with `TemplateRenderer.RenderPage<TPage>`. Both look in the page's own folder. Return HTML with `HtmlPageAsync`, which sets the headers for personal data.

- Give each SQL file its own row model, and each page one view model for its template.
- A page only runs SQL from its own folder. Don't share SQL between pages.
- Each page is its own Azure Function with its own URL.
- Don't add page JSON, a page registry or a base class. Links to pages go in the template.

## Rules for code

- **Put `[AuthorizeFunction]` on every HTTP function.** The middleware lets a function without it through with no role check. A unit test checks this.
- Keep SQL in `.sql` files, not in C# strings. Pass values as parameters.
- Keep the row limit (`QueryResultLimit`). If there are too many rows, ask for a narrower search. Don't show partial results.
- Send `Cache-Control: no-store` and a `Referrer-Policy` on responses that contain personal data. Use `same-origin` for pages, which `HtmlPageAsync` sets, and `no-referrer` for anything else. With `no-referrer`, posting a form from the page can fail with a 403.
- Keep names and email addresses out of URLs, where they can be logged. Use a form POST, an external ID, or the part after `#`, which isn't sent to the server.
- Don't show invite tokens on pages. Link to the invitation details query instead.
- Escape database values in templates with `html.escape`.
- Tests use MSTest and FluentAssertions.

## Rules for accounts SQL

These are easy to get wrong, and each one gives a believable but wrong answer.

- **Use a left join to `Enrolments`.** A normal removal deletes the enrolment row, so an inner join hides the removed person.
- **Don't rely on `IsDeleted` alone to find people who have left.** See "Removed" in the glossary.
- **Don't treat an email address as unique.** It can match several person records.
- **Don't filter `AuditLogs` by organisation alone.** Some events are saved without an organisation or acting user. Also look them up by the IDs of the people, users, connections and enrolments involved.
- **Compare `OldValues` with `NewValues`.** The `Changes` column can list columns that didn't change.
- **Check `dbo.OfflineSpExecutionLog` for deleted organisations.** Manual account deletions aren't in `AuditLogs`.
- **Don't use `LastUpdatedByOrganisationId` to say who added a subsidiary.** It is usually the parent, even when a compliance scheme operator did it. Use the acting user in `AuditLogs`.
- **Look up the internal ID.** Don't work it out from the reference number.

## Writing

- Name identifiers in full: "reference number", "external ID" or "internal ID". Never write "organisation ID" alone.
- Use the glossary's terms. If a term is missing or wrong, update the glossary in the same change.
- Use plain English and keep it short. This is a tool for us, so don't oversell it.
- Jira tickets have three sections: Background, Notes and Acceptance Criteria.
