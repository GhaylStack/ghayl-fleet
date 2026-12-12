# Ghayl Fleet Mobile

## Mobile scope · نطاق الجوال

The v1.1.0 distribution covers the web app and server. This directory contains native client source for development. A debug Android x86_64 emulator run used synthetic data for an encrypted offline queue check across a cold launch. Physical Android and iOS devices, native iOS execution, signing and end-to-end offline synchronization remain outside the verified scope. See [support limits](../../KNOWN-LIMITATIONS.md).

تشمل حزمة v1.1.0 الويب والخادم. يضم هذا المجلد مصدر تطبيق الجوال للتطوير. اقتصر اختبار المحاكي Android x86_64 على بيانات اصطناعية للتحقق من قائمة الانتظار المشفّرة بعد إعادة فتح التطبيق. تأجّل اختبار الأجهزة الفعلية وبيئة iOS والتوقيع والمزامنة الميدانية لعدم توفر متطلباتها.

## Fleet trips · رحلات الأسطول

After signing in, open **Fleet trips** to search by title, reference or place. Times use the device time zone. The server scopes records by tenant and unit. A driver record does not grant app access. Assign each operator an account and the appropriate workspace permissions.

بعد تسجيل الدخول افتح **رحلات الأسطول** وابحث بالمرجع أو العنوان أو المكان. يعرض التطبيق الوقت حسب منطقة الجهاز. يحدد الخادم السجلات المتاحة وفق مساحة العمل والوحدة. يحتاج السائق إلى حساب وصلاحيات مستقلة عن تسجيل بياناته كسائق.

| Permission | Workflow · الاستخدام |
| --- | --- |
| `Fleet.View` | Search and filter trips, open the assigned vehicle and review its last reading. / البحث والتصفية ومراجعة المركبة وقراءة العداد. |
| + `Fleet.Approve` | Review a pending trip and approve it. / مراجعة رحلة معلقة واعتمادها. |
| + `Fleet.Dispatch` | Schedule an approved trip with a vehicle and driver. Start and complete scheduled trips using kilometre readings. / جدولة الرحلة المعتمدة وتخصيص المركبة والسائق وتسجيل قراءة العداد عند الانطلاق والعودة. |
| + `Fleet.Maintain` | Prepare, save and synchronize inspection drafts. / تجهيز مسودات الفحوص وحفظها ومزامنتها. |

Trip actions require a connection. Each request carries the displayed revision. The service checks permissions, schedule overlaps, vehicle readiness, licence validity and readings. Refresh after an uncertain response. New trip requests can be created in the web workspace.

تحتاج إجراءات الرحلة إلى اتصال. يرسل التطبيق رقم نسخة السجل للمراجعة، ويتحقق الخادم من الصلاحيات والتعارضات والجاهزية والرخصة والقراءات. حدّث السجل بعد انقطاع الاتصال قبل إعادة المحاولة. تبدأ طلبات الرحلات الجديدة من الويب.

## Run locally

Use the checked-out mobile client and its lockfile.

From `clients/mobile` run `npm ci`, set `EXPO_PUBLIC_API_URL` to your API's HTTPS origin, and run `npm start` after installing a native development build. For Android development with a loopback-only API use `adb reverse tcp:15099 tcp:15099` and set the origin to `http://127.0.0.1:15099`. Reverse any local S3 presign port as well. Store no secrets in Expo public variables. Select an organization by entering its tenant identifier on the sign-in screen. Identity validates membership and TOTP.

## Native development builds

Android requires the SDK, a JDK, and an emulator or device. Run `npm run android`. On a Mac with supported Xcode run `npm run ios`. Set `MOBILE_APP_NAME`, `MOBILE_ANDROID_ID`, and `MOBILE_BUNDLE_ID` before compiling. The generated project name supplies the defaults. Replace `assets/brand.png` for the installation icon and default mark. Authorized tenant palettes and logos apply after sign-in. For release signing supply your own Android upload keystore or Apple team, certificates and provisioning profiles outside source control.

### Distribution preparation · تجهيز التوزيع

- Android — set a deployment-owned application ID and increment the native version code. Generate the Android project using Expo prebuild in a disposable checkout. Use Android Studio’s signed bundle flow and a private upload keystore. Verify the signed package, ABI and encryption checks below before distribution.
- iOS — set the bundle ID and increment the native build number. Generate the project on macOS, configure the team and provisioning in Xcode, then archive and validate the application with the intended distribution profile. Review Keychain and Face ID behavior and the linked native notices on the target.
- Signing keys, service files and credentials stay outside Git and the release ZIP. Neither store publication nor a production-signed binary is included.

حدّد معرّف التطبيق ورقم بناء جديدًا لكل منصة. على Android جهّز حزمة موقعة من Android Studio بمفتاح رفع خاص. على iOS يلزم Mac وXcode وفريق Apple وشهادة وملف توفير مناسب. تحقّق من التشفير والمصادقة الحيوية وحفظ المفاتيح على الأجهزة المستهدفة. لا تحفظ بيانات التوقيع في المستودع. لا تتضمن حزمة المصدر نشرًا في المتاجر.

## Optional push

The in-app inbox is authoritative. To enable Expo delivery configure the server's `MobilePush:Provider` to `Expo`, set `EXPO_PUBLIC_PUSH_PROJECT_ID`, and provide deployment-owned credentials. Android native builds also need `MOBILE_GOOGLE_SERVICES_FILE` pointing outside the repository. Apple's push entitlement, signing identity and APNs credentials are required for iOS. Build a native client after changing credentials or plugins. Registration is opt-in in Account. Sessions store protected Expo tokens. Delivery checks tenant, user, session expiration and revocation. The provider sends a generic alert. Foreground SignalR and inbox synchronization work independently. Offline sign-out deletes local credentials immediately. Server-side revocation requires connectivity or expiry.

## Verification

`npm test` exercises the session boundary. `npm run typecheck` checks the native screens and contracts. See [support limits](../../KNOWN-LIMITATIONS.md) before testing native workflows.

### Test against a disposable local API

Use Node 22.18+ (or Node 24/26) for the TypeScript-based Node tests. The acceptance API must use a disposable seeded PostgreSQL database and an S3-compatible store with a private bucket. Set `MOBILE_FIXTURE_DISPOSABLE=1`, `MOBILE_FIXTURE_API` (loopback origin) and `MOBILE_FIXTURE_PASSWORD`. Run `node tests/live.mjs` from this client. The test enrolls and removes TOTP, writes synthetic tickets, files and messages, and checks denial from a second tenant. Use `npm run lint` and `npm run typecheck` for static checks.

For the Android UI smoke test, put the SDK platform tools on PATH, set `ANDROID_SERIAL` and `MOBILE_TEST_PACKAGE` to the fixture's device serial and installed application ID. Set `MOBILE_FIXTURE_TENANT`, `MOBILE_FIXTURE_EMAIL` and `MOBILE_FIXTURE_PASSWORD` for a synthetic tenant user. Start the signed-out app in English, then run `python tests/android-smoke.py`. The smoke test exercises the native UI, including foreground restoration. On Windows, keep both the generated project and `GRADLE_USER_HOME` near the drive root when using the NDK.

### Trip and inspection protocol check

Run `node tests/fleet-live.mjs` with `MOBILE_FIXTURE_DISPOSABLE=1`, `FLEET_API_URL` (loopback origin), `FLEET_TENANT` (a disposable non-root workspace), `FLEET_USER` (email) and `FLEET_PASSWORD`. Use synthetic credentials supplied through the process environment. The test requires the grants above plus `Fleet.Manage` and access to shared records. It creates a synthetic vehicle, driver, trip and inspection. The Node client exercises real HTTP and an in-memory SQLite queue, including stale revisions and duplicate delivery. A successful run establishes protocol behavior only. Device encryption, signing and UI validation remain separate.

## Current fingerprint dependency

This candidate overrides `minimatch` to 11.0.12 for `@expo/fingerprint` 0.22.0. Recheck the resolved tree, compatibility and audit for each distribution. The December 3 exception below describes the earlier lockfile only.

### Historical exception for the earlier Expo fingerprint dependency

The SDK 58 lockfile uses minimatch 10 through `@expo/fingerprint`. The evaluated release build uses the reviewed repository, its lockfile, and local project paths and ignore patterns. The Metro/Hermes bundles are checked separately from build-tool dependencies. The packaging process does not consume patterns from application users, uploaded files, issues or pull-request parameters. Build a release only from an approved revision on an isolated builder. Do not reuse release credentials or a privileged build workspace for unreviewed contributions.

This limited acceptance covers the two advisories reported by npm for the locked version. Keep audit output visible. Re-evaluate by 2027-01-03, or earlier if the lockfile, Expo SDK, build-input trust, build workflow, runtime module graph or either advisory changes. Release approval does not extend to a downstream pipeline that accepts arbitrary files or glob patterns. See [Expo SDK 58 discussion](https://github.com/expo/expo/issues/52735), [globparts advisory](https://github.com/advisories/GHSA-g3hv-75wg-m249) and [escape advisory](https://github.com/advisories/GHSA-c859-jr93-m5j4).

The 3 December 2026 refresh of Expo from 58.1.0 to 58.1.1 rechecked this exception. The lockfile still resolves `@expo/fingerprint` 0.22.0 to `minimatch` 10.2.6. npm reports two moderate advisories affecting three packages in the dependency chain, with no high or critical finding. Expo Doctor passed all 20 checks. Expo's maintainers retained minimatch 10 for fingerprint compatibility. The exception still expires on 2027-01-03 and still applies only to the controlled build inputs described above.

## Local iOS Simulator smoke

On a Mac, install Xcode with a compatible iOS Simulator runtime, CocoaPods, Python 3.12+, and the Node version used for mobile development. Select a disposable iOS Simulator from `xcrun simctl list devices available`. Run this from `clients/mobile` with that Simulator's UDID and a new scratch directory.

```sh
python3 tests/ios-simulator-smoke.py \
  --udid YOUR-SIMULATOR-UDID \
  --work-dir /tmp/ghayl-ios-smoke
```

The runner archives committed mobile source from `HEAD` (or `--revision`), installs locked npm dependencies, and builds an unsigned Release app with bundled JavaScript and a unique synthetic bundle ID. It installs only on the named iOS Simulator. The scratch Expo project adds a test-only route. The product route tree and checkout stay untouched.

The installed smoke app reports the actual SQLCipher version and CommonCrypto provider, writes and freezes a synthetic inspection through the production queue SQL, and verifies the same payload after terminating and cold-launching the app. It checks the encrypted file header and wrong-key and missing-key rejection. It records background and foreground events and saves Simulator screenshots of the synthetic route. The scratch directory retains build logs, compiled app, screenshots and `result.json` on success.

Use the screenshots to diagnose rendering and return-to-foreground behavior. App-switcher snapshot privacy, biometric and Keychain recovery behavior, linked binary notices, signing, and physical-device acceptance require separate checks. This Simulator fixture uses an isolated Keychain item without a biometric prompt or server login.

## Native encryption and distribution gate

The pinned `expo-sqlite` 58.0.18 package contains SQLCipher Community 4.17.0 under `vendor/sqlcipher/sqlite3.c`. The full bundled copyright, conditions and disclaimer are available offline from **Sign in** and **Account** through **Show license · SQLCipher Community 4.17.0**. Preserve that notice in distributed materials and verify it in the built application. See [SQLCipher Community terms](https://www.zetetic.net/sqlcipher/community/). Check the actual linked libraries, their notices and redistribution terms separately.

**Android native distribution and real-data use remain blocked pending exact build and device qualification.** With SQLCipher enabled, Expo SQLite 58.0.18 declares `io.github.ronickg:openssl:3.3.2-1` as `compileOnly` and CMake links `openssl::crypto`. The Expo config plugin replaces that coordinate with `io.github.ronickg:openssl:3.5.10-1` in the generated root Gradle file for `:expo-sqlite` and `:app` configurations. It preserves the Prefab compile and native packaging path. Regenerate the Android project with `npx expo prebuild --platform android --no-install` before qualifying a build.

The [Maven Central Android AAR](https://repo.maven.apache.org/maven2/io/github/ronickg/openssl/3.5.10-1/openssl-3.5.10-1.aar) has SHA-256 `9b1b92af54257af838911e10d3a34becc9a7ad06aa9ba018f3e48bef4ce5a4a9`. Its [published POM](https://repo.maven.apache.org/maven2/io/github/ronickg/openssl/3.5.10-1/openssl-3.5.10-1.pom) declares Apache-2.0. Android prebuild copies the AAR's [license](licenses/OpenSSL-3.5.10-1.txt) into the app assets at `licenses/OpenSSL-3.5.10-1.txt`. The [publisher's release tag](https://github.com/ronickg/ndkports/releases/tag/openssl-3.5.10-1) resolves to `c5044e16c0d9f8a0f699f82db16d33d1d9f65cc6`. The upstream [provenance report](https://github.com/ronickg/ndkports/issues/12#issuecomment-7589827171) and [Expo compatibility report](https://github.com/expo/expo/issues/51975#issuecomment-7589785273) describe a separate synthetic Expo build. Qualify this app's resolved artifact, APK and devices before relying on that result.

From the generated Android project, capture the resolved compile and packaging configurations.

```sh
./gradlew :expo-sqlite:dependencyInsight --configuration releaseCompileClasspath --dependency io.github.ronickg:openssl
./gradlew :app:dependencyInsight --configuration releaseRuntimeClasspath --dependency io.github.ronickg:openssl
```

Use `gradlew.bat` on Windows. Verify the resolved Expo SQLite compile AAR matches the digest above. The app runtime classpath can omit the compile-only artifact while Prefab still packages its native crypto library. Inspect the signed APK per shipped ABI for one expected `libcrypto.so`, the linked SQLCipher provider, matching loadable segments, 16 KB ELF and APK alignment, and the packaged license. On the installed build, verify `PRAGMA cipher_provider_version`, encrypted creation and reopening, wrong-key and corruption rejection, and reopening a synthetic database written by the preceding provider. Run the native device and recovery checks below before enabling real-data use.

The iOS podspec selects Apple CommonCrypto with `SQLCIPHER_CRYPTO_CC`. Verify the linked provider, binary notices and device behavior on the exact iOS build. Keep real records out of unqualified builds on both platforms.

## Offline Fleet inspections (native candidate)

Prepare each vehicle online from Fleet inspections while signed in with Fleet.View and Fleet.Maintain. Unlock on a personal device with enrolled biometrics. Anyone enrolled on that device may authenticate. Save explicitly before leaving or switching apps. A prepared inspection holds the server grant and vehicle revision. Edit saved drafts without connectivity. If session renewal fails on cold start, open Fleet inspections on the sign-in screen for local editing, then close and retry the existing session online. Starting a new sign-in clears the previous local workspace.

Sending is explicit. The encrypted queue freezes the operation ID and exact body before network I/O. Cancellation stops waiting and may leave a committed server operation. Retry the same entry to reconcile. For a conflict, review the current reading and existing inspection history before preparing a replacement. A 403 or 404 on submission removes local inspections for that vehicle. An authoritative permissions refresh without Fleet.View or Fleet.Maintain removes the inspection store. An unreachable server cannot notify a disconnected device of changed permissions. Deleting a local copy never retracts a server submission. Escalate unsafe defects immediately. Local edits cannot release or enforce a vehicle block. Server receipt time is the inspection time under the current contract.

Build a new Android or iOS binary with the configured SQLCipher plugin. Expo Go is unsupported. The client requires a nonempty cipher_version before disk use and checks the keyed database and file header before saving drafts. The random key lives separately in biometric SecureStore. Session replacement, logout and invalid renewal clear the local store. Offline unlock requires a matching unexpired saved session. Missing database, missing key, changed enrollment or a failed unlock never trigger plaintext fallback or automatic key replacement over existing data. Retry a cancelled prompt. If recovery is impossible, explicitly erase local inspections and prepare again. Unsent work cannot be recovered without the key. Avoid shared devices and synchronize before logout, password changes, expiry or reinstall.

جهّز الفحص عبر الإنترنت واحفظه قبل مغادرة التطبيق. بعد انقطاع الإرسال أعد الطلب نفسه حتى يؤكد الخادم الاستلام. عند التعارض راجع القراءة الحالية وسجل الفحص قبل إعداد بديل. يؤدي رفض الخادم للوصول إلى المركبة أو تعذّر العثور عليها عند المزامنة إلى مسح فحوصها المحلية. يؤدي سحب صلاحية الفحص عند تحديث الصلاحيات أو الخروج أو إبطال الجلسة إلى مسح المخزن المحلي، بما فيه الأعمال غير المرسلة. يتعذر كشف سحب الصلاحيات عن بُعد أثناء الانقطاع.

Node unit tests exercise synthetic queue SQL and protocol logic only. Before using real records, verify both native builds, cipher linkage/version, database and journal confidentiality, backup/restore exclusions, biometric cancellation and enrollment changes, background snapshots, reinstall/key loss, offline restart, acknowledgement loss, concurrent retry, revocation and tenant switching against the integrated server. Retain no sensitive payloads or keys in logs. Distribution and device acceptance remain pending.
