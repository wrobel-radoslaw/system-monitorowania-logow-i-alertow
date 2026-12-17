# Project Overview

## Topic

**Production Machine Log and Alert Monitoring System** — a centralized view of events from simulated machines, with filtering, status handling, and notifications.

## Problem and Goal

An operator should have a single place to inspect events coming from multiple machines, find relevant logs, and see which events require attention. The system uses synthetic data, so the project can be run and demonstrated without access to a production shop floor.

## Functional Scope

- event generation for at least three simulated machines;
- central event storage;
- event list, filters, and detail view;
- event/alert statuses and alert generation rules;
- webhook notifications within the scope defined in the plan;
- local startup and demonstration of the complete end-to-end flow.

Technical details and acceptance criteria are defined in the Trello cards and the agreed contract. This document does not replace those cards and does not claim that the listed features have already been implemented.

## Responsibilities

| Person | Role | Primary Scope |
|---|---|---|
| Radoslaw | PM + DevOps/QA | workflow organization, environment, generator, tests, and automation within assigned tasks |
| Viktoriia | Frontend | dashboard interface, filters, and event/alert views |
| Natalia | Backend | data model, API, persistence, and alert rules |

Tasks should remain within the assigned roles. Collaboration is required when agreeing on contracts and verifying the end-to-end flow, but this does not mean transferring implementation responsibility between roles.

## Schedule

| Stage | Date | Expected Outcome |
|---|---|---|
| Plan presentation | 21.10.2026 | presentation of topic, scope, roles, and schedule; separate card in the `Calendar` list |
| M1 | 21.10–04.11.2026 | skeleton and baseline architecture |
| M2 | 04.11–18.11.2026 | event collection, browsing, and alert handling |
| M3 | 18.11–02.12.2026 | quality, stabilization, and release preparation |

The presentation is not a fourth milestone. Detailed task ordering and completion criteria are maintained in Trello.

## Boundaries

This project is an academic demonstrator. It does not involve connecting real physical machines or building production-grade infrastructure. Optional features must not delay completion of the core flow.
