# Ghayl Fleet private site

The overview and operator guide have paired Arabic and English HTML files. Edit both versions together and keep section IDs aligned. Each language works without scripts. The language link preserves the current section with JavaScript enabled. Older links using `?lang=en` or `?lang=ar` redirect locally. Only theme preference uses browser storage.

## Review on loopback

From the source root, use an empty destination outside the checkout. Python uses its standard library.

```sh
node --check site/app.js
python site/stage.py ../fleet-review
python -m http.server 8787 --bind 127.0.0.1 --directory ../fleet-review
```

Open `http://127.0.0.1:8787/ghayl-fleet-site/`. The staging script checks section IDs, alternate languages, local references and font paths. It copies an explicit file list and notices, prints byte hashes and writes loopback canonicals and a sitemap. It refuses to overwrite a previous stage. Use a fresh destination for each review. The bilingual 404 document uses the project prefix to recover from nested missing URLs. Test it at `404.html`. Python’s generic server does not select custom error documents.

Search matches all entered words within a guide section, including Arabic text without vowel marks. Results link to the complete section. The interactive tour uses invented records and sends no requests to Fleet. Keep its sample labels visible. Test keyboard navigation, denied storage, clipboard fallback, zoom, narrow screens, both themes, no scripts and reduced motion. Review assistive technology and contrast separately.

## Source and release controls

The operator draft follows the private R3 integration checkpoint `2ebfb15cc91307639064b9499d0ddef722d5cc79`. Recheck its workflows and release links against the accepted revision before publication.

| Topic | Source in the private checkout |
| --- | --- |
| Setup and health | docs/FIRST-RUN.md, run-local.cmd, deploy/docker |
| Operator workflows | docs/OPERATOR-GUIDE.md |
| Permissions and integration | src/Modules/Fleet/API-CONTRACT.md |
| Hosting and recovery | docs/OPERATIONS.md |
| EV, mobile and provider boundaries | KNOWN-LIMITATIONS.md, Fleet module endpoint registrations |
| Rights | LICENSE, NOTICE, THIRD-PARTY-NOTICES.md, bundled font OFL |

Keep the stage private. Robots directives do not restrict access. No production domain, package, release, screenshot or recording is approved here. Bind the final site revision to the tested source, reviewed synthetic-tenant captures, release notes, archive and verified checksum. Record the staged site separately after review. Obtain independent privacy, license, content and owner review before any public export. Rebuild metadata, project prefix, error links and indexing for the approved destination, verify HTTP status handling there and check all downloads. Never deploy this preview tree directly.

Local Tajawal files come from the dashboard and retain their SIL Open Font License. The mark and favicon use existing Ghayl branding.

The bilingual `notices.html` describes only the static distribution. The stage checks its links and compares the bundled MIT and Tajawal license texts with the source originals, allowing platform line endings. Review the notices whenever the asset inventory changes. The full application keeps its separate source notices.

## Package a private preview

Use Python 3.9 or later. From the project root run `python -B site/package_preview.py ../preview.zip` with an unused filename. The archive contains the same loopback stage, fixed ZIP metadata and opening instructions. Only the allowlisted site assets enter the package. Source scripts, application archives and private recordings stay outside it. Compare the printed SHA-256 on repeat builds.

Run offline checks from `site/` with `python -B -m unittest -v test_build`. Test media are disposable byte fixtures for structural checks. They provide no playback or product evidence.

## Build public files locally

This command makes no network requests and deploys nothing. Keep the review manifest outside the checkout. Start with this intentionally incomplete JSON and retain approval records separately.

```json
{
  "approved": false,
  "base": "",
  "site_sha": "",
  "source_sha": "",
  "version": "",
  "download": "",
  "sha256": "",
  "notes": {"ar": "", "en": ""},
  "captures": []
}
```

Supply the exact HTTPS site root including its project path and trailing slash. Supply public HTTPS links to the separately hosted source ZIP and both release notes. Check anonymous access, redirects and the downloaded bytes. Keep private repository links, temporary credentials and tracking parameters out of the manifest. Use the reviewed three-part version, full clean site commit, full tested product commit and lowercase SHA-256 of the reviewed Git ZIP archive. Both commits must exist locally. The builder checks the digest, ZIP integrity and commit comment. These checks cannot establish authorship, owner approval or the contents of remote links.

Keep captures empty until individually cleared. For each recording, add one object with `approved` set to true, matching `source_sha`, localized `title` fields `ar` and `en`, and a `hashes` object mapping each required filename to its lowercase SHA-256. Place those exact files beside the manifest under `media/1/`, then `media/2/` and so on. Each set requires `clip.mp4`, `poster.webp`, `ar.vtt`, `en.vtt`, `ar.txt` and `en.txt`. Inspect the actual frames, audio, metadata, text, captions, timing, accessibility and rights. Remove private information. Confirm every workflow against the named release and preserve review evidence outside the site.

Only after the destination, artifacts and content are approved, set the top-level approval to true. From the source root with a fresh output path run

```sh
python -B site/build_public.py ../review.json ../release.zip ../local-review
```

Inspect the generated file hashes and private receipt. Only `public/` contains candidate hosting files. An interrupted build must be discarded and repeated into a fresh directory. Verify both language journeys, downloads, captions, canonical URLs, sitemap, error status and subpath recovery. For a project path, coordinate robots policy at the origin root. Record the reviewed site journey separately. Hosting, DNS, final release approval and publication remain independent steps.
