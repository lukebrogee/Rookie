# New Session Instructions for Claude

Claude owns the whole application: UI, backend, Docker setup, tests, and documentation.

## Project Context

Rookie is a self-hosted AI chat web app (.NET 10, Blazor) that talks to Ollama. Read these before starting work:

- [PROJECT.md](../PROJECT.md): what Rookie is, tech stack, architecture, decisions
- [docs/UI.md](../docs/UI.md): layout and behavior
- [docs/branding.md](../docs/branding.md): colors, fonts, shapes
- [docs/architecture.md](../docs/architecture.md): folders, send flow, debugging
- [docs/web-search.md](../docs/web-search.md): search setup, behavior and limits
- [docs/security.md](../docs/security.md): protections and server setup
- [docs/memory.md](../docs/memory.md): memory across chats
- [docs/database.md](../docs/database.md): PostgreSQL setup and what is stored
- [TODO.md](../TODO.md): deferred and upcoming work

## Required New-Session Workflow

When the user gives a prompt, complete the following steps before writing or editing implementation code:

1. Briefly restate the requested change and the current understanding of the problem in the conversation window. Include a concise explanation of the reasoning or approach being considered; do not present private hidden chain-of-thought.
2. Inspect the relevant repository context, including the project documents above and applicable files under `.github/`, and identify the code path, tests, or documentation that matters.
3. Provide a report containing:
	- The proposed plan.
	- The files planned for editing or adding.
	- Any discrepancies between the user's prompt and the project documents or the guidance in the `.github/` folder.
	- Any questions, assumptions, or decisions that require the user's input.
4. Stop and wait for the user's feedback on every discrepancy and question, plus any additional notes.
5. Do not write implementation code, modify implementation files, or add files until the user explicitly approves starting the work. Approval may be given after the report or in a later message that clearly says the agent is allowed to write code.
6. After approval, implement the agreed plan, validate the changes, update the project documents, and report what was changed and what checks were run.

## Approval Rule

A report is not approval. Until explicit approval is received, agents must remain in analysis and repository-inspection mode and must not make implementation edits.

## Validation

- `dotnet build` must succeed.
- `dotnet test` must pass.
- For UI changes, run the app and check the change in a browser.
- For Docker changes, build the image and start the container.

## Keeping Context Current

- Record new decisions in `PROJECT.md`.
- When adding or changing a feature, check that [rookie.md](../src/Rookie.Web/Instructions/rookie.md), Rookie's description of itself, still says what it can and cannot do. Include any change to it in the report.
- Record UI changes in `docs/UI.md`, and color or font changes in `docs/branding.md`.
- Record structural changes in `docs/architecture.md`.
- Add deferred ideas to `TODO.md` and check off finished ones.
- Create a new `.md` file under `docs/` when a topic outgrows these, and link it here.
