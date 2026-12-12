# Download and verify

Check the source archive against the published SHA-256 before extracting it.

## Get the files

Save the [Fleet ZIP](https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/ghayl-fleet-v1.1.0.zip) and [SHA256SUMS](https://github.com/GhaylStack/ghayl-fleet/releases/download/v1.1.0/SHA256SUMS) in an empty directory. This release builds the web app and server with Docker. The [release notes](https://github.com/GhaylStack/ghayl-fleet/releases/tag/v1.1.0) describe the distribution and the checks performed.

## Compare the digest

Use PowerShell on Windows.

```powershell
Get-FileHash .\ghayl-fleet-v1.1.0.zip -Algorithm SHA256
```

On Linux or WSL2 use the following command.

```sh
sha256sum ghayl-fleet-v1.1.0.zip
```

Compare the full result with the ZIP entry in `SHA256SUMS`. The build of this guide used this SHA-256.

`e070aa8d06a56f0cd3d2b9f833a78028b0ef4fe204aa4b68ffa7ebe3b78b33cc`

If they differ, stop and verify the source of the download.

## Extract after verification

On Windows choose a short writable path. In PowerShell run the following commands.

```powershell
Expand-Archive .\ghayl-fleet-v1.1.0.zip -DestinationPath .
Set-Location .\ghayl-fleet-v1.1.0
```

On Linux use an ordinary account and keep the files readable by the container.

```sh
(umask 022 && unzip ghayl-fleet-v1.1.0.zip)
cd ghayl-fleet-v1.1.0
```

Continue to [first run](quickstart.md) or [upgrade an existing installation](upgrade.md).
