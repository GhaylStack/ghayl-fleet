# Web fonts

Dashboard and Admin serve their core typography from `public/fonts/core`. Dashboard serves optional Appearance choices from `public/fonts/appearance`. The application only loads these files from its own origin. Existing Tajawal assets retain their separate notice.

Each directory contains the font families’ original SIL Open Font License 1.1 notices and `provenance.json` with sources, sizes and SHA-256 values. The WOFF2 bytes are the Google Fonts distributions. The local stylesheet replaces their original URLs with the corresponding relative paths and keeps the original font settings and Unicode ranges. The notice files are from the [Google Fonts catalog revision](https://github.com/google/fonts/tree/1179807583d55291a13604e30b6affd988d08bb4/ofl).
