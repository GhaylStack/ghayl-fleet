# Ghayl Fleet site

The release site combines a bilingual product tour, a searchable handbook and the original single-page guides. Arabic is the default. The articles and navigation work without JavaScript. Scripts add search, code copying, theme selection and language switching at the current section. Only the theme preference uses browser storage.

The homepage includes a fictional trip. Use the return-reading slider or the keyboard to vary recorded distance while the sample cost stays fixed at OMR 6.250. The schematic is drawn locally and uses no positioning service. The slider leaves the report and odometer untouched. With scripts disabled, the worked example stays visible.

Drag the van or tap the road to adjust the same reading. Each kilometre is sampled along the curved path. The rate for the selected vehicles below changes with the trip. **Pause motion** stops the light trace and dashboard transitions. Device motion preferences take precedence.

تضم الصفحة الرئيسية رحلة افتراضية. غيّر قراءة عدّاد العودة بالسحب أو بلوحة المفاتيح لتغيير المسافة مع ثبات التكلفة عند 6.250 ريالات عُمانية. لا يتصل الرسم بخدمة تحديد المواقع ولا يحفظ المثال أي قراءة. يبقى المثال ظاهرًا عند تعطيل جافاسكربت.

اسحب المركبة أو اضغط على المسار لتغيير القراءة نفسها. يمثّل كل كيلومتر جزءًا من طول الطريق المتعرّج. تتغيّر تكلفة الكيلومتر للمركبات المحدّدة أسفل الصفحة مع المسافة. استخدم **إيقاف الحركات** لتثبيت الإضاءة والانتقالات، وتُراعى إعدادات تقليل الحركة في الجهاز.

## Edit the handbook

Update both `handbook/ar/<slug>.md` and `handbook/en/<slug>.md` together. Begin each file with a single `#` title, a one-paragraph summary and a `##` section, separated by blank lines. Keep headings in the same order so the generated `#part-2` style links lead to the same section when switching languages. Link to another topic with a relative Markdown filename such as `[Trips](trips.md)`. Use fenced code blocks for commands. The renderer escapes raw HTML.

Register new slugs in `SECTIONS` in `handbook.py`. Check the release reference in `SOURCES` against the tagged product or use the operator guide default. Article source links point to the documentation on `main`. The builder resolves the download, checksum, release notes and verified archive digest in each release article. It generates both directories, the per-language search catalogs, translation aliases and the sitemap. The layout adapts the [GhaylStack documentation](https://github.com/GhaylStack/GhaylStack.github.io/tree/400b04f0d03eeb48879b03a69cd844fc2a1d1772/docs) for the Fleet project path.

Edit `index.html`, `index.en.html` and the paired `handbook/home-*.html` fragments for product links. Maintain matching section IDs in `docs.html` and `docs.en.html` to preserve existing bookmarks. Keep the legacy `?lang=en` and `?lang=ar` links working. Review any new external destination before allowing it in the builder.

## GitHub Pages · موقع الإصدار

Use Python 3.10 or later with an activated virtual environment. Install the pinned Markdown renderer for the public build and test suite. Run these commands from the repository root at a clean site commit with the release tag fetched. Use an unused destination outside the checkout. The ZIP must match the Git archive of tag `v1.1.0` with the `ghayl-fleet-v1.1.0/` prefix. Publish only the contents of `public/`, including `.nojekyll`, under [the Fleet project path](https://ghaylstack.github.io/ghayl-fleet/). The build writes hashes and a receipt outside the site, embeds the ZIP digest in the guides and copies no archives or recordings.

استخدم Python 3.10 أو أحدث وثبّت متطلبات التوثيق في بيئة افتراضية. ابنِ الموقع من جذر المستودع من نسخة نظيفة مع جلب وسم الإصدار، واختر مجلدًا جديدًا خارج المستودع. يتحقق البناء من تطابق الحزمة مع أرشيف وسم الإصدار في Git ويعرض بصمتها في الدليلين. انشر محتويات `public/` وحدها في مسار المشروع، بما فيها `.nojekyll`. يبقى سجل البناء خارج الموقع.

```sh
python -m pip install -r site/requirements-docs.txt
(cd site && python -B -m unittest -v test_build)
node --check site/app.js
node --check site/handbook/docs.js
python -B site/build_public.py --source-release ../ghayl-fleet-v1.1.0.zip ../fleet-pages
```

Keep the site revision separate from the tagged source ZIP. Check both hashes in the receipt. Copy the approved identity files unchanged. Never run `render-abstract-strata.py` or `render-technology-labels.py` during build or deployment.

## Test the public build locally

The dashboard lockfile supplies Playwright. Install its dependencies and Chromium once, then run the site suite from the repository root in a POSIX shell. Point `FLEET_SITE_OUTPUT` at the generated `public/` directory containing `index.html`.

```sh
(cd clients/dashboard && npm ci && npx playwright install chromium)
export FLEET_SITE_OUTPUT="$PWD/../fleet-pages/public"
(cd site && node ../clients/dashboard/node_modules/playwright/cli.js test handbook.spec.cjs --browser chromium)
```

`handbook.spec.cjs` serves the generated files through intercepted requests under `/ghayl-fleet/` and blocks external requests. No running Fleet instance is required. It checks both languages at widths from 320 to 1440 pixels, search, keyboard navigation, section switching, themes and reading without JavaScript. Inspect screenshots under `site/test-results/`. These checks use simulated browser viewports. Test real devices and assistive technology separately.

## Review the private preview on loopback

The smaller private preview contains the original single-page guides. Use the public build above to review the generated handbook and release screenshots. From the source root, use an empty destination outside the checkout. This preview uses only the Python standard library.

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

The offline unit tests above use disposable media fixtures for structural checks. They provide no playback or product evidence.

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

## Fleet example · مثال الأسطول

On each home page, deselect the parked pickup. The rate should fall from OMR 0.167 to 0.117 per km. Keep only the van, then move the trip slider to its minimum. The rate becomes unavailable. Reset the example to restore both displays. This is a local illustration with fictional costs. Without scripts the initial amounts and arithmetic remain readable.

في كلتا الصفحتين الرئيسيتين، أزل علامة الاختيار عن المركبة المتوقفة. تنخفض تكلفة الكيلومتر من 0.167 إلى 0.117 ريال عُماني. أبقِ الشاحنة الصغيرة ذات تكلفة الوقود وحدها وحرّك مؤشّر الرحلة إلى أدنى قراءة. تصبح تكلفة الكيلومتر غير متاحة. أعد ضبط المثال لاستعادة القيم في العرضين. يعمل المثال محليًا ببيانات افتراضية وتظل المبالغ والحسابات الأولية مقروءة عند تعطيل جافاسكربت.
