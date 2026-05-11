# Stacked PRs (Plan A)

The solution file intentionally lists **one project per PR** so each PR stays reviewable and `dotnet build` on the solution stays valid.

Do **not** use `git add .`. Stage only the paths listed for each PR.

## PR1 — Scaffold + IndexSetup + infra

**Branch:** e.g. `pr/01-index-setup` from `main`

**Stage:**

- `.gitignore`
- `.env.example`
- `README.md`
- `requirements.txt`
- `notebooks/`
- `data/`
- `infra/`
- `docs/stacked-prs.md`
- `FoundryRagPipeline.slnx` (IndexSetup only)
- `src/IndexSetup/`

**Do not stage yet:** `src/KnowledgeBase/`, `src/Agent/`

**Validate:** `dotnet build`

---

## PR2 — KnowledgeBase (after PR1 merges)

**Branch:** e.g. `pr/02-knowledge-base` from updated `main`

**Replace** `FoundryRagPipeline.slnx` with the version that includes **IndexSetup + KnowledgeBase** (see below).

**Stage:**

- `FoundryRagPipeline.slnx`
- `src/KnowledgeBase/`

**Validate:** `dotnet build`

### `FoundryRagPipeline.slnx` for PR2

```xml
<Solution>
  <Folder Name="/src/" />
  <Folder Name="/src/IndexSetup/">
    <Project Path="src/IndexSetup/FoundryRagPipeline.IndexSetup.csproj" />
  </Folder>
  <Folder Name="/src/KnowledgeBase/">
    <Project Path="src/KnowledgeBase/FoundryRagPipeline.KnowledgeBase.csproj" />
  </Folder>
</Solution>
```

---

## PR3 — Agent (after PR2 merges)

**Branch:** e.g. `pr/03-agent` from updated `main`

**Replace** `FoundryRagPipeline.slnx` with the **full** three-project version (see below).

**Stage:**

- `FoundryRagPipeline.slnx`
- `src/Agent/`

**Validate:** `dotnet build`

### `FoundryRagPipeline.slnx` for PR3 (final)

```xml
<Solution>
  <Folder Name="/src/" />
  <Folder Name="/src/Agent/">
    <Project Path="src/Agent/FoundryRagPipeline.Agent.csproj" />
  </Folder>
  <Folder Name="/src/IndexSetup/">
    <Project Path="src/IndexSetup/FoundryRagPipeline.IndexSetup.csproj" />
  </Folder>
  <Folder Name="/src/KnowledgeBase/">
    <Project Path="src/KnowledgeBase/FoundryRagPipeline.KnowledgeBase.csproj" />
  </Folder>
</Solution>
```

---

## Optional PR4

README polish, CI, tests — no solution change required unless you add projects.
