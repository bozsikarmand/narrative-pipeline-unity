**English** · [Magyar](CI.hu.md)

# CI setup (GitHub Actions + GitLab CI)

Both pipelines run the Unity tests in GameCI Docker images (`unityci/editor:ubuntu-<version>-base-4`).
Unity Personal has no token-based activation, so the pipelines sign in with the maintainer's own Unity
account (decision 2026-12-03). The credentials live only in masked CI secrets/variables.

## 1. Get the licence file (once)

1. Unity Hub → Preferences → Licenses → **Add** → *Get a free personal license*. This writes
   `~/.local/share/unity3d/Unity/Unity_lic.ulf`. (A Hub sign-in alone only creates the newer
   `~/.config/unity3d/Unity/licenses/UnityEntitlementLicense.xml`, which GameCI does not use.)
2. 2FA must be off on the account: a non-interactive sign-in cannot answer it.

## 2. GitHub (Settings → Secrets and variables → Actions)

| Secret | Value |
|---|---|
| `UNITY_LICENSE` | full contents of `Unity_lic.ulf` |
| `UNITY_EMAIL` | Unity account email |
| `UNITY_PASSWORD` | Unity account password |

Secrets are not passed to pull requests from forks; the job is skipped there.

## 3. GitLab (Settings → CI/CD → Variables), all **Masked** and **Protected**

| Variable | Value |
|---|---|
| `UNITY_SERIAL` | serial extracted from the `.ulf` (command below) |
| `UNITY_EMAIL` | Unity account email |
| `UNITY_PASSWORD` | Unity account password |

```bash
grep DeveloperData ~/.local/share/unity3d/Unity/Unity_lic.ulf | sed -E 's/.*Value="([^"]+)".*/\1/' | base64 --decode
```

Protected variables reach only protected branches and tags, so the Unity job runs only there
(`main`, tags, or a manual pipeline started on them), never on merge requests.

GitLab can mask a value only if it is a single line of at least 8 characters from a limited character
set. If the password is refused as *masked*, change it to one that fits rather than leaving it unmasked.

## Rotation

After changing the Unity password, update `UNITY_PASSWORD` on both platforms. If the `.ulf` or serial
leaks: sign out of Unity Hub everywhere, re-add the licence (step 1.1), and update `UNITY_LICENSE` /
`UNITY_SERIAL`.

## Seats

A Personal licence allows only a few concurrent activations, shared between your machines and CI.
Each pipeline activates once (GitHub: `concurrency: unity-license`; GitLab: one job with
`resource_group: unity-license`) and returns the seat at the end. If CI reports *no seats available*,
sign out of Unity Hub on a machine you are not using.
