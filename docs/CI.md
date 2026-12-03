# CI setup (GitHub Actions + GitLab CI)

Both pipelines run the Unity tests in GameCI Docker images (`unityci/editor:ubuntu-<version>-base-4`).
Unity Personal has no token-based activation, so the pipelines sign in with a **dedicated CI-only Unity
account**. It holds nothing else, so a leak costs nothing beyond that account, and the password can be rotated at any time.

## 1. Create the CI account (once)

1. New Unity ID with an email used only for this; unique, generated password. 2FA must stay off on this
   account (non-interactive sign-in cannot answer it).
2. Sign in with it in Unity Hub (on any machine) → Preferences → Licenses → **Add** → *Get a free personal license*.
3. Copy `~/.local/share/unity3d/Unity/Unity_lic.ulf` somewhere private, then sign out of the Hub
   (this returns the seat). Sign back in with your own account.

## 2. GitHub (Settings → Secrets and variables → Actions)

| Secret | Value |
|---|---|
| `UNITY_LICENSE` | full contents of the CI account's `.ulf` |
| `UNITY_EMAIL` | CI account email |
| `UNITY_PASSWORD` | CI account password |

Secrets are not passed to pull requests from forks; the job is skipped there.

## 3. GitLab (Settings → CI/CD → Variables), all **Masked** and **Protected**

| Variable | Value |
|---|---|
| `UNITY_SERIAL` | serial extracted from the `.ulf` (command below) |
| `UNITY_EMAIL` | CI account email |
| `UNITY_PASSWORD` | CI account password |

```bash
grep DeveloperData Unity_lic.ulf | sed -E 's/.*Value="([^"]+)".*/\1/' | base64 --decode
```

Protected variables reach only protected branches and tags, so the Unity job runs on `main`, tags and
manually started pipelines, never on merge requests.

## Rotation

Change the CI account password → update `UNITY_PASSWORD` on both platforms. If the `.ulf`/serial is
compromised: sign out everywhere, re-activate (step 1.2–1.3) and update `UNITY_LICENSE` / `UNITY_SERIAL`.

## Seats

A Personal license allows a small number of concurrent activations. Each pipeline activates once
(GitHub: `concurrency: unity-license`; GitLab: one job with `resource_group: unity-license`) and
returns the seat at the end.
