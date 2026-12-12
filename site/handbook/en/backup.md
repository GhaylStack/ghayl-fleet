# Backup and recovery

Keep databases, uploaded files, protection keys and configuration in the same recovery window.

## Prepare a consistent copy

Record the release, images, project name, overrides and actual volume names. Protect the original `.env` and external keys. During a maintenance window, pause writes, drain jobs and stop services cleanly before taking an offline snapshot.

| Default volume | Contents |
| --- | --- |
| `pg18_alpine_data` | PostgreSQL catalog and local tenant databases |
| `redis_data` | Valkey and protection keys |
| `rustfs_data` | Uploaded files |

Include dedicated external databases, roles and object stores. Preserve ownership and permissions. Encrypt the copies, verify checksums and keep them off the host. Restart the original services and check readiness.

## Verify the offline files before restoring

Use a source checkout containing `scripts/backup_integrity.py` and Python 3.9 or later. The tool is newer than the v1.1.0 ZIP. Put the encrypted copies in one flat directory outside the checkout. Use `pg18_alpine_data.tar.enc`, `redis_data.tar.enc`, `rustfs_data.tar.enc` and `configuration.enc` for the three volume archives and protected configuration. Add any external backups as separate files. Check that every expected store is represented before recording the inventory.

From the repository root, record the SHA-256 manifest once after backup. Keep it separately in trusted storage with restricted access. Verify the transferred files against that original manifest on the recovery host before decrypting or restoring.

```sh
python3 scripts/backup_integrity.py record /backups/fleet-01 /trusted/fleet-01.json
python3 scripts/backup_integrity.py verify /backups/fleet-01 /trusted/fleet-01.json
```

Use your own paths. Exit code 0 confirms the requested check. If verification fails, stop and recover the matching copies. Keep the original manifest. It contains names, sizes and digests. The tool checks bytes, including added or missing files. It cannot encrypt files, detect an omitted external store at recording time or establish that a database will start.

## Rehearse recovery

Restore the matched set while services are stopped on an isolated host with empty volumes. Block connections to live services and mail. Verify the migrator, workspace isolation, sign-in, record counts and a private download. Record recovery time and outcome before [upgrading](upgrade.md).
