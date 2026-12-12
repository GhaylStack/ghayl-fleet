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

## Rehearse recovery

Restore the matched set while services are stopped on an isolated host with empty volumes. Block connections to live services and mail. Verify the migrator, workspace isolation, sign-in, record counts and a private download. Record recovery time and outcome before [upgrading](upgrade.md).
