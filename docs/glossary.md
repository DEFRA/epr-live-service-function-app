# Glossary

What we mean by the terms used in this tool, its tickets and its specs. Names in `code` are tables, columns or values in the accounts database unless it says otherwise.

## Identifying an organisation

An organisation has three identifiers. Never write "organisation ID" alone, because it could mean any of them.

| Term | Meaning |
| --- | --- |
| **Reference number** | The 6-digit number people quote, such as 100123 (`ReferenceNumber`). We use it in searches, headings and page URLs. |
| **External ID** | A UUID (`ExternalId`). Services use it in their URLs and to call each other. People and other records have one too. |
| **Internal ID** | The database key (`Id`). Use it only for SQL joins. It can look like the reference number minus 100000, but the two can differ. |
| **Companies House number** | The organisation's number on the Companies House register. Not every organisation has one. |

## People and access

Access is a chain of records: **user → person → connection → enrolment**.

| Term | Meaning |
| --- | --- |
| **User** | The sign-in account (`Users`). |
| **Person** | Someone's name and contact details (`Persons`). Each person record belongs to one organisation. Someone who has joined more than one has several person records, sometimes with the same email address. |
| **Connection** | The link between a person and an organisation (`PersonOrganisationConnections`). It holds their person role and job title. |
| **Enrolment** | What gives a person a service role, and its status (`Enrolments`). A person can have several. |
| **Service role** | What an enrolment lets someone do: approved person, delegated person or basic user. |
| **Person role** | `Admin`, `Employee` or `Member`, held on the connection. |
| **Approved person** | Someone with the authority to act for the organisation. For a company, they must be named under "People" on Companies House, such as a director or company secretary. Approved and delegated people can submit on its behalf. |
| **Delegated person** | Someone an approved person has nominated to submit on the organisation's behalf. |
| **Admin user**, **basic user** | Both have the basic user service role. An admin user's person role is `Admin`. A basic user's is `Employee`. |
| **Sign-in ID** | The ID a user signs in with (`Users.UserId`). The audit log records it for the acting user. A deleted user and a live one can share it. It isn't the user's internal ID. |
| **Acting user** | Who made a change, as recorded in the audit log. |

### Enrolment status and user status

These are different things.

- **Enrolment status** is stored on each enrolment: `Enrolled`, `Pending`, `Approved`, `Rejected`, `Invited`, `OnHold` or `Nominated`. We don't know what `OnHold` is for, and haven't come across it in practice.
- **User status** is our own label for a person. We work it out from several records, and it isn't stored anywhere. The exact rules are in [UserStatus.cs](../src/EPR.LiveService.FunctionApp/Accounts/UserStatus.cs).

| User status | Meaning |
| --- | --- |
| **Active** | Has an enrolment that is past the invited stage. This includes pending and rejected enrolments, so check the enrolment status too. |
| **Invited** | Has been invited and hasn't accepted yet. |
| **Removed** | Was removed in the normal way. |
| **Removed by regulator** | Was an approved person and a regulator removed them. |
| **Organisation deleted** | The person was deleted along with their organisation. |
| **Other** | Fits none of these, so we show the raw values. For example, someone who hadn't accepted their invitation when the organisation's application was rejected. |

## Removing and deleting

"Deleted" can mean several things, so say which one.

| Term | Meaning |
| --- | --- |
| **Hard delete** | The row is gone. |
| **Soft delete** | The row is still there, with `IsDeleted` set to 1. |
| **Removed** (normal removal) | The enrolment is hard-deleted. The connection, person and user stay, and aren't marked as deleted. |
| **Removed by regulator** | The person is soft-deleted. Their email address can't be invited again. |
| **Application rejected** | A regulator rejected the organisation's enrolment application. The organisation and its people are soft-deleted. |
| **Manual account deletion** | We soft-deleted a whole organisation and everyone in it, for example because it was below the reporting requirements. Users can't do this themselves. |
| **Data fix** | A change made directly in the database. It may leave no audit event. Some have renamed an email address to `name_isdeleted@example.com`, to free up the original. |

## History

| Term | Meaning |
| --- | --- |
| **Audit log** | `AuditLogs`. One row for each record added, changed or deleted by the accounts service. |
| **Audit event**, **audit row** | One row in the audit log. |
| **Action** | What someone actually did, such as inviting a user. One action usually saves several audit rows, with the same timestamp and acting user. |
| **Timeline entry** | One action, as shown on the timeline page. |
| **Deletion log** | `dbo.OfflineSpExecutionLog`. Records manual account deletions, but not why. |

## Organisations and compliance schemes

| Term | Meaning |
| --- | --- |
| **EPR** | Extended Producer Responsibility. |
| **Producer** | An organisation with obligations under packaging EPR. |
| **Direct producer** | A producer that isn't in a compliance scheme. |
| **Indirect producer** | A producer in a compliance scheme, either itself or through its parent. |
| **Compliance scheme** | A scheme that acts for its member producers (`ComplianceSchemes`). |
| **Operator** | The organisation that runs one or more compliance schemes, such as one for each nation. Its schemes have the same Companies House number. Members are linked to it directly, through `OrganisationsConnections`. |
| **Member** | A producer in a compliance scheme. Found through `SelectedSchemes`. |
| **Membership** | One row in `SelectedSchemes`. When it ends, the row is soft-deleted. `ComplianceSchemeMemberRemovalAuditLogs` has the reason, but only if the operator removed the member. Removing a member doesn't end its subsidiary relationships. |
| **Who reports** | The organisation recorded as responsible for a producer's submissions: the producer itself, its parent, or the operator of its scheme. It doesn't prove who sent a particular submission. |
| **Parent**, **subsidiary** | Organisations linked through `OrganisationRelationships`. A parent, or its compliance scheme's operator, adds a subsidiary to get it a reference number. A subsidiary doesn't need any people, but can have them. It has one current parent at a time, and can be a parent too. |
| **Relationship** | One row in `OrganisationRelationships`. It is current until `RelationToDate` is set, then it is ended. `LastUpdatedByOrganisationId` is usually the parent, not the organisation that made the change. |
| **Nation** | England, Northern Ireland, Scotland or Wales. |
| **Regulator** | The environmental regulator for a nation. |

## Submissions

| Term | Meaning |
| --- | --- |
| **Submission** | A set of files that a producer or compliance scheme sends, such as a registration or packaging data. |
| **Submission event** | Something that happened to a submission, such as a file being submitted or a regulator making a decision. |
| **POM** | Packaging data. |
| **Sender** | The organisation that sent a submission: a producer, or an operator for one of its schemes. Being in a sender's file doesn't prove that the sender reports for a producer. The row may say it has left. |
| **Submitted date** | When a file was submitted (the `Submitted` event). `Created` in `rpd.cosmos_file_metadata` is this date, not when the file was uploaded. |
| **Accepted**, **granted** | A regulator's decision to accept a file. On a registration, a decision saved without a file ID is shown as granted or refused, as regulators see it. We match it to the last file submitted before it. |
| **Latest accepted file** | The file with the most recent decision date, for one sender and period. A file doesn't count if a later decision replaced its acceptance, or its registration was cancelled. Other systems define "latest" differently. |
| **Joiner or leaver code** | Why a producer joined or left a scheme or group during the year. Registration files hold both kinds in `leaver_code`. |
| **Current accepted file** | In one submission, the accepted file with the most recent decision. A newer file that is pending or rejected doesn't replace it. There is none if the registration was cancelled. |
| **Registration year** | The year a registration is for. It goes with packaging data from the year before: a 2027 registration with 2026 packaging data. |
| **Large producer**, **small producer** | The size given in the registration file (`organisation_size`, `L` or `S`). Large producers send packaging data twice a year, and small producers once. |
| **Deadline** | The last day to submit on time. Registration deadlines are in the payments database, and packaging data is due on the same days. Each registration year has one for large producers and one for small. |
| **Submission status** | Not a single stored fact. No one system is the source of truth, so show the events and where each came from. |
| **Accounts database** | Organisations, people and enrolments. SQL target `accounts`. |
| **Payments database** | Fees, and the registration windows and deadlines. SQL target `payments`. |
| **Cosmos** | Where submissions and their events are first saved. This tool doesn't read it. |
| **Synapse** | A copy of submission data, used for reporting and by the regulator service. SQL target `synapse`. It is loaded on a schedule, so recent changes may be missing. |
| **Ingestion** | The scheduled load of files and events into Synapse. |

## This tool

| Term | Meaning |
| --- | --- |
| **Query** | One SQL file and a JSON definition, with a generated form and results. |
| **Page** | A C# class with its own SQL files and template, for when one query isn't enough. |
| **Target** | A named database connection: `accounts`, `payments` or `synapse`. |
| **Explore** | The tab for finding a user or an organisation. |
| **Dashboard** | The page that shows progress towards each deadline in a registration year. |
