# Ghayl Fleet site

The overview and operator guide have paired Arabic and English HTML files. Edit both versions together and keep section IDs aligned. Each language works without scripts. The language link preserves the current section with JavaScript enabled. Older links using `?lang=en` or `?lang=ar` redirect locally. Only theme preference uses browser storage.

## GitHub Pages · موقع الإصدار

Build from the repository root at a clean site commit with the release tag fetched. Use an unused destination outside the checkout. The ZIP must match the Git archive of tag `v1.1.0` with the `ghayl-fleet-v1.1.0/` prefix. Publish only the contents of `public/`, including `.nojekyll`, under [the Fleet project path](https://ghaylstack.github.io/ghayl-fleet/). The build writes hashes and a receipt outside the site, embeds the ZIP digest in both guides, and copies no archives or recordings.

ابنِ الموقع من جذر المستودع من نسخة نظيفة مع جلب وسم الإصدار، واختر مجلدًا جديدًا خارج المستودع. يتحقق البناء من تطابق الحزمة مع أرشيف وسم الإصدار في Git ويعرض بصمتها في الدليلين. انشر محتويات `public/` وحدها في مسار المشروع، بما فيها `.nojekyll`. يبقى سجل البناء خارج الموقع.

```sh
python -B site/build_public.py --source-release ../ghayl-fleet-v1.1.0.zip ../fleet-pages
```

Keep the site revision separate from the tagged source ZIP. Check both hashes in the receipt. Copy the approved identity files unchanged. Never run `render-abstract-strata.py` or `render-technology-labels.py` during build or deployment.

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

| Topic | Source in the checkout |
| --- | --- |
| Setup and health | docs/FIRST-RUN.md, run-local.cmd, deploy/docker |
| Operator workflows | docs/OPERATOR-GUIDE.md |
| Permissions and integration | src/Modules/Fleet/API-CONTRACT.md |
| Hosting and recovery | docs/OPERATIONS.md |
| EV, mobile and provider boundaries | KNOWN-LIMITATIONS.md, Fleet module endpoint registrations |
| Rights | LICENSE, NOTICE, THIRD-PARTY-NOTICES.md, bundled font OFL |

Keep loopback previews separate from the published build. Check both language journeys, the download hash, canonical URLs, sitemap and nested error links after deployment.

Local Tajawal files come from the dashboard and retain their SIL Open Font License. The mark and favicon use existing Ghayl branding.

The bilingual `notices.html` describes only the static distribution. The stage checks its links and compares the bundled MIT and Tajawal license texts with the source originals, allowing platform line endings. Review the notices whenever the asset inventory changes. The full application keeps its separate source notices.

The release builder includes only four reviewed screenshots with fixed hashes. The Arabic gallery opens with the Arabic vehicle record and mobile overview from the earlier installed workspace, with the Arabic mobile route estimate in its own tab. The English gallery opens with the English desktop route estimate; its secondary tab explicitly demonstrates the Arabic workspace. Captions identify the earlier build, and social preview images follow the page language. Update hashes only after checking the visible data and metadata.

## Package a private preview

Use Python 3.9 or later. From the project root run `python -B site/package_preview.py ../preview.zip` with an unused filename. The archive contains the same loopback stage, fixed ZIP metadata and opening instructions. Only the allowlisted site assets enter the package. Source scripts, application archives and private recordings stay outside it. Compare the printed SHA-256 on repeat builds.

Run offline checks from `site/` with `python -B -m unittest -v test_build`. Test media are disposable byte fixtures for structural checks. They provide no playback or product evidence.

## Separate binary installer builds

This command makes no network requests and deploys nothing. Keep the review manifest outside the checkout. Start with this intentionally incomplete JSON and retain approval records separately.

```json
{
  "approved": false,
  "base": "",
  "site_sha": "",
  "source_sha": "",
  "version": "",
  "private_archive_sha256": "",
  "installer": null,
  "notes": null,
  "captures": []
}
```

Supply the exact HTTPS site root including its project path and trailing slash. Use the reviewed three-part version, full clean site commit, full tested product commit and lowercase SHA-256 of the **private QA archive**. Both commits must exist locally. The builder regenerates the full archive from the repository root using `git archive --format=zip` and requires an exact byte digest match. Use the same Git version, environment and archive settings as the reviewed build. Investigate any mismatch. The archive, its digest, the manifest and the receipt stay private. Never publish or link the Git archive.

Leave notes and installer null unless separately approved. For notes supply an object with `approved` set to true and `ar` and `en` HTTPS links to reviewed HTML release and installation instructions. Check all links, redirects and anonymous access independently. Keep private repository links, temporary credentials and tracking parameters out of the manifest.

An optional installer requires those notes and a separate object with `approved` set to true, matching `source_sha`, public HTTPS `url` and independent `sha256`. Place the exact reviewed distributable beside the manifest under `installer/` with the URL filename. Supported binary formats are EXE, MSI, DEB, RPM and PKG. Archives are excluded. The site links the installer and displays its own checksum. It never copies the binary. Verify ownership, signing, contents, platform compatibility, release provenance and the actual hosted bytes before approval. Local format and digest checks cannot establish those facts or verify a remote destination.

Keep captures empty until individually cleared. For each recording, add one object with `approved` set to true, matching `source_sha`, localized `title` fields `ar` and `en`, and a `hashes` object mapping each required filename to its lowercase SHA-256. Place those exact files beside the manifest under `media/1/`, then `media/2/` and so on. Each set requires `clip.mp4`, `poster.webp`, `ar.vtt`, `en.vtt`, `ar.txt` and `en.txt`. Inspect the actual frames, audio, metadata, text, captions, timing, accessibility and rights. Remove private information. Confirm every workflow against the named release and preserve review evidence outside the site.

Only after the destination, artifacts and content are approved, set the top-level approval to true. From the source root with a fresh output path run

```sh
python -B site/build_public.py ../review.json ../private-qa.zip ../local-review
```

Inspect the generated file hashes and private receipt. Only `public/` contains candidate hosting files. An interrupted build must be discarded and repeated into a fresh directory. Verify both language journeys, downloads, captions, canonical URLs, sitemap, error status and subpath recovery. For a project path, coordinate robots policy at the origin root. Record the reviewed site journey separately. Hosting, DNS, final release approval and publication remain independent steps.
