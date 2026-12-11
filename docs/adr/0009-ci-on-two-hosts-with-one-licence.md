**English** · [Magyar](0009-ci-on-two-hosts-with-one-licence.hu.md)

# 0009. CI on GitHub and GitLab with one Unity licence seat

- **Status:** Accepted
- **Decided:** 2026-12-03 (`758ed46`, `e67a022`, `af7e56f`)
- **Recorded:** 2026-12-05

**In short:** Both GitHub and GitLab run all Unity checks in one job per pipeline, so one licence seat is enough; player builds run on demand.

## Context

The repository is hosted on both GitHub and GitLab, and the checks only protect the project if they run on every
push. Unity in CI needs a licence. Unity Personal has no token-based activation and allows only a few concurrent
activations, shared with the developer's own machines. The runners are the free hosted ones.

## Options considered

| Option | For | Against |
|---|---|---|
| CI on one host only | Half the configuration. | The other mirror has no checks; a push there is unverified. |
| A separate job per check (tagger, export, render, playthrough) | Clear failures per job. | Each job activates Unity: several seats at once, and minutes of startup per job. |
| Player builds on every push | Catches build-only bugs early. | Several minutes and a licence seat per target per push. |
| **Both hosts; one Unity job per pipeline; builds on demand** | Every push is checked on both hosts within the seat limit. | Two configurations to keep in step; failures are found in one long test job. |

## Decision

- Both hosts run the Unity tests in GameCI Docker images with the same scripts (`ci/`).
- All Unity checks are EditMode or PlayMode tests, so one job per pipeline runs them all with a single activation.
  Seat use is serialized: `concurrency: unity-license` on GitHub, `resource_group: unity-license` on GitLab.
- The translation QA rules run in their own job on every push; they need Python only, not a licence.
- Player builds (WebGL, Linux, Windows) run on GitHub only, on demand and for `v*` tags.
- Credentials live only in masked CI secrets. On GitLab they are also protected, so Unity jobs run on protected refs
  only, never on merge requests from forks; on GitHub, fork pull requests skip the job.

## Consequences

- Every push to `main` is tested on both hosts, with test reports, the playthrough report and screenshots as
  artifacts.
- Differences between the hosts had to be handled once: GitLab jobs cannot pass `--shm-size`, so the job enlarges
  `/dev/shm` itself; screenshots render under `xvfb-run` there.
- A build-only bug can reach `main`; the local WebGL trial before a release covers this
  ([ADR 0008](0008-localizer-tolerates-unloaded-tables.md)).
- Changing the Unity password or rotating the licence means updating both hosts ([CI.md](../CI.md)).
