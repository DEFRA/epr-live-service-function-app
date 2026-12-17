# EPR Live Service Function App
 
An internal admin toolkit for the EPR (Extended Producer Responsibility) live service. Exposes a set of parameterised SQL queries as HTTP endpoints, each with an auto-generated HTML form and results rendered as an ASCII table (or CSV) — no separate frontend, no database client needed for common lookups.
 
Built as an Azure Function App

## How it works
 
Each query is defined by two files, added independently of any other code change:
 
```
Queries/
├── Definitions/
│   └── organisation_details.json   ← id, display name, description, target DB, parameters
└── Scripts/
    └── organisation_details.sql    ← the SQL itself, using @ParamName placeholders
```
 
The `QueryRegistry` loads the definitions from embedded resources at startup, and each script when its query runs. A unit test checks that every definition has a matching script. Nothing else in the app needs to change to add a new query.
 
### Adding a new query
 
1. Write the `.sql` script in `Queries/Scripts/{id}.sql`, using `@ParamName` placeholders for anything parameterised.
2. Write the matching `Queries/Definitions/{id}.json`:
```json
   {
     "id": "example_query",
     "displayName": "Example Query",
     "description": "What this query returns and why you'd run it",
     "target": "accounts",
     "parameters": [
       { "name": "ReferenceNumber", "label": "Reference Number", "type": "text", "required": true }
     ]
   }
```

`target` must match a key configured under `SqlTargets` (see below).

### Pages

The **Explore** tab finds a user or an organisation, then shows an organisation's people and a timeline of who joined, who left and who did it. It also shows who is recorded as reporting for the organisation: its compliance schemes, past and present, and its parent. You can list a parent's subsidiaries and an operator's scheme members. The submission history shows who sent each file that includes an organisation, and the latest accepted file for each period, now or on a past date. These are pages, not queries: each one is a C# class with its own folder of SQL files under `Pages/`. See [AGENTS.md](AGENTS.md) for the conventions and [the glossary](docs/glossary.md) for the terms.

The **Dashboard** shows how many producers have registered and sent packaging data for each deadline. It also shows when they first appeared in a file, how soon submissions were accepted, resubmissions by month, and recent activity. Lists of the organisations behind the figures only run when someone opens one. Its results are kept in memory and refreshed when Synapse has loaded new data. It needs the `payments` and `synapse` targets.

## Routes
 
| Route | Purpose |
|---|---|
| `GET /api/dashboard/{year}?deadline={large\|small}` | Progress towards a deadline. Both are optional: without them it shows the deadline whose window opened most recently. |
| `GET` or `POST /api/dashboard/{year}?deadline={large\|small}&list={list}` | Organisations that are missing: `not-registered`, `packaging-large`, `packaging-small` (small deadline only) or `no-registration`. `POST` filters by scheme, and by reference number or name. |
| `GET /api/queries` | Home page: the Explore searches, and all registered queries |
| `GET /api/find-organisation?q={term}` | Finds organisations by reference number, Companies House number, external ID or name |
| `POST /api/find-user` | Finds people by email address or name |
| `GET /api/organisations/{reference}?person={externalId}` | An organisation and everyone who has belonged to it. `person` is optional and highlights one person. |
| `GET /api/organisations/{reference}/members?scheme={externalId}&q={term}` | Current and past members of the schemes an operator runs. `scheme` and `q` are optional. |
| `GET /api/organisations/{reference}/submissions?on={yyyy-MM-dd}` | Submitted files that include an organisation, who sent them and what was decided. `on` is optional and leaves out anything after that day, in UTC. |
| `GET /api/organisations/{reference}/subsidiaries?q={term}` | Current and ended subsidiaries, and who added them. `q` is optional and searches by reference number, Companies House number or name. |
| `GET /api/organisations/{reference}/timeline?person={externalId}` | Who joined or left, when, and who did it. `person` is optional and shows only their events. |
| `GET /api/query/{queryId}` | Auto-generated HTML form for the query's parameters |
| `GET /api/query/{queryId}/results?{params}` | Runs the query, returns results (`?output=ascii_table` default, or `?output=csv`) |

