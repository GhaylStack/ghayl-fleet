# Run Fleet locally

Start the web app and server on your computer, then check both services before signing in.

## Before you start

Install Docker with Linux containers and Compose v2. The first build needs internet access. Docker provides the build tools. Check the engine in your terminal.

```sh
docker info
docker compose version
```

[Verify and extract the release](releases.md) into a new folder. Start in the directory containing `run-local.cmd` and `deploy`. If you already have data, read [Upgrade](upgrade.md) first.

## Windows

Start Docker Desktop. From PowerShell in the release folder, run the local launcher. It checks the configured addresses and prepares a private `deploy/docker/.env` on a new installation.

```powershell
.\run-local.cmd
```

## Linux or WSL2

Use the Linux filesystem. Run these commands from the extracted project.

```sh
cd deploy/docker
sh setup.sh --non-interactive
docker compose up -d --build
docker compose ps -a
```

## Check readiness

Both `migrator` and `rustfs-init` should finish with exit code `0`. Open `http://localhost:8080/health/ready` on the Docker host. Wait for a healthy response before [creating a workspace](workspace.md). If either task fails, use the [startup checks](troubleshooting.md).

## Pause and resume

For the default local installation, run `docker compose stop` from `deploy/docker` to pause services while keeping the data. Run `docker compose up -d` from the same folder to resume. On Windows, you can also run `.\run-local.cmd -NoBuild` from the project root to reuse the built images. Recheck readiness before signing in.
