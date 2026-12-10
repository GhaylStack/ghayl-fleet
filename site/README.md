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
