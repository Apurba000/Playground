# Interview Preparation: Senior Back-end / Full-stack Engineer

**Stack in the job description:** C#, ASP.NET Core, EF Core, SQL Server, REST, Angular, TypeScript
**New information:** the client is designing a microservice solution that the team will work on
**Prepared:** 21 Dec 2026, from the job description, your CV, and your code in the Beacon and Aristopharma repositories

> **Private notes.** This file has internal project details. In the interview, say "a pharma sales platform" instead of client names, and never show code, URLs or data.

## Contents

1. [Study order](#1-study-order)
2. [Your position and introduction](#2-your-position-and-introduction)
3. [Your challenge stories](#3-your-challenge-stories)
4. [Microservices](#4-microservices)
5. [Database](#5-database)
6. [.NET, EF Core and API design](#6-net-ef-core-and-api-design)
7. [Front end](#7-front-end)
8. [Logical questions](#8-logical-questions)
9. [Testing, CI/CD and team questions](#9-testing-cicd-and-team-questions)
10. [Questions to ask the client](#10-questions-to-ask-the-client)
11. [Final checklist](#11-final-checklist)
12. [Study links](#12-study-links)

---

## 1. Study order

Work from the top. If time runs out, you will have covered the most important parts.

| Order | Topic | Time | You are ready when you can… |
|---|---|---|---|
| 1 | Stories A and B (section 3) | 2 h | tell each one in 2 minutes, then answer its follow-up questions |
| 2 | Microservices (section 4) | 3 h | draw the design exercise and explain outbox, saga and idempotency |
| 3 | Database (section 5) | 3 h | write the practice queries without looking |
| 4 | .NET and EF Core (section 6) | 2 h | answer every question in 3–4 sentences |
| 5 | Front end (section 7) | 2 h | explain RxJS operators, change detection and signals |
| 6 | Logical questions (section 8) | 1.5 h | talk through your thinking aloud while solving |
| 7 | Introduction, team questions, questions to ask | 1 h | say them naturally, without reading |

**Only a few hours left?** Do orders 1 and 2, then the "Must know" lists in sections 5 and 7.

---

## 2. Your position and introduction

### Strong points

- Integration with ERP systems (IFS, SAP) and large data volumes
- Background processing, bulk data and stored procedures, with real code to talk about
- Finding production problems by evidence
- Both back end and Angular in the same feature (the bulk upload)

### Points they may challenge

| They may ask | Honest answer |
|---|---|
| "Do you have 5 years of .NET?" | Your CV shows .NET projects from Aug 2025. Do not claim 5 years. Use the answer below. |
| "Have you built microservices?" | Your two main projects are layered monoliths. Say so, then show the distributed problems you have solved (section 4.1). |
| "How strong is your Angular?" | Describe the upload feature you built: service, polling, progress bar, error download. |

**Answer for the .NET years:**

> "I have more than five years in enterprise software. My .NET work has been full-time on pharma sales platforms: background jobs, SQL Server and Oracle, and ERP integration. Before that I worked with Java and Android, so design principles, testing and API thinking came with me."

**60-second introduction:**

> "I'm a senior software engineer at Brain Station 23, with over five years there. Recently I've worked on sales-force platforms for pharma companies, using ASP.NET Core, EF Core, SQL Server, Oracle and Angular. The part I enjoy most is moving large amounts of data safely between systems. For example, I designed a discount sync from an ERP for 700,000 customers, and I turned a slow Excel upload into a background job that processed 50,000 rows in under 20 seconds in our load test. I also review code and help other developers. I'm interested in this role because your team is designing the new solution now, and I'd like to help shape it."

---

## 3. Your challenge stories

Use this order each time: **problem → options → decision → result → what I would improve**. The last part shows seniority.

### Story A: Customer discount sync from the ERP (Beacon)

*Source: `19-CustomerDiscount-SolutionDesign.md`, `CustomerProductDiscountSyncJob.cs`, `DiscountService.cs`, `spUpsertCustomerProductDiscounts`. The commits are yours.*

**Problem.** Sales reps needed to see each customer's discount per product in the mobile app. The data lives in the IFS ERP. There are 700,000 customers and up to 1,500 products, so the worst case is about 1.05 billion rows.

**What made it hard**

- The ERP can fail or send bad rows.
- It sends several rows for the same customer and product.
- A rep must see only their own customers and their own business unit.
- One request from a regional manager could return over a million rows (estimate).

**How I solved it**

```mermaid
graph LR
    J[Hangfire job, nightly] --> I[IFS API<br/>paged, 20,000 rows]
    I --> S[(Staging table)]
    S --> P[Stored procedure<br/>insert, update, skip]
    P --> L[(Live table)]
    P -.-> R[(Rejects + run log)]
    A[Mobile app] --> E[API: territory and<br/>business unit filter] --> L
```

| Decision | Why |
|---|---|
| Rolling 30-day window, not "since last run" | A failed night repairs itself on the next run |
| Staging table, then one set-based procedure | Avoids loading millions of rows into C# memory |
| Update only changed rows (`EXISTS … EXCEPT`) | Running the same data twice writes nothing, so it is idempotent. `EXCEPT` also compares NULLs correctly |
| Never delete or rebuild the live table | A failed run leaves the old data working |
| Clustered key `(CustomerId, ProductCode, Division)` | One customer's rows sit together, so a lookup is one seek |
| Latest `VALID_FROM` wins; exact ties are rejected | A clear rule instead of a random winner |
| Stream the response (`QueryUnbufferedAsync` + `IAsyncEnumerable`) | Memory stays flat for large users |
| Territory ids sent as one string with `STRING_SPLIT` | One query plan instead of a new plan for each list size |

**What I changed along the way.** The first design calculated discounts inside orders. When the business confirmed the screen was view-only, I removed that and made the design much smaller. Later, real ERP data showed negative values, group codes and one row per division, so I changed the key and removed the wrong validation.

**2-minute version:**

> "Reps needed to see customer discounts that live in the ERP, for 700,000 customers. I designed a nightly job that pulls the last 30 days of changes, stages them, and calls one stored procedure. It inserts new rows, updates only changed ones and skips the rest. That makes it idempotent, so a failed night repairs itself. Bad rows go to a reject table with a reason, and each run records its counts. For reading, I chose a clustered key that keeps one customer's rows together, and I stream the response so memory stays flat. The biggest lesson was that the feature was view-only. Confirming that early removed most of the complexity."

**Follow-up questions**

1. **Why not `MERGE`?** Separate `UPDATE` and `INSERT` in one transaction are easier to read and count. `MERGE` also needs care with concurrency and has a history of bugs.
2. **Why a stored procedure and not EF Core?** The work touches every staged row. A set-based query does it in the database; EF Core would load and track the rows.
3. **What if the procedure fails halfway?** `XACT_ABORT` rolls back the update and insert together. The live table keeps its old values and the run is marked `Failed`.
4. **What if one page fails?** HTTP errors are retried three times. If the page still fails, it is logged and the run continues. The next nightly run offers those rows again, if they changed in the last 30 days.
5. **How do you secure it?** The server finds the user's territories and business units. The client cannot ask for others. An empty list returns nothing; the filter is never skipped.

**Weak points: know these before they find them**

| Weak point | What to say |
|---|---|
| A page that fails during a **full load** may contain rows that have not changed for months. The nightly run will not bring them back, yet the run is marked `Succeeded`. | "I would add a `PartiallySucceeded` status, compare received rows with the ERP count, and retry only the failed pages." |
| The "already running" guard is a static flag, so it works in **one process only**. (The design document says `SemaphoreSlim`; the code uses `lock` with a flag.) | "With more than one instance I would use a database lock or Hangfire's distributed lock." |
| If the ERP stops sending a removed discount, the old one stays visible. | "I raised this as an open question. We need a delete signal, or a periodic full comparison." |
| Page-number paging can miss rows if data changes during the pull. | "I would prefer a cursor or a fixed snapshot time from the ERP." |
| Business units come from the login token, so a change appears only after the next refresh. | "That was a deliberate choice to avoid a lookup on every request." |

**Status:** the design document says *implemented, pending UAT*. Do not say it is live unless that has changed. Table sizes and response sizes are estimates, not measurements.

---

### Story B: Fast bulk upload (Aristopharma)

*Source: plan `46-fast-bulk-upload-plans.md`, `UploadJobProcessor.cs`, `DoctorService.UploadJob.cs`, `OracleBulkExtensions.cs`.*

> **Be careful about ownership.** The document you gave me, plan 28, is the **first version**, and Git shows a teammate committed it. Your work is **plan 46**, the background-job redesign: Git shows you as author of almost all of that code. Say: *"A colleague built the first version. I redesigned it for large files."*

**Problem.** Admins upload Excel files of doctors and their chambers. The first version checked and saved the file inside web requests. The new goal was 50,000 rows in about a minute, without the user waiting on the page.

**How I solved it**

```mermaid
graph LR
    U[Admin uploads file] --> A[API saves job + file<br/>returns job id]
    A --> Q[In-memory queue]
    Q --> B[BackgroundService]
    B --> S[Stage rows] --> C[Load reference data<br/>check rows in memory]
    C -->|any error| X[Save nothing<br/>offer error file]
    C -->|all valid| W[Bulk write<br/>one transaction]
    T[Angular top bar] -.->|poll every 2.5 s| A
```

| Decision | Why |
|---|---|
| Return a job id at once, work in the background | No request timeout, and the user can continue working |
| The job table is the source of truth; the queue only holds ids | After a restart, queued jobs run again and interrupted ones are marked failed |
| Load reference data in groups of 1,000, then check in memory | Replaces one or more queries **per row** with a few queries per group |
| Oracle array binding, 5,000 rows per call | Far fewer round trips |
| All or nothing, in one transaction | No half-saved files |
| Error file = the user's own file plus an `Errors` column | They fix it and upload the same file again |
| Progress is saved on a **separate connection** | The main work is in one long transaction, so its changes are invisible until commit |
| Reuse the existing validation rules | One set of rules for the form and the upload |

**Result.** In the 50,000-row dry run, the total time was **10.7 to 17.0 seconds** (measured 14 Oct 2026, on the development database, rolled back at the end). Tests also compared the old and new versions to prove they give the same errors and the same saved data. The same job design was later reused for other uploads.

**2-minute version:**

> "Admins upload doctor data in Excel. The first version worked for small files, but we needed 50,000 rows. The main cost in that kind of work is database round trips per row. I moved it to a background job. The API saves the file and returns a job id immediately. A background service stages the rows, loads all reference data in groups, checks everything in memory, and writes in bulk in one transaction. If any row has an error, nothing is saved and the user downloads their file with an error column. In our load test, 50,000 rows took 11 to 17 seconds. I also wrote tests that compare the old and new results, because faster is useless if it is different."

**Follow-up questions**

1. **Why `BackgroundService` and a channel, not RabbitMQ or Hangfire?** There is one app and one job at a time. The job table already gives durability. A broker would add something to operate without a clear benefit yet.
2. **How do you use a scoped `DbContext` in a singleton service?** Create a scope with `IServiceScopeFactory` for each job.
3. **What happens if two admins upload together?** Creating a job takes a short table lock, checks for an active job, and refuses the second one with a clear message.
4. **What happens if the server restarts?** The transaction rolls back, so nothing is saved. On start-up, running jobs are marked failed and queued jobs are put back in the queue.
5. **Why polling and not SignalR?** Polling every 2.5 seconds is simple and enough for a few admins. For many users or instant updates I would use SignalR.
6. **How do you avoid SQL injection when you build SQL?** Values are always bound parameters. Table and column names come from the EF Core model, never from the user.

**Weak points**

| Weak point | What to say |
|---|---|
| The doctor table lock starts **before** the checking step, so creating a doctor elsewhere waits until the job ends. (The plan said write step only.) | "It guarantees that nothing changes between check and write. To shorten it, I would check without the lock, then lock and re-check only the unique keys." |
| It assumes **one server**. On start-up, an instance marks every running job as failed, even one owned by another instance. | "With several instances I would add an owner and a heartbeat to each job, or move to a message broker." |
| All rows are held in memory, with a 30 MB file limit. | "Fine at this size. For millions of rows I would process in batches." |
| You have no recorded "before" time. | Do not invent one. Say: "I have the new timing, but we did not record a comparable old one." |

---

### Story C: Two production bugs found by evidence (Beacon)

These are short, strong answers to *"Tell me about a difficult bug."*

**C1. New records saved as inactive after a framework upgrade**

- **Symptom:** 147 territories were inactive in production, and nobody had deactivated them.
- **Investigation:** audit records showed they were *created* inactive. Query Store showed no manual update. All of them were created after the .NET 10 release.
- **Cause:** the column had a database default of `true`, but the C# property was `false`. EF Core 6 left the column out of the `INSERT`, so the database default applied. EF Core 10 sends `false` explicitly.
- **Fix:** set the C# default to `true` on the four affected entities, after checking all 20 similar properties. I added 7 tests.
- **Lesson:** after a major upgrade, test the *generated SQL* for default values, not only that the project compiles.
- **Status in the plan:** the code fix is done. Check whether the production data was corrected before you say so.

**C2. Stale territory list after a user sync**

- **Symptom:** the web panel showed a user's new territory, but the mobile app did not. Clearing the cache fixed it.
- **Cause:** the sync had moved from a web request into a background job. A job filter threw an error when there was no `HttpContext`, so the cache was never cleared. The error was caught, and the run was reported as completed with zero changes.
- **Fix:** run the cache clear directly in the sync job, report failures honestly, detect stuck runs, and add an admin "clear cache" action.
- **Lesson:** a swallowed exception is worse than a crash. Also, code that depends on `HttpContext` breaks when it moves to a background job.
- **Status in the plan:** the global job-filter fix was postponed as phase 2.
- **If they ask who caused it:** the document links the bug to your own commit ("add : User sync Job Run"). Own it: *"I introduced it when I moved the sync to a job, and I fixed it."* That is a strong answer.

### Story D: Moving credit limits from customer to territory (Beacon, design only)

Use this for *"How do you make a breaking change safely?"* The design uses a new table, a new ERP endpoint (v2) beside the old one, and one release with a forced app update. The document's status is **draft**, so present it as a design, not as finished work.

---

## 4. Microservices

### 4.1 Be honest, then connect it to your work

> "My recent systems are layered monoliths, not microservices. But I have worked on many of the same problems: unreliable external systems, idempotent processing, background jobs, eventual consistency and separate read models. I also know which parts of my designs would need to change with several instances."

| Microservice idea | What you have already done |
|---|---|
| Idempotent processing | Discount sync: running the same data twice writes nothing |
| Eventual consistency | The app shows ERP data with a "synced at" time |
| Asynchronous work | Upload job: return an id, process later, report status |
| Retry | HTTP retry policy (Polly) and Hangfire job retry |
| Dead-letter queue | Reject table with a reason for each row |
| Correlation id | One run id across the run log and the job logs |
| Read model (CQRS) | The platform keeps MongoDB read copies of customer data |
| Contract versioning | Customer API v2 beside v1 |

### 4.2 Must-know topics

- [ ] When to use microservices, and when **not** to
- [ ] Finding service boundaries: bounded contexts and business capabilities
- [ ] One database per service, and how to query across services
- [ ] Synchronous (REST, gRPC) or asynchronous (events, commands)
- [ ] Message broker basics: queue, topic, consumer group, acknowledgement, dead-letter queue
- [ ] At-least-once delivery and idempotent consumers
- [ ] Transactional outbox
- [ ] Saga: choreography or orchestration, and compensating actions
- [ ] Resilience: timeout, retry with backoff and jitter, circuit breaker, bulkhead
- [ ] API gateway and Backend for Frontend (BFF)
- [ ] Security: OAuth 2.0 / OpenID Connect, JWT, service-to-service authentication
- [ ] Observability: logs, metrics, traces, correlation id, OpenTelemetry
- [ ] Docker, Kubernetes basics, health checks (liveness and readiness)
- [ ] Safe release: contract tests, API versions, blue-green, canary
- [ ] Moving from a monolith: strangler fig pattern

### 4.3 Questions and answers

**1. When would you not use microservices?**
With a small team, an unclear domain, or no need to scale or release parts separately. A modular monolith is simpler to build, test and debug. I would start with clear modules and split when there is a real reason.

**2. How do you decide service boundaries?**
By business capability, not by table or technical layer. Data that must change together in one transaction belongs in one service. If two services always change together, the boundary is probably wrong.

**3. Why one database per service?**
So each service can change its schema and release alone. A shared database creates hidden coupling. The cost is no cross-service joins or simple transactions.

**4. How do you show data from three services on one screen?**
Either API composition (a gateway or BFF calls all three) or a read model kept up to date by events. Composition is simpler. A read model is better for heavy lists, filtering and reports.

**5. REST, gRPC or messaging?**
REST for public and browser APIs. gRPC for fast internal calls. Messaging when the caller does not need an immediate answer, or when several services react to one event.

**6. What is the dual-write problem? How does the outbox solve it?**
You save an order and then publish an event. If the app crashes between the two, the event is lost. With an outbox, the order and the event are saved in **the same database transaction**. A separate process then publishes the event. It may publish twice, so consumers must be idempotent.

```sql
CREATE TABLE dbo.OutboxMessages (
    Id          uniqueidentifier NOT NULL PRIMARY KEY,
    Type        nvarchar(200)    NOT NULL,
    Payload     nvarchar(max)    NOT NULL,
    OccurredOn  datetime2        NOT NULL,
    ProcessedOn datetime2        NULL
);

-- The consumer saves this row in the same transaction as its own change.
-- A duplicate message breaks the primary key, so it is skipped.
CREATE TABLE dbo.InboxMessages (
    MessageId   uniqueidentifier NOT NULL,
    Consumer    nvarchar(200)    NOT NULL,
    ProcessedOn datetime2        NOT NULL,
    PRIMARY KEY (MessageId, Consumer)
);
```

**7. How do you make a consumer idempotent?**
Record processed message ids, use a natural unique key, or make the operation naturally repeatable (an upsert). My discount sync uses the last way.

**8. Explain a saga with an example.**
Place an order: create order → reserve stock → check credit. If credit fails, release the stock and cancel the order. Each step is a local transaction with a compensating action.
*Choreography:* services react to events; good for short flows. *Orchestration:* one coordinator controls the steps; easier to follow for long flows.

**9. Why not two-phase commit?**
It holds locks across services, reduces availability, and many brokers and databases do not support it.

**10. What does eventual consistency mean for the user?**
Data may be old for a short time. Design for it: show "processing" or a last-updated time, as I did with the discount screen. Do not use it where the business needs an immediate, exact answer.

**11. A downstream service is slow. How do you protect yours?**
Set a short timeout. Retry only temporary errors on safe operations, with backoff and jitter. Use a circuit breaker to stop calling after repeated failures. Return cached or partial data where possible.

**12. Can retries make things worse?**
Yes. If three layers each make 3 attempts, one request can become 27 calls to the last service. Retry in one layer, add jitter, and set a retry limit.

**13. How do you handle message order?**
Do not depend on global order. Partition by a key such as order id, and put a version number in the event so an old message can be ignored.

**14. What is a poison message?**
A message that always fails. After a few attempts, move it to a dead-letter queue, raise an alert, and allow a replay after the fix.

**15. How do you find the cause of a slow request across six services?**
Distributed tracing with OpenTelemetry. One trace id follows the request, and the trace shows which step took the time. Then check that service's logs using the same id.

**16. How do services trust each other?**
The gateway checks the user token, and **each service checks it again** and applies its own authorization. Service-to-service calls use client credentials or mutual TLS. Being inside the network is not enough.

**17. How do you change an API or event without breaking others?**
Add optional fields; do not rename or remove. For a breaking change, run v1 and v2 together, move consumers, then remove v1. Contract tests catch mistakes in the pipeline.

**18. What is the difference between liveness and readiness?**
Liveness: "Should this container be restarted?" Readiness: "Can it receive traffic now?" Do not check the database in liveness, or one database problem will restart every container.

**19. How do you split an existing monolith?**
Strangler fig: put a gateway in front, choose one low-risk capability with clear data, move it, send traffic to it, then repeat. Move the data ownership too, or you only have a distributed monolith.

**20. What is a distributed monolith?**
Services that must be released together, share a database, or make long chains of synchronous calls. It has the costs of both styles.

### 4.4 Design exercise: practise on paper (20 minutes)

> "Design a sales order system for 5,000 field reps. It takes orders from a mobile app, checks stock and credit, and sends orders to an ERP that is sometimes offline."

```mermaid
graph TD
    M[Mobile / Angular] --> G[API gateway / BFF]
    G --> O[Order service]
    G --> C[Customer service]
    G --> P[Product and price service]
    O -->|outbox| B{{Message broker}}
    B --> K[Stock service]
    B --> E[ERP integration service]
    B --> N[Notification service]
    B --> R[Reporting read model]
    E <--> X[(ERP)]
```

**Talk in this order:**

1. **Ask first.** How many orders per minute? Can reps work offline? Must credit block an order, or only warn?
2. **Boundaries.** Explain why Order and Customer are separate, and who owns each piece of data.
3. **Main flow.** The app sends an **idempotency key**, so a retry on a bad network does not create two orders.
4. **ERP offline.** Orders wait in the queue. Only the integration service knows the ERP format. The order shows "Pending ERP".
5. **Failure.** Stock fails → compensate → the order is rejected with a reason, and the rep is notified.
6. **Operations.** Tracing, a dead-letter queue, health checks and dashboards for queue length.
7. **Challenge the design.** "For a small team, I would start with fewer services: Order, ERP integration and Identity. I would split others later."

---

## 5. Database

### 5.1 What you can claim, with proof

| Skill | Your evidence |
|---|---|
| Set-based stored procedure | `spUpsertCustomerProductDiscounts` (SQL Server) |
| Index and key design | Composite clustered key, page compression |
| Window functions | `MAX(...) OVER (PARTITION BY ...)` to find the latest price period |
| Transactions and error handling | `XACT_ABORT`, one transaction for update and insert |
| Bulk loading | `OPENJSON` staging (SQL Server), array binding (Oracle) |
| Concurrency | Table lock to protect unique codes during an upload (Oracle) |
| Plan-cache awareness | `STRING_SPLIT` instead of hundreds of parameters |
| Dapper with EF Core | EF Core for normal work, Dapper for bulk and streaming |
| Schema changes | EF Core migrations; re-runnable Oracle scripts |

**Do not mix them up:** Beacon uses **SQL Server**, Aristopharma uses **Oracle**. The job asks for SQL Server, so start with Beacon.

### 5.2 Must-know topics

- [ ] Clustered, non-clustered, covering and filtered indexes; key column order
- [ ] Execution plans: seek, scan, key lookup, estimated and actual rows
- [ ] Sargable conditions; implicit conversion
- [ ] Parameter sniffing, statistics, Query Store
- [ ] Isolation levels, blocking, deadlocks, `READ COMMITTED SNAPSHOT`
- [ ] ACID, normalization, and when to denormalize
- [ ] CTE, temp table, table variable
- [ ] `ROW_NUMBER`, `RANK`, `DENSE_RANK`, `LAG`, running totals
- [ ] `NOT EXISTS` or `NOT IN` with NULLs
- [ ] Offset or keyset paging
- [ ] Partitioning, archiving and read replicas (the basic idea)

### 5.3 Expected questions

**1. Clustered or non-clustered index?**
A clustered index *is* the table, sorted by its key, so there is only one. A non-clustered index is a separate structure that points back to the row. A covering index contains every column the query needs, so it avoids the key lookup.

**2. You have an index on `(CustomerId, OrderDate)`. Which queries can use it?**
A filter on `CustomerId`, or on `CustomerId` and `OrderDate`, can seek. A filter on `OrderDate` alone cannot seek, because it is not the first column.

**3. How do you fix a slow query?**
Measure first: get the actual plan and the reads. Look for scans on large tables, key lookups, and a big gap between estimated and actual rows. Fix one cause (query, index or statistics), then measure again. I also check what a new index costs on writes.

**4. Why can `WHERE YEAR(OrderDate) = 2026` be slow?**
The function hides the column, so the index cannot seek. Use a range: `OrderDate >= '20260101' AND OrderDate < '20270101'`.

**5. What is parameter sniffing?**
The plan is made for the first parameter value and reused. It may be bad for other values. Compare plans in Query Store. Options: a better index, `OPTION (RECOMPILE)`, `OPTIMIZE FOR`, or splitting the query.

**6. What is a deadlock, and how do you reduce it?**
Two transactions each wait for a lock the other holds; SQL Server ends one of them (error 1205). Use the same table order everywhere, keep transactions short, add the right index, and retry the failed one.

**7. Explain isolation levels.**
*Read uncommitted* allows dirty reads. *Read committed* is the SQL Server default. *Repeatable read* keeps rows you read from changing. *Serializable* also blocks new matching rows. *Snapshot* reads a consistent version without blocking writers, using the version store.

**8. Is `NOLOCK` a good fix for blocking?**
Usually not. It can return uncommitted, missing or duplicate rows. I prefer read committed snapshot, better indexes and shorter transactions.

**9. Temp table or table variable?**
A temp table has statistics and flexible indexes, so it suits larger data. A table variable suits a few rows. My upsert procedure uses temp tables with a unique clustered index.

**10. How do you import 1 million rows?**
Bulk load into a staging table, validate with set-based queries, write in one transaction or in controlled batches, and record rejects. This is what I built for the discount sync.

**11. How do two users approve the same record safely?**
Optimistic concurrency: a `rowversion` column. If it changed, EF Core throws `DbUpdateConcurrencyException` and the second user must reload. Use a unique constraint as the final protection against duplicates.

**12. EF Core, Dapper or a stored procedure?**
EF Core for normal create, read, update and delete. Dapper for special reads and streaming. A stored procedure for heavy set-based work. I have used all three in one project.

**13. When would you denormalize?**
When reads are very frequent and joins are proven to be slow. I then need a clear owner and a way to refresh the copy.

**14. How do you add a required column to a huge live table?**
Add it as nullable, release code that writes it, fill old rows in small batches, then make it required. Old and new code must both work during the release.

**15. How would you design a discount table for 700,000 customers and 1,500 products?**
This is Story A. Talk about the key order, the row count, page compression, and why there is no surrogate id.

### 5.4 Practice queries

*I ran these on SQL Server LocalDB with sample data. Cover the answer and write it yourself first.*

**Q1. Second-highest salary in each department (include ties).**

```sql
WITH Ranked AS (
    SELECT DeptId, Name, Salary,
           DENSE_RANK() OVER (PARTITION BY DeptId ORDER BY Salary DESC) AS rnk
    FROM   dbo.Employees
)
SELECT DeptId, Name, Salary
FROM   Ranked
WHERE  rnk = 2
ORDER BY DeptId, Name;
```

**Q2. The latest order of each customer.**

```sql
WITH LastOrder AS (
    SELECT CustomerId, Id, OrderDate, Amount,
           ROW_NUMBER() OVER (PARTITION BY CustomerId ORDER BY OrderDate DESC, Id DESC) AS rn
    FROM   dbo.Orders
)
SELECT CustomerId, Id, OrderDate, Amount
FROM   LastOrder
WHERE  rn = 1
ORDER BY CustomerId;
```

**Q3. Customers with no order since a date.** Why not `NOT IN`? If the subquery returns one NULL, `NOT IN` returns no rows at all.

```sql
SELECT c.Id, c.Name
FROM   dbo.Customers c
WHERE  NOT EXISTS (SELECT 1 FROM dbo.Orders o
                   WHERE o.CustomerId = c.Id AND o.OrderDate >= '20261001')
ORDER BY c.Id;
```

**Q4. Monthly sales, running total and change from the previous month.**

```sql
WITH Monthly AS (
    SELECT DATEFROMPARTS(YEAR(OrderDate), MONTH(OrderDate), 1) AS SalesMonth,
           SUM(Amount) AS Total
    FROM   dbo.Orders
    GROUP BY DATEFROMPARTS(YEAR(OrderDate), MONTH(OrderDate), 1)
)
SELECT SalesMonth, Total,
       SUM(Total) OVER (ORDER BY SalesMonth ROWS UNBOUNDED PRECEDING) AS RunningTotal,
       Total - LAG(Total) OVER (ORDER BY SalesMonth)                  AS ChangeFromPrevious
FROM   Monthly
ORDER BY SalesMonth;
```

**Q5. Employees present 3 or more days in a row (gaps and islands).** In a run of consecutive days, *date minus row number* stays the same.

```sql
WITH Numbered AS (
    SELECT EmpId, WorkDate,
           DATEADD(DAY, -ROW_NUMBER() OVER (PARTITION BY EmpId ORDER BY WorkDate), WorkDate) AS grp
    FROM   dbo.Attendance
)
SELECT EmpId, MIN(WorkDate) AS StartDate, MAX(WorkDate) AS EndDate, COUNT(*) AS DaysInRow
FROM   Numbered
GROUP BY EmpId, grp
HAVING COUNT(*) >= 3
ORDER BY EmpId, StartDate;
```

**Q6. Fast paging for a large table (keyset paging).** `OFFSET` must read and skip every earlier row. Keyset paging seeks to the last row you saw.

```sql
DECLARE @LastDate date = '20261105', @LastId int = 4;

SELECT TOP (3) Id, OrderDate, Amount
FROM   dbo.Orders
WHERE  OrderDate < @LastDate OR (OrderDate = @LastDate AND Id < @LastId)
ORDER BY OrderDate DESC, Id DESC;
```

**Q7. Upsert: update changed rows, insert new rows, skip the rest** (the idea in Story A).

```sql
SET XACT_ABORT ON;
BEGIN TRAN;

UPDATE d
SET    d.Discount = s.Discount, d.ValidTo = s.ValidTo
FROM   dbo.Discounts d
JOIN   dbo.DiscountStaging s ON s.CustomerId = d.CustomerId AND s.ProductCode = d.ProductCode
WHERE  EXISTS (SELECT d.Discount, d.ValidTo EXCEPT SELECT s.Discount, s.ValidTo);  -- safe with NULL

INSERT INTO dbo.Discounts (CustomerId, ProductCode, Discount, ValidTo)
SELECT s.CustomerId, s.ProductCode, s.Discount, s.ValidTo
FROM   dbo.DiscountStaging s
WHERE  NOT EXISTS (SELECT 1 FROM dbo.Discounts d
                   WHERE d.CustomerId = s.CustomerId AND d.ProductCode = s.ProductCode);

COMMIT;
```

### 5.5 My database preparation

- [ ] Write Q1–Q7 by hand, without help
- [ ] Open one slow query in SSMS, turn on the actual plan and `SET STATISTICS IO ON`, and explain what you see
- [ ] Create a deadlock with two SSMS windows, then fix it by using the same table order
- [ ] Explain `spUpsertCustomerProductDiscounts` step by step, aloud
- [ ] Explain why `(CustomerId, ProductCode, Division)` has that order
- [ ] Explain the difference between your SQL Server and Oracle work in one minute

---

## 6. .NET, EF Core and API design

**1. Explain the DI lifetimes.**
Transient: new each time. Scoped: one per request. Singleton: one for the app. A singleton must not hold a scoped service such as `DbContext`. My background service creates a scope for each job.

**2. What does `async`/`await` do?**
It frees the thread while waiting for I/O, so the server can handle more requests. It does not make one query faster. Avoid `.Result` and `.Wait()`: they block threads and can exhaust the thread pool.

**3. Why can you not use `await` inside `lock`?**
The code after `await` may continue on another thread, and a lock belongs to one thread. The compiler refuses it. Use `SemaphoreSlim.WaitAsync()`.

**4. What is the middleware order for security?**
Exception handling first, then routing, CORS, authentication, authorization, then endpoints. Authentication asks "who are you?"; authorization asks "may you do this?"

**5. How do you solve N+1 queries?**
Project to a DTO with `Select`, or use `Include`. Use a split query when several collections multiply the rows. Check the generated SQL in the logs.

**6. When do you use `AsNoTracking`?**
For read-only queries. EF Core skips change tracking, so it uses less memory and time.

**7. `IEnumerable` or `IQueryable`?**
`IQueryable` builds SQL and filters in the database. `IEnumerable` filters in memory. Calling `ToList()` too early loads the whole table.

**8. Is `DbContext` thread-safe?**
No. Do not run two queries on the same context in parallel. Use a separate context for each, for example with `IDbContextFactory`.

**9. What makes a good REST API?**
Clear resource names, correct status codes, validation, paging, versioning, and one error format (`ProblemDetails`). `PUT` and `DELETE` should be idempotent. For `POST`, use an idempotency key when duplicates are harmful.

**10. Which status code: 400, 401, 403, 404, 409 or 422?**
400 bad request; 401 not logged in; 403 not allowed; 404 not found; 409 conflict, such as a duplicate or a concurrent edit; 422 valid format but it breaks a rule. A long job can return 202 with a status URL.

**11. How do JWT and refresh tokens work?**
A short-lived signed access token is sent with each request. A refresh token gets a new one and can be revoked. A JWT is signed, not encrypted, so never put secrets in it. Role changes appear only in a new token, as in my business-unit filter.

**12. Explain clean architecture.**
Dependencies point inward. The domain and use cases do not know about EF Core or HTTP. This makes business rules easy to test. The Beacon solution uses this structure: Domain, Application, Infrastructure and Host.

**13. Give a real example of a SOLID principle.**
Dependency inversion: the sync job depends on `IDiscountService`, not on Dapper code, so I can test the job with a fake service.

**14. Which design patterns have you used?**
Mediator (requests and handlers), Repository and Specification for queries, and a producer-consumer queue for uploads. Say why each one helped, not only its name.

**15. An API is slow in production. What do you do?**
Check what changed and who is affected. Use metrics and traces to find the slow part: database, external call, CPU or thread pool. Fix the main cause, measure again, then add an alert.

**16. What is the difference between caching in memory and in Redis?**
Memory is fastest but private to one instance, and it is lost on restart. Redis is shared by all instances but needs a network call. With several instances, a memory cache can show different data on each one.

---

## 7. Front end

### 7.1 Your front-end story

You built the upload job service and top-bar indicator in Angular (the first version; teammates extended it later).

> "After an upload starts, a service polls the job every 2.5 seconds and shares the state with RxJS subjects. The top bar shows progress and a popup shows the details. I run the timer outside Angular's zone, so each tick does not re-render the whole app, and I return to the zone only when data arrives. When the job ends, polling stops and the user gets a message, plus an error file if needed."

**What I would improve now:** the code uses `switchMap`, which cancels a slow poll when the next tick comes, and it stops after one network error. I would use `exhaustMap` and tolerate a failed poll:

```typescript
import { EMPTY, Observable, catchError, exhaustMap, takeWhile, timer } from 'rxjs';

interface Job { id: number; isActive: boolean; }

export function pollJob(getJob: () => Observable<Job>, everyMs = 2500): Observable<Job> {
  return timer(0, everyMs).pipe(
    exhaustMap(() => getJob().pipe(catchError(() => EMPTY))), // skip a failed poll, keep going
    takeWhile((job) => job.isActive, true)                    // true = also emit the final state
  );
}
```

### 7.2 Must-know topics

- [ ] Components, inputs and outputs, lifecycle hooks, content projection
- [ ] Standalone components and `NgModule`
- [ ] Change detection: default, `OnPush`, zone.js and zoneless
- [ ] Signals: `signal`, `computed`, `effect`
- [ ] RxJS: `switchMap`, `concatMap`, `mergeMap`, `exhaustMap`, `debounceTime`, `combineLatest`, `forkJoin`
- [ ] Preventing memory leaks: `async` pipe, `takeUntilDestroyed`
- [ ] Reactive forms, custom and async validators
- [ ] Routing, lazy loading, guards and resolvers
- [ ] HTTP interceptors: token, refresh and error handling
- [ ] Performance: `@for` with `track`, `@defer`, virtual scroll, bundle size
- [ ] TypeScript: generics, union types, type guards, utility types, `unknown` or `any`
- [ ] JavaScript: event loop, closures, `this`, promises
- [ ] Security: XSS, CSRF, where to keep tokens
- [ ] CSS basics: flexbox, grid, responsive design; accessibility basics

### 7.3 Expected questions

**1. `switchMap`, `concatMap`, `mergeMap` or `exhaustMap`?**

| Operator | Behaviour | Use for |
|---|---|---|
| `switchMap` | Cancels the previous request | Search box |
| `concatMap` | One after another, in order | Saving changes in order |
| `mergeMap` | All at the same time | Independent requests |
| `exhaustMap` | Ignores new ones while busy | Save or login button, polling |

**2. What does `OnPush` change?**
Angular checks the component only when an input reference changes, an event happens inside it, the `async` pipe emits, or a signal used in the template changes. So update objects immutably; changing a property inside the same object is not noticed.

**3. Signals or RxJS?**
Signals hold state and update the view precisely. RxJS handles events over time: HTTP, cancelling, debounce. They work together through `toSignal` and `toObservable`.

**4. `computed` or `effect`?**
`computed` creates a value from other signals and caches it. `effect` runs side effects such as logging or saving to local storage. Do not use `effect` to copy one signal into another.

**5. How do you prevent memory leaks?**
Use the `async` pipe or `takeUntilDestroyed()`. Clear timers and event listeners when the component is destroyed.

**6. `Subject`, `BehaviorSubject` or `ReplaySubject`?**
`Subject` has no memory. `BehaviorSubject` keeps the last value and gives it to new subscribers. `ReplaySubject` keeps several. I used a `BehaviorSubject` for the current job and a `Subject` for the "finished" event.

**7. How do you refresh an expired token when five requests fail together?**
In the interceptor, start only one refresh call. The other requests wait for its result, then repeat with the new token. If the refresh fails, log out.

**8. Where do you store tokens?**
Local storage is readable by any script, so XSS can steal the token. A `HttpOnly`, `Secure`, `SameSite` cookie is safer, but it needs CSRF protection. A BFF keeps tokens on the server.

**9. A page with 10,000 rows is slow. What do you do?**
Use server-side paging and filtering first. Then virtual scroll, `track` in `@for`, `OnPush`, and no function calls in the template that do heavy work.

**10. Does a route guard secure the application?**
No. It only improves the user experience. The API must check permission every time.

**11. Reactive or template-driven forms?**
Reactive forms for complex, dynamic or well-tested forms. Template-driven forms for very simple ones.

**12. `unknown` or `any`?**
`any` turns off type checking. `unknown` makes you check the type before you use it, so it is safer for API data.

**13. `interface` or `type`?**
Both describe objects. An interface can be extended and merged. A type can also describe unions, such as `'QUEUED' | 'RUNNING'`.

**14. How should several teams share one front end over microservices?**
Start with one modular Angular app and a BFF. Micro front ends make sense only when several teams must release separately, because they add bundle size, version conflicts and design differences.

**15. What does this print?**

```javascript
console.log('A');
setTimeout(() => console.log('B'), 0);
Promise.resolve().then(() => console.log('C'));
console.log('D');
```

Answer: **A, D, C, B**. Synchronous code runs first, then microtasks (promises), then timers.

### 7.4 Practice task: search box (15 minutes)

Build a search that waits 300 ms, ignores repeated text, cancels old requests, and survives an API error.

```typescript
import { AsyncPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { catchError, debounceTime, distinctUntilChanged, of, switchMap } from 'rxjs';

interface Doctor { id: number; name: string; }

@Component({
  selector: 'app-doctor-search',
  imports: [ReactiveFormsModule, AsyncPipe],
  template: `
    <label for="search">Doctor</label>
    <input id="search" [formControl]="search" />
    @for (d of results$ | async; track d.id) { <p>{{ d.name }}</p> } @empty { <p>No results</p> }
  `,
})
export class DoctorSearchComponent {
  private readonly http = inject(HttpClient);
  readonly search = new FormControl('', { nonNullable: true });

  readonly results$ = this.search.valueChanges.pipe(
    debounceTime(300),
    distinctUntilChanged(),
    switchMap((q) =>
      this.http.get<Doctor[]>('/api/doctors', { params: { q } })
        .pipe(catchError(() => of([] as Doctor[])))   // inside switchMap, so the search stays alive
    )
  );
}
```

**Likely follow-up:** why is `catchError` inside `switchMap`? If it is outside, the first error ends the stream and the search box stops working.

---

## 8. Logical questions

**How to answer:** repeat the question, ask about limits, say a simple solution first, improve it, then test with an edge case. They listen to your thinking more than the final answer.

### 8.1 Reasoning about systems

**1. An import has 50,000 rows. Each row makes 4 database calls of 2 ms. How long does it take, and how do you improve it?**
50,000 × 4 × 2 ms = 400 seconds, nearly 7 minutes, only for round trips. In groups of 5,000 it is 10 calls for each table. This is the reason behind Story B.

**2. An API returns 20,000 rows per page and has 700,001 rows. How many pages?**
36. Use ceiling division: `(count + limit - 1) / limit`. The common mistake `count / limit + 1` gives an extra empty page when the count divides exactly.

**3. A request passes through 5 services, each 99.9% available. What is the total availability?**
0.999⁵ ≈ 99.5%, so about 3.6 hours of downtime a month instead of 43 minutes. This is a reason to avoid long synchronous chains.

**4. A customer clicks "Pay" twice. How do you charge only once?**
The client sends one idempotency key. The server stores it with a unique constraint and returns the first result for the second call. Disabling the button helps, but it is not enough.

**5. A report is right on your machine and wrong in production by one day. What do you check?**
Time zones first: UTC on the server and local time on yours. Then date ranges (use `>= start` and `< next day`), then data differences.

**6. Two servers run the same nightly job. How do you make sure only one works?**
Use a distributed lock (database or Redis) with an expiry, or a scheduler with a single leader. Also make the job idempotent, because locks can fail.

**7. It works for 99 customers and fails for one. How do you investigate?**
Compare the failing data with a working one. Look for NULL, special characters, very large values, duplicates or missing relations. Reproduce it with a test, fix it, and keep the test.

### 8.2 Coding problems

*I compiled and tested these solutions on .NET 10.*

**1. First character that does not repeat.** Time O(n).

```csharp
static char? FirstUnique(string s)
{
    var counts = new Dictionary<char, int>();
    foreach (var c in s) counts[c] = counts.GetValueOrDefault(c) + 1;
    foreach (var c in s) if (counts[c] == 1) return c;
    return null;
}
```

**2. Are the brackets balanced?** Use a stack. Time O(n).

```csharp
static bool IsBalanced(string s)
{
    var pairs = new Dictionary<char, char> { [')'] = '(', [']'] = '[', ['}'] = '{' };
    var stack = new Stack<char>();
    foreach (var c in s)
    {
        if (pairs.ContainsValue(c)) stack.Push(c);
        else if (pairs.TryGetValue(c, out var open) && (stack.Count == 0 || stack.Pop() != open)) return false;
    }
    return stack.Count == 0;
}
```

**3. Two numbers that add up to a target.** Remember what you have seen. Time O(n), not O(n²).

```csharp
static (int, int)? TwoSum(int[] nums, int target)
{
    var seen = new Dictionary<int, int>();
    for (var i = 0; i < nums.Length; i++)
    {
        if (seen.TryGetValue(target - nums[i], out var j)) return (j, i);
        seen[nums[i]] = i;
    }
    return null;
}
```

**4. Merge overlapping date ranges** (leave days, discount periods). Sort by start, then extend or add. Time O(n log n).

```csharp
static List<(int Start, int End)> Merge(IEnumerable<(int Start, int End)> ranges)
{
    var result = new List<(int Start, int End)>();
    foreach (var r in ranges.OrderBy(x => x.Start))
    {
        if (result.Count > 0 && r.Start <= result[^1].End)
            result[^1] = (result[^1].Start, Math.Max(result[^1].End, r.End));
        else
            result.Add(r);
    }
    return result;
}
```

**5. Longest substring without a repeated character.** Sliding window. Time O(n).

```csharp
static int LongestUnique(string s)
{
    var last = new Dictionary<char, int>();
    int start = 0, best = 0;
    for (var i = 0; i < s.Length; i++)
    {
        if (last.TryGetValue(s[i], out var p) && p >= start) start = p + 1;
        last[s[i]] = i;
        best = Math.Max(best, i - start + 1);
    }
    return best;
}
```

**6. LRU cache.** A dictionary finds the item; a linked list keeps the order. Both operations are O(1).

```csharp
class LruCache<TKey, TValue>(int capacity) where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> _map = new();
    private readonly LinkedList<(TKey Key, TValue Value)> _order = new();

    public bool TryGet(TKey key, out TValue? value)
    {
        if (!_map.TryGetValue(key, out var node)) { value = default; return false; }
        _order.Remove(node);
        _order.AddFirst(node);
        value = node.Value.Value;
        return true;
    }

    public void Set(TKey key, TValue value)
    {
        if (_map.Remove(key, out var old)) _order.Remove(old);
        else if (_map.Count == capacity)
        {
            _map.Remove(_order.Last!.Value.Key);
            _order.RemoveLast();
        }
        _map[key] = _order.AddFirst((key, value));
    }
}
```

**Follow-up:** "Is it thread-safe?" No. Add a lock, or use `MemoryCache`.

### 8.3 "What does this print?"

```csharp
var numbers = new List<int> { 1, 2, 3 };
var query = numbers.Where(n => n > 1);
numbers.Add(4);
Console.WriteLine(query.Count());

var actions = new List<Action>();
for (var i = 0; i < 3; i++) actions.Add(() => Console.Write(i + " "));
foreach (var a in actions) a();
```

Answer: **3**, then **3 3 3**.
LINQ runs when you read it, so it sees the added 4. All three lambdas share the same variable `i`, which is 3 at the end. Copy it to a local variable inside the loop to get `0 1 2`.

### 8.4 Classic puzzles

Try each one before you open the answer.

1. **8 balls, one is heavier. Find it with a balance in 2 weighings.**
   <details><summary>Answer</summary>Weigh 3 against 3. If one side is heavier, weigh 1 against 1 from that side; if equal, it is the third. If the first weighing is equal, weigh the last 2 against each other.</details>
2. **3 switches outside a closed room, one bulb inside. You may enter once.**
   <details><summary>Answer</summary>Turn switch 1 on for several minutes, turn it off, turn switch 2 on, then enter. Lit = 2, warm and off = 1, cold and off = 3. (It assumes a bulb that gets hot.)</details>
3. **Four people cross a bridge at night in 1, 2, 5 and 10 minutes. There is one torch, and at most two cross together. What is the shortest time?**
   <details><summary>Answer</summary>17 minutes. 1 and 2 cross (2), 1 returns (1), 5 and 10 cross (10), 2 returns (2), 1 and 2 cross (2).</details>
4. **You have 3-litre and 5-litre jugs. Measure exactly 4 litres.**
   <details><summary>Answer</summary>Fill 5, pour into 3, so 2 remain. Empty 3 and pour the 2 into it. Fill 5 again and top up the 3-litre jug with 1. The 5-litre jug now has 4.</details>
5. **What is the angle between the clock hands at 3:15?**
   <details><summary>Answer</summary>7.5°. The minute hand is at 90°. The hour hand has moved to 97.5°.</details>
6. **25 horses, 5 per race, no stopwatch. What is the minimum number of races to find the top 3?**
   <details><summary>Answer</summary>7. Five races for the groups, one race for the five winners, then one race with 2nd and 3rd from the fastest group, 1st and 2nd from the second group, and 1st from the third group.</details>
7. **1,000 bottles, one is poisoned. How many testers find it in one round?**
   <details><summary>Answer</summary>10. Number the bottles in binary; each tester represents one bit, and 2¹⁰ = 1,024.</details>

---

## 9. Testing, CI/CD and team questions

**1. How do you test?**
Unit tests for rules, integration tests for the database and API (`WebApplicationFactory`), and a few end-to-end tests for main flows. *Your evidence:* xUnit, Moq and FluentAssertions tests for the discount feature, 7 tests for the default-value bug, and Playwright tests that compare the old and new upload.

**2. Unit or integration test for a repository?**
Integration, against the real database engine. The EF Core in-memory provider does not behave like SQL Server: no real constraints, transactions or SQL translation.

**3. Describe your CI/CD.**
Beacon has a Jenkins pipeline that checks out, builds, publishes and deploys to IIS. If they ask for improvements: run the tests in the pipeline, add an approval step for production, and prepare a rollback. **Git shows teammates wrote these pipeline files, so do not claim them.** Say: "A colleague maintains our Jenkins pipeline. I use it for releases, and I can explain each step." Say this only if it is true.

**4. How do you review code?**
First correctness, security and design; then readability. I explain why, separate "must fix" from "suggestion", and also say what is good. Formatting belongs to tools.

**5. How do you mentor?**
Prepare **one real example**: the person's problem, what you did, and how they work now.

**6. You disagree with a colleague about a design. What do you do?**
Write down both options with their costs, test the risky part with a small experiment, and decide together. After the decision, I support it.

**7. Tell me about a mistake.**
Use Story C2: you moved a process to a background job, it broke the cache clearing, and you fixed the cause and the misleading status.

**8. How do you use AI tools?**
> "I use them to plan and to write code faster, but I decide the design, read every change and test it. I am responsible for what I commit."

They may ask about this, because your project plans mention AI-assisted development.

---

## 10. Questions to ask the client

Choose four or five.

1. Is this a new system, or are you splitting an existing one?
2. Which service boundaries are already decided, and what problem led you to microservices?
3. How many teams and developers will work on it? Who owns each service?
4. Which broker, cloud and deployment platform do you plan to use?
5. How will services share data and handle transactions that cross services?
6. Which ERP or external systems must we integrate with?
7. How will you monitor the services, and who supports production?
8. Is the front end one Angular application or several?
9. What should this person achieve in the first three months?

---

## 11. Final checklist

**Confirm these facts. I could not verify them:**

- [ ] Is the discount feature in production now, or still in UAT?
- [ ] Is the new upload in production? (The checked documents show it merged to `dev`.)
- [ ] Do you have any .NET work before Aug 2025? If yes, add it to your CV.
- [ ] Were the 147 inactive territories corrected in production?
- [ ] What is your real part in releases and deployment? (Teammates wrote the Jenkins files.)
- [ ] One real mentoring example, and one disagreement example

**The day before**

- [ ] Say the introduction and Stories A, B and C aloud, with a timer
- [ ] Draw the microservice design once without looking
- [ ] Read the weak-point tables again
- [ ] Prepare a quiet place, camera, microphone and screen sharing; close private windows

**In the interview**

- [ ] Ask one clarifying question before each design answer
- [ ] If you do not know, say: "I haven't used that. This is how I would approach it…"
- [ ] End every story with the result and one improvement

---

## 12. Study links

**Microservices**
- [.NET microservices architecture guide](https://learn.microsoft.com/en-us/dotnet/architecture/microservices/) (start here)
- [Integration events](https://learn.microsoft.com/en-us/dotnet/architecture/microservices/multi-container-microservice-net-applications/integration-event-based-microservice-communications)
- [Database per service](https://microservices.io/patterns/data/database-per-service.html), [Transactional outbox](https://microservices.io/patterns/data/transactional-outbox.html), [Saga](https://learn.microsoft.com/en-us/azure/architecture/patterns/saga)
- [Circuit breaker](https://learn.microsoft.com/en-us/azure/architecture/patterns/circuit-breaker), [HTTP resilience in .NET](https://learn.microsoft.com/en-us/dotnet/core/resilience/http-resilience)
- [Strangler fig](https://learn.microsoft.com/en-us/azure/architecture/patterns/strangler-fig), [CQRS](https://learn.microsoft.com/en-us/azure/architecture/patterns/cqrs)
- [Decompose by subdomain](https://microservices.io/patterns/decomposition/decompose-by-subdomain.html)
- [OpenTelemetry in .NET](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/observability-with-otel), [Health checks](https://learn.microsoft.com/en-us/aspnet/core/host-and-deploy/health-checks)
- [RabbitMQ tutorials](https://www.rabbitmq.com/tutorials), [YARP gateway](https://microsoft.github.io/reverse-proxy/), [gRPC compared with HTTP APIs](https://learn.microsoft.com/en-us/aspnet/core/grpc/comparison)

**Database**
- [Index design guide](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-index-design-guide), [Use The Index, Luke](https://use-the-index-luke.com/)
- [Query Store](https://learn.microsoft.com/en-us/sql/relational-databases/performance/monitoring-performance-by-using-the-query-store), [Query processing](https://learn.microsoft.com/en-us/sql/relational-databases/query-processing-architecture-guide)
- [Locking and row versioning](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide)
- [Window functions: OVER](https://learn.microsoft.com/en-us/sql/t-sql/queries/select-over-clause-transact-sql), [Stored procedures](https://learn.microsoft.com/en-us/sql/relational-databases/stored-procedures/stored-procedures-database-engine)

**.NET and EF Core**
- [Dependency injection](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/dependency-injection), [Middleware](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/middleware/), [Hosted services](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/host/hosted-services)
- [Async programming](https://learn.microsoft.com/en-us/dotnet/csharp/asynchronous-programming/), [API error handling](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/error-handling-api)
- [Efficient querying](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying), [Split queries](https://learn.microsoft.com/en-us/ef/core/querying/single-split-queries), [Concurrency](https://learn.microsoft.com/en-us/ef/core/saving/concurrency)
- [Integration tests](https://learn.microsoft.com/en-us/aspnet/core/test/integration-tests), [Design patterns in C#](https://refactoring.guru/design-patterns/csharp)

**Front end**
- [Signals](https://angular.dev/guide/signals), [Lifecycle](https://angular.dev/guide/components/lifecycle), [Zoneless](https://angular.dev/guide/zoneless), [Performance](https://angular.dev/best-practices/runtime-performance)
- [Reactive forms](https://angular.dev/guide/forms/reactive-forms), [Interceptors](https://angular.dev/guide/http/interceptors), [Route guards](https://angular.dev/guide/routing/route-guards)
- [RxJS operators](https://rxjs.dev/guide/operators), [TypeScript generics](https://www.typescriptlang.org/docs/handbook/2/generics.html), [Type narrowing](https://www.typescriptlang.org/docs/handbook/2/narrowing.html)
