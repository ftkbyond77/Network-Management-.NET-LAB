# Jenkins and GitHub

```mermaid
flowchart LR
  A[Git] --> B[Jenkins: build, test, images] --> C[GitHub Container Registry]
  B -->|starts| D[GitHub Actions: deploy]
  C --> D --> E[Your computer or server]
  D -->|not healthy| F[Previous version]
```

Both are free here. Jenkins runs on your computer. For GitHub, a **self-hosted runner** costs nothing: the workflow starts at GitHub, but the platform runs on your own computer or server. GitHub Pages cannot be used, because it only serves files and cannot run the API or SQL Server.

## Jenkins

```powershell
docker compose --env-file .env -f deploy/jenkins/docker-compose.yml up -d --build
```

Open <http://localhost:8089> as `admin` with `JENKINS_ADMIN_PASSWORD` from `.env`, and start the job `network-management`. It builds the committed state of this folder. Set `GIT_BRANCH_TO_BUILD` in `.env` for another branch than `main`. After changing the `Jenkinsfile`, restart Jenkins so it reads the new version.

To upload images, create a GitHub token (classic) with `write:packages` and `repo`, put `GITHUB_USER` and `GITHUB_TOKEN` into `.env`, restart Jenkins, and start the job with `PUBLISH`.

## GitHub

1. Push the branch `main`, which must contain `.github/workflows/deploy.yml`.
2. **Settings, Actions, Runners, New self-hosted runner**: follow the commands on the computer that will run the platform. It needs Docker and Bash (Git for Windows has it).
3. **Settings, Environments**: create `production`. Here you can require your approval before each deployment.
4. In that environment add the secrets `SQL_PASSWORD`, `API_DB_PASSWORD`, `ADMIN_PASSWORD`, `COLLECTOR_API_KEY`, `DATA_ENCRYPTION_KEY` and `GRAFANA_PASSWORD`. Use new values, not those from your `.env`, each with at least 32 characters. Optional variables: `HTTPS_PORT`, `WEB_PORT`, `WEB_BIND`, `WEB_HOSTNAME`.
5. Start the Jenkins job with `PUBLISH` and `DEPLOY`, or start **Actions, Deploy** by hand with a tag.

Production uses <https://localhost:8453> and its own database, so it does not mix with development. Both use the lab network `172.30.250.0/24`; stop the development containers first if both run on one computer.

> A self-hosted runner executes what the workflow says. In a **public** repository never let it run for pull requests; this workflow only starts by hand or from Jenkins. Keep it that way.

## Going back

`deploy/scripts/deploy.sh` waits until the new version is healthy. If it is not, the script starts the previous version again and the workflow fails. To go back later, run the workflow with the older tag.

The database is not changed back. The version of 31 December 2026 is an exception: it removes a column, so older versions do not run with its database. Otherwise keep migrations compatible with the previous version: add columns first and remove old ones in a later release.
