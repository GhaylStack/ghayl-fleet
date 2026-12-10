# GhaylFleet Mobile

## Mobile verification

An earlier Android APK was tested on an x86_64 emulator. The release checks passed 13 mobile tests, started Expo and exported Android and iOS bundles. Physical devices and the iOS simulator remain unverified. The Android emulator run covered sign-in with two-factor authentication, switching organizations, tickets and attachments, notifications, chat, reconnecting and signing out. It predates the release build. Closed-app push delivery still needs a separate test.

## Run locally

Use the checked-out mobile client and its lockfile.

From `clients/mobile` run `npm ci`, set `EXPO_PUBLIC_API_URL` to your API's HTTPS origin, and run `npm start`. For Android development with a loopback-only API use `adb reverse tcp:15099 tcp:15099` and set the origin to `http://127.0.0.1:15099`. Reverse any local S3 presign port as well. Store no secrets in Expo public variables. Select an organization by entering its tenant identifier on the sign-in screen. Identity validates membership and TOTP.

## Native development builds

Android requires the SDK, a JDK, and an emulator or device. Run `npm run android`. On a Mac with supported Xcode run `npm run ios`. Set `MOBILE_APP_NAME`, `MOBILE_ANDROID_ID`, and `MOBILE_BUNDLE_ID` before compiling. The generated project name supplies the defaults. Replace `assets/brand.png` for the installation icon and default mark. Authorized tenant palettes and logos apply after sign-in. For release signing supply your own Android upload keystore or Apple team, certificates and provisioning profiles outside source control.

## Optional push

The in-app inbox is authoritative. To enable Expo delivery configure the server's `MobilePush:Provider` to `Expo`, set `EXPO_PUBLIC_PUSH_PROJECT_ID`, and provide deployment-owned credentials. Android native builds also need `MOBILE_GOOGLE_SERVICES_FILE` pointing outside the repository. Apple's push entitlement, signing identity and APNs credentials are required for iOS. Build a native client after changing credentials or plugins. Registration is opt-in in Account. Sessions store protected Expo tokens. Delivery checks tenant, user, session expiration and revocation. The provider sends a generic alert. Foreground SignalR and inbox synchronization work independently. Offline sign-out deletes local credentials immediately. Server-side revocation requires connectivity or expiry.

## Verification

`npm test` exercises the session boundary. `npm run typecheck` checks the native screens and contracts. Open the project acceptance report for platform-specific evidence and outstanding release gates. Workflows and reporting actions on mobile require separate approval.

### Test against a disposable local API

Use Node 22.18+ (or Node 24/26) for the TypeScript-based Node tests. The acceptance API must use a disposable seeded PostgreSQL database and an S3-compatible store with a private bucket. Set `MOBILE_FIXTURE_DISPOSABLE=1`, `MOBILE_FIXTURE_API` (loopback origin) and `MOBILE_FIXTURE_PASSWORD`. Run `node tests/live.mjs` from this client. The test enrolls and removes TOTP, writes synthetic tickets, files and messages, and checks denial from a second tenant. Use `npm run lint` and `npm run typecheck` for static checks.

For the Android UI smoke test, put the SDK platform tools on PATH, set `ANDROID_SERIAL` and `MOBILE_TEST_PACKAGE` to the fixture's device serial and installed application ID. Set `MOBILE_FIXTURE_TENANT`, `MOBILE_FIXTURE_EMAIL` and `MOBILE_FIXTURE_PASSWORD` for a synthetic tenant user. Start the signed-out app in English, then run `python tests/android-smoke.py`. The smoke test exercises the native UI, including foreground restoration. On Windows, keep both the generated project and `GRADLE_USER_HOME` near the drive root when using the NDK.

## Current fingerprint dependency

This candidate overrides `minimatch` to 11.0.12 for `@expo/fingerprint` 0.22.0. Recheck the resolved tree, compatibility and audit for each distribution. The December 3 exception below describes the earlier lockfile only.

### Historical exception for the earlier Expo fingerprint dependency

The SDK 58 lockfile uses minimatch 10 through `@expo/fingerprint`. The evaluated release build uses the reviewed repository, its lockfile, and local project paths and ignore patterns. The Metro/Hermes bundles are checked separately from build-tool dependencies. The packaging process does not consume patterns from application users, uploaded files, issues or pull-request parameters. Build a release only from an approved revision on an isolated builder. Do not reuse release credentials or a privileged build workspace for unreviewed contributions.

This limited acceptance covers the two advisories reported by npm for the locked version. Keep audit output visible. Re-evaluate by 2027-01-03, or earlier if the lockfile, Expo SDK, build-input trust, build workflow, runtime module graph or either advisory changes. Release approval does not extend to a downstream pipeline that accepts arbitrary files or glob patterns. See [Expo SDK 58 discussion](https://github.com/expo/expo/issues/52735), [globparts advisory](https://github.com/advisories/GHSA-g3hv-75wg-m249) and [escape advisory](https://github.com/advisories/GHSA-c859-jr93-m5j4).

The 3 December 2026 refresh of Expo from 58.1.0 to 58.1.1 rechecked this exception. The lockfile still resolves `@expo/fingerprint` 0.22.0 to `minimatch` 10.2.6. npm reports two moderate advisories affecting three packages in the dependency chain, with no high or critical finding. Expo Doctor passed all 20 checks. Expo's maintainers retained minimatch 10 for fingerprint compatibility. The exception still expires on 2027-01-03 and still applies only to the controlled build inputs described above.

## Native encryption and distribution gate

The pinned `expo-sqlite` 58.0.18 package contains SQLCipher Community 4.17.0 under `vendor/sqlcipher/sqlite3.c`. The full bundled copyright, conditions and disclaimer are available offline from **Sign in** and **Account** through **Show license · SQLCipher Community 4.17.0**. Preserve that notice in distributed materials and verify it in the built application. See [SQLCipher Community terms](https://www.zetetic.net/sqlcipher/community/). Check the actual linked libraries, their notices and redistribution terms separately.

**Android native distribution and real-data use remain blocked.** With `expo.sqlite.useSQLCipher=true`, this package's Android Gradle file selects `SQLCIPHER_CRYPTO_OPENSSL` and declares the Prefab dependency `io.github.ronickg:openssl:3.3.2-1`. CMake links `openssl::crypto`. This selects the unsupported OpenSSL 3.3.2 line in the source configuration. Track [Expo issue 51975](https://github.com/expo/expo/issues/51975). Before release, qualify a supported provider through a reviewed dependency or native build change, inspect resolved Gradle artifacts and packaged libraries for each ABI, record versions, hashes and licenses, and repeat device encryption and recovery checks. An npm audit, configuration flag or successful cipher probe cannot establish the linked OpenSSL version.

The iOS podspec selects Apple CommonCrypto with `SQLCIPHER_CRYPTO_CC`. Verify the linked provider, binary notices and device behavior on the exact iOS build. Keep real records out of unqualified builds on both platforms.

## Offline Fleet inspections (native candidate)

Prepare each vehicle online from Fleet inspections while signed in with Fleet.View and Fleet.Maintain. Unlock on a personal device with enrolled biometrics. Anyone enrolled on that device may authenticate. Save explicitly before leaving or switching apps. A prepared inspection holds the server grant and vehicle revision. Edit saved drafts without connectivity. If session renewal fails on cold start, open Fleet inspections on the sign-in screen for local editing, then close and retry the existing session online. Starting a new sign-in clears the previous local workspace.

Sending is explicit. The encrypted queue freezes the operation ID and exact body before network I/O. Cancellation stops waiting and may leave a committed server operation. Retry the same entry to reconcile. Review conflicts and denied access online. Deleting a local copy never retracts a server submission. Escalate unsafe defects immediately. Local edits cannot release or enforce a vehicle block. Server receipt time is the inspection time under the current contract.

Build a new Android or iOS binary with the configured SQLCipher plugin. Expo Go is unsupported. The client requires a nonempty cipher_version before disk use and checks the keyed database and file header before saving drafts. The random key lives separately in biometric SecureStore. Session replacement, logout and invalid renewal clear the local store. Offline unlock requires a matching unexpired saved session. Missing database, missing key, changed enrollment or a failed unlock never trigger plaintext fallback or automatic key replacement over existing data. Retry a cancelled prompt. If recovery is impossible, explicitly erase local inspections and prepare again. Unsent work cannot be recovered without the key. Avoid shared devices and synchronize before logout, password changes, expiry or reinstall.

Node tests exercise synthetic queue SQL and protocol logic only. Before using real records, verify both native builds, cipher linkage/version, database and journal confidentiality, backup/restore exclusions, biometric cancellation and enrollment changes, background snapshots, reinstall/key loss, offline restart, acknowledgement loss, concurrent retry, revocation and tenant switching against the integrated server. Retain no sensitive payloads or keys in logs. Distribution and device acceptance remain pending.
