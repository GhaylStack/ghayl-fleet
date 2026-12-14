"""Fleet handbook. Navigation and article layout adapted from GhaylStack.github.io 400b04f."""
import html
import json
import re
from pathlib import Path
from urllib.parse import urlsplit

ROOT = Path(__file__).resolve().parent / "handbook"
SECTIONS = [
    ("start", "Getting started", "البداية", "quickstart releases workspace troubleshooting"),
    ("operations", "Fleet operations", "تشغيل الأسطول", "vehicles import assignments trips routing"),
    ("service", "Maintenance and stock", "الصيانة والمخزون", "inspections maintenance parts tires warranties"),
    ("costs", "Energy and costs", "الطاقة والتكاليف", "fuel-cards charging expenses reports"),
    ("integrations", "Optional capabilities", "الإمكانات الاختيارية", "devices outlook mobile"),
    ("developers", "Development", "التطوير", "architecture permissions api development testing"),
    ("hosting", "Hosting and recovery", "الاستضافة والاستعادة", "deployment backup upgrade"),
]
OPERATOR = "docs/OPERATOR-GUIDE.md"
API = "src/Modules/Fleet/API-CONTRACT.md"
SOURCES = {
    "quickstart": "docs/FIRST-RUN.md", "releases": "START-HERE.md",
    "workspace": "docs/FIRST-RUN.md", "troubleshooting": "docs/FIRST-RUN.md",
    "routing": "docs/integrations/routing.md", "fuel-cards": "src/Modules/Fleet/FUEL-CARD-HTTP.md",
    "charging": API, "reports": API, "devices": "docs/integrations/devices.md",
    "outlook": "docs/integrations/README.md", "mobile": "clients/mobile/README.md",
    "architecture": "docs/OPERATIONS.md", "permissions": API, "api": API,
    "development": "DEVELOPMENT.md", "testing": "docs/acceptance/v1.1.0.md",
    "deployment": "docs/OPERATIONS.md", "backup": "docs/OPERATIONS.md", "upgrade": "docs/FIRST-RUN.md",
}
LEGACY = {
    "quickstart": "quickstart", "configuration": "workspace", "workflows": "trips",
    "data": "import", "status": "testing", "privacy": "deployment", "access": "permissions",
    "connections": "fuel-cards", "recovery": "backup", "release": "releases",
}

T = {
 'en': dict(docs='Documentation', home='Website', search='Search documentation', close='Close', menu='Browse documentation', toc='On this page', next='Next', previous='Previous', source='View article source', code='Code', copy='Copy', copied='Copied', failed='Select and copy', results='results', none='No results. Try another term.', loading='Searching the handbook…', unavailable='Search could not load. Browse the sections below.', hint='Search commands, concepts, modules…', skip='Skip to the article', read='min read', language='العربية', theme='Switch color theme', back='Back to top', overview='Documentation home', edited='Release reference', title='Ghayl Fleet handbook', intro='Start a workspace, dispatch a vehicle or trace a cost to its source.', start='Run locally', browse='Browse all topics', topics='guides', sourcecode='Platform source', footer='Ghayl Fleet', keys='Use ↑ ↓ to move, Enter to open and Esc to close.'),
 'ar': dict(docs='التوثيق', home='الموقع', search='ابحث في التوثيق', close='إغلاق', menu='تصفّح التوثيق', toc='في هذه الصفحة', next='التالي', previous='السابق', source='مصدر المقالة', code='كود', copy='نسخ', copied='تم النسخ', failed='حدّد النص وانسخه', results='نتيجة', none='لا توجد نتائج. جرّب كلمة أخرى.', loading='جارٍ البحث في الدليل…', unavailable='تعذّر تحميل البحث. تصفّح الأقسام أدناه.', hint='ابحث عن أمر أو مفهوم أو وحدة…', skip='انتقل إلى المقالة', read='دقائق قراءة', language='English', theme='تبديل المظهر', back='إلى أعلى الصفحة', overview='رئيسية التوثيق', edited='مرجع الإصدار', title='دليل غيل فليت', intro='أنشئ مساحة عمل، أو جدوِل رحلة، أو تتبّع تكلفة مركبة حتى مصدرها.', start='شغّل فليت محليًا', browse='تصفّح جميع الموضوعات', topics='دليلًا', sourcecode='مصدر المنصة', footer='غيل فليت', keys='استخدم ↑ ↓ للتنقل، وEnter للفتح، وEsc للإغلاق.'),
}
ICONS = {
 'search': '<circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 5 5"/>',
 'theme': '<path class="moon" d="M20.8 13.2A9 9 0 0 1 10.8 3.2a9 9 0 1 0 10 10Z"/><g class="sun"><circle cx="12" cy="12" r="4"/><path d="M12 2v2M12 20v2M2 12h2M20 12h2M4.93 4.93l1.42 1.42M17.65 17.65l1.42 1.42M4.93 19.07l1.42-1.42M17.65 6.35l1.42-1.42"/></g>',
 'menu': '<path d="M4 6h16M4 12h16M4 18h16"/>',
 'book': '<path d="M12 5C9 3 5 3 3 4v15c3-1 6-1 9 1 3-2 6-2 9-1V4c-2-1-6-1-9 1Zm0 0v15"/>',
 'code': '<path d="m8 6-6 6 6 6m8-12 6 6-6 6M14 3l-4 18"/>',
 'layers': '<path d="m12 3 10 5-10 5L2 8Zm-10 9 10 5 10-5M2 17l10 5 10-5"/>',
 'shield': '<path d="m12 2 8 3v7c0 5-8 10-8 10S4 17 4 12V5Zm-4 10 3 3 5-6"/>',
 'terminal': '<rect x="2" y="3" width="20" height="18" rx="3"/><path d="m6 8 4 4-4 4m7 0h5"/>',
 'copy': '<rect x="8" y="8" width="12" height="13" rx="2"/><path d="M16 5V3H3v14h2"/>',
}

def icon(name):
    return f'<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">{ICONS.get(name, ICONS["book"])}</svg>'

def e(value):
    return html.escape(str(value), quote=True)


def load_articles(tokens):
    articles = {"ar": {}, "en": {}}
    for lang, items in articles.items():
        for key, en, ar, slugs in SECTIONS:
            for slug in slugs.split():
                path = ROOT / lang / (slug + ".md")
                if path.is_symlink() or slug in items:
                    raise ValueError("Invalid article " + slug)
                raw = path.read_text(encoding="utf-8")
                if slug == "releases" and tokens:
                    for target in ("@zip", "@sums", "@notes"):
                        if f"]({tokens[target]})" not in raw:
                            raise ValueError("Release link is out of date in " + lang)
                    raw, count = re.subn(r"`[0-9a-f]{64}`", "`" + tokens["@digest"] + "`", raw)
                    if count != 1:
                        raise ValueError("Expected a single release checksum in " + lang)
                title, description, body = raw.strip().split("\n\n", 2)
                if not title.startswith("# ") or not body.startswith("## "):
                    raise ValueError("Expected an article title, summary and sections in " + slug)
                items[slug] = dict(key=key, section=ar if lang == "ar" else en,
                                   title=title[2:], description=description, body=body)
    return articles


def render_article(page, lang, items, docs):
    from markdown_it import MarkdownIt
    md = MarkdownIt("commonmark", {"html": False}).enable("table")
    tokens = md.parse(page["body"])
    headings = []
    for i, token in enumerate(tokens):
        if token.type == "heading_open":
            anchor = f"part-{len(headings) + 1}"
            token.attrSet("id", anchor)
            headings.append((anchor, tokens[i + 1].content))
        for child in token.children or []:
            if child.type == "code_inline":
                child.attrSet("dir", "ltr")
            elif child.type == "image":
                child.attrSet("loading", "lazy")
            elif child.type == "link_open":
                href = child.attrGet("href")
                if href.endswith(".md"):
                    if href[:-3] not in items:
                        raise ValueError("Unknown Fleet topic " + href)
                    child.attrSet("href", docs + href[:-3] + "/")

    def fence(ts, idx, opts, env):
        item = ts[idx]
        return (f'<div class="code-block"><div class="code-toolbar"><span dir="ltr">{e(item.info)}</span>'
                f'<button type="button" data-code-copy>{icon("copy")}<span>{T[lang]["copy"]}</span></button></div>'
                f'<pre tabindex="0" dir="ltr"><code>{e(item.content)}</code></pre></div>')

    md.renderer.rules["fence"] = fence
    md.renderer.rules["table_open"] = lambda *args: '<div class="table-wrap" tabindex="0"><table>'
    md.renderer.rules["table_close"] = lambda *args: '</table></div>'
    body = md.renderer.render(tokens, md.options, {})
    return body, headings, " ".join(html.unescape(re.sub(r"<[^>]+>", " ", body)).split())


def navigation(items, lang, slug, docs):
    def link(target, label):
        current = ' aria-current="page"' if target == slug else ""
        href = docs + (target + "/" if target else "")
        return f'<a href="{href}"{current}>{label}</a>'

    parts = [link("", icon("book") + T[lang]["overview"]).replace("<a ", '<a class="nav-home" ')]
    for key, en, ar, slugs in SECTIONS:
        expanded = " open" if not slug or slug in slugs.split() else ""
        links = "".join(link(s, e(items[s]["title"])) for s in slugs.split())
        parts.append(f'<details{expanded}><summary>{ar if lang == "ar" else en}</summary><div>{links}</div></details>')
    return "".join(parts)


def landing(items, lang, docs):
    labels = T[lang]
    content = f"""
<header class="landing-header"><p class="eyebrow"><bdi>GHAYL FLEET</bdi> / {labels['docs']}</p>
<h1>{labels['title']}</h1><p class="lead">{labels['intro']}</p>
<div class="landing-actions"><a class="primary" href="{docs}quickstart/">{labels['start']}</a>
<button class="search-trigger secondary" type="button">{icon('search')}{labels['search']}</button></div></header>
<div class="start-cards">"""
    for key, glyph in (("workspace", "layers"), ("trips", "book"), ("maintenance", "shield"),
                       ("reports", "layers"), ("development", "code"), ("backup", "terminal")):
        p = items[key]
        content += (f'<a href="{docs}{key}/">{icon(glyph)}<h2>{e(p["title"])}</h2>'
                    f'<p>{e(p["description"])}</p></a>')
    content += (f'</div><div class="directory-heading"><h2>{labels["browse"]}</h2>'
                f'<span>{len(items)} {labels["topics"]}</span></div><div class="directory">')
    for key, en, ar, slugs in SECTIONS:
        links = "".join(f'<li><a href="{docs}{s}/">{e(items[s]["title"])}</a></li>' for s in slugs.split())
        content += f'<section id="section-{key}"><h2>{ar if lang == "ar" else en}</h2><ul>{links}</ul></section>'
    return content + "</div>"


def document(items, lang, slug, base, project, version):
    labels = T[lang]
    rtl = lang == "ar"
    other = "en" if rtl else "ar"
    root = urlsplit(base).path
    home = root + ("index.html" if rtl else "index.en.html")
    docs = root + f"docs/{lang}/"
    tail = slug + "/" if slug else ""
    peer = root + f"docs/{other}/" + tail
    url = base + f"docs/{lang}/" + tail
    page = items.get(slug)
    title = (page["title"] + " · Ghayl Fleet" if page else labels["title"]) + " · " + labels["docs"]
    desc = page["description"] if page else labels["intro"]
    crumbs = f'<a href="{docs}">{labels["docs"]}</a>'
    toc = ""
    if not page:
        content = landing(items, lang, docs)
    else:
        body, headings, page["plain"] = render_article(page, lang, items, docs)
        crumbs += f'<span aria-hidden="true">/</span><a href="{docs}#section-{page["key"]}">{page["section"]}</a>'
        reference = f'{project}/blob/{version}/{SOURCES.get(slug, OPERATOR)}'
        content = f"""
<header class="article-header"><h1>{e(page['title'])}</h1><p class="lead">{e(desc)}</p>
<div class="article-meta"><a href="{reference}">{labels['edited']} <bdi>{version}</bdi></a></div></header>
<div class="prose">{body}</div>
<nav class="paging" aria-label="{'تسلسل القراءة' if rtl else 'Reading order'}">"""
        keys = list(items)
        for direction, delta in (("previous", -1), ("next", 1)):
            i = keys.index(slug) + delta
            if 0 <= i < len(keys):
                key = keys[i]
                content += (f'<a class="{direction}" href="{docs}{key}/"><small>{labels[direction]}</small>'
                            f'<strong>{e(items[key]["title"])}</strong></a>')
        source = f"{project}/blob/main/site/handbook/{lang}/{slug}.md"
        content += (f'</nav><div class="article-tools"><a href="{source}">{labels["source"]}</a>'
                    f'<a href="#top">{labels["back"]}</a></div>')
        links = "".join(f'<a href="#{anchor}">{e(text)}</a>' for anchor, text in headings)
        toc = f'<aside class="toc" aria-label="{labels["toc"]}"><strong>{labels["toc"]}</strong>{links}</aside>'
    translations = json.dumps(labels, ensure_ascii=False).replace("<", "\\u003c")
    return f"""<!doctype html>
<html lang="{lang}" dir="{'rtl' if rtl else 'ltr'}" data-base="{root}">
<head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<meta name="color-scheme" content="dark light"><title>{e(title)}</title><meta name="description" content="{e(desc)}">
<link rel="icon" href="{root}assets/favicon.svg"><link rel="canonical" href="{url}">
<link rel="alternate" hreflang="{lang}" href="{url}"><link rel="alternate" hreflang="{other}" href="{base}docs/{other}/{tail}">
<meta property="og:title" content="{e(title)}"><meta property="og:description" content="{e(desc)}">
<meta property="og:type" content="article"><meta property="og:url" content="{url}">
<script>try{{document.documentElement.dataset.theme=localStorage.getItem('theme')||localStorage.getItem('ghayl-fleet-site-theme')||(matchMedia('(prefers-color-scheme:light)').matches?'light':'dark')}}catch{{}}</script>
<link rel="stylesheet" href="{root}docs/assets/docs.css?v=gallery-3"><script defer src="{root}docs/assets/docs.js?v=gallery-3"></script>
<noscript><style>.search-trigger,#theme,.mobile-bar,.code-toolbar button{{display:none!important}}@media(max-width:760px){{.docs-sidebar{{display:block;position:static;width:100%;height:auto;box-shadow:none}}.docs-layout{{display:flex!important;flex-direction:column}}.docs-sidebar{{order:2}}}}</style></noscript></head>
<body id="top" data-page="{slug}"><a class="skip-link" href="#article">{labels['skip']}</a>
<header class="docs-header"><a class="brand" href="{home}"><img src="{root}assets/ghayl-mark.svg" alt="" width="32" height="32"><span>Ghayl <strong>Fleet</strong></span></a>
<a class="docs-label" href="{docs}">{labels['docs']}</a><a class="version" href="{docs}releases/"><bdi>{version}</bdi></a>
<div class="header-spacer"></div><button class="search-trigger header-search" type="button" aria-label="{labels['search']}" aria-keyshortcuts="Control+k Meta+k">{icon('search')}<span>{labels['search']}</span> <kbd dir="ltr">⌘ K</kbd></button>
<a class="language-switch" href="{peer}" lang="{other}" hreflang="{other}">{labels['language']}</a>
<button id="theme" data-theme-toggle class="icon-button" type="button" aria-label="{labels['theme']}">{icon('theme')}</button>
<a class="website-link" href="{home}">{labels['home']}</a></header>
<div class="mobile-bar"><button id="docs-menu-toggle" type="button" aria-expanded="false" aria-controls="docs-sidebar">{icon('menu')}{labels['menu']}</button>
<span>{page['section'] if page else labels['docs']}</span></div><div class="sidebar-scrim" hidden></div>
<div class="docs-layout {'' if page else 'is-index'}"><nav id="docs-sidebar" class="docs-sidebar" aria-label="{labels['menu']}">{navigation(items,lang,slug,docs)}</nav>
<main id="article" tabindex="-1"><nav class="breadcrumbs" aria-label="{'مسار الصفحة' if rtl else 'Breadcrumb'}">{crumbs}</nav>{content}
<footer class="docs-footer"><span>{labels['footer']}</span><a href="{project}">GitHub</a><a href="{root}notices.html#{lang}">MIT</a></footer></main>{toc}</div>
<dialog id="doc-search" aria-labelledby="search-heading"><div class="search-top"><h2 id="search-heading">{labels['search']}</h2>
<button class="close-search icon-button" type="button" aria-label="{labels['close']}">×</button></div>
<label class="search-field">{icon('search')}<input type="search" id="search-input" autocomplete="off" placeholder="{labels['hint']}" aria-label="{labels['search']}"></label>
<p id="search-status" role="status"></p><div id="search-results"></div><p class="search-help">{labels['keys']}</p></dialog>
<script type="application/json" id="docs-labels">{translations}</script></body></html>"""


def build(data, base, project, version, tokens):
    articles = load_articles(tokens)
    allowed = {
        "https://learn.microsoft.com/dotnet/", "https://www.postgresql.org/docs/",
        "https://docs.docker.com/compose/", "https://aspire.dev/get-started/first-app/",
        "https://react.dev/learn", "https://www.typescriptlang.org/docs/",
        "https://vite.dev/guide/", "https://tailwindcss.com/docs",
    }
    data["assets/identity/github.png"] = (ROOT / "github.png").read_bytes()
    urls = []
    for bundle, asset in (("app.js", "technology.js"), ("styles.css", "technology.css")):
        data[bundle] += b"\n" + (ROOT / asset).read_text(encoding="utf-8").encode()
    for asset in ("docs.css", "docs.js"):
        data["docs/assets/" + asset] = (ROOT / asset).read_text(encoding="utf-8").encode()
    for lang, items in articles.items():
        index = []
        for slug in ["", *items]:
            path = "docs/" + lang + "/" + (slug + "/" if slug else "")
            data[path + "index.html"] = document(items, lang, slug, base, project, version).encode()
            urls.append(f"<url><loc>{base}{path}</loc></url>")
            if not slug:
                continue
            page = items[slug]
            peer = articles["en" if lang == "ar" else "ar"][slug]
            index.append(dict(title=page["title"], section=page["section"], description=page["description"],
                              text=page["plain"], aliases=slug + " " + peer["title"] + " " + peer["description"],
                              url=urlsplit(base).path + path))
            allowed.add(f"{project}/blob/{version}/{SOURCES.get(slug, OPERATOR)}")
            allowed.add(f"{project}/blob/main/site/handbook/{lang}/{slug}.md")
        data[f"docs/search-{lang}.json"] = json.dumps(index, ensure_ascii=False).encode()
    data["docs/index.html"] = data["docs/ar/index.html"]
    data["sitemap.xml"] = data["sitemap.xml"].replace(b"</urlset>", "".join(urls).encode() + b"</urlset>")
    return allowed


def startup(lang, docs):
    # Reuse the reviewed commands in the quickstart so the two surfaces stay in sync.
    article = (ROOT / lang / "quickstart.md").read_text(encoding="utf-8")
    windows, linux = (block for block in re.findall(r"```(?:powershell|sh)\n(.*?)\n```", article, re.S)
                      if block.startswith((".\\run-local.cmd", "cd deploy/docker")))
    if lang == "ar":
        title, platform, copy = "شغّل غيل فليت على جهازك", "نظام التشغيل", "نسخ"
        intro = "جهّز Docker مع Compose، وتحقّق من الحزمة وفكّ ضغطها. افتح الطرفية في مجلد المشروع واختر نظام التشغيل."
        verify, next_step = "تحقّق من الحزمة", "افحص الجاهزية وأنشئ مساحة العمل"
    else:
        title, platform, copy = "Run Ghayl Fleet locally", "Operating system", "Copy"
        intro = "Start Docker with Compose, verify the download and extract it. Open a terminal in the project folder and choose your operating system."
        verify, next_step = "Verify the ZIP", "Check readiness and set up your workspace"
    commands = ""
    for key, name, code in (("win", "PowerShell", windows), ("linux", "Linux / WSL2", linux)):
        commands += f'''<div id="start-{key}" class="start-command">
<div class="start-bar"><span dir="ltr">{name}</span><button type="button" data-copy="cmd-{key}">{icon("copy")}{copy}</button></div>
<pre tabindex="0" dir="ltr"><code id="cmd-{key}">{e(code)}</code></pre></div>'''
    return f'''<section class="container local-start" id="start" aria-labelledby="start-heading">
<div><span class="eyebrow" dir="ltr">01 / GHAYL FLEET</span><h2 id="start-heading">{title}</h2>
<p>{intro}</p><div class="feature-links"><a href="{docs}releases/">{verify}</a><a href="{docs}quickstart/#part-4">{next_step}</a></div></div>
<div class="start-shell">
<div role="group" aria-label="{platform}" hidden data-system>
<button type="button" dir="ltr" aria-controls="start-win" aria-pressed="true">Windows</button>
<button type="button" dir="ltr" aria-controls="start-linux" aria-pressed="false">Linux / WSL2</button>
</div>{commands}</div></section>'''


def connect(text, name, lang, project):
    """Keep the single-page guide usable for old bookmarks and without JS."""
    root = f"docs/{lang}/"
    if name.startswith("docs"):
        label = "تصفّح التوثيق الكامل" if lang == "ar" else "Browse the full handbook"
        return text.replace('<div class="docs-intro">',
                            f'<div class="docs-intro"><a class="text-link" href="{root}">{label}</a>')
    if not name.startswith("index"):
        return text
    old = "docs.html" if lang == "ar" else "docs.en.html"
    for fragment, slug in LEGACY.items():
        text = text.replace(f'href="{old}#{fragment}"', f'href="{root}{slug}/"')
    text = text.replace(f'href="{old}">', f'href="{root}">')
    # Keep setup after the product tour and technology guide in both reading orders.
    setup = "التشغيل" if lang == "ar" else "Setup"
    label = "البحث في التوثيق" if lang == "ar" else "Search documentation"
    search = (f'<a href="{root}?search" class="icon-button handbook-search" aria-keyshortcuts="Control+k Meta+k" '
              f'aria-label="{label}" title="{label} (Ctrl K)">{icon("search")}<kbd dir="ltr">Ctrl K</kbd></a>')
    text = text.replace("<!--search-link-->", search)
    text = text.replace("<!--github-link-->", f'<a class="repo-link" href="{project}"><img src="assets/identity/github.png" alt="GitHub" width="24" height="24"></a>')
    fragment = (ROOT / f"home-{lang}.html").read_text(encoding="utf-8")
    tech = "التقنيات" if lang == "ar" else "Tech"
    text = text.replace("<!--tech-link-->", f'<a href="#technology">{tech}</a><a href="#start">{setup}</a>')
    sections, *topics = re.split(r"<!--topic-(\d+)-->", fragment)
    for number, links in zip(topics[::2], topics[1::2]):
        text = text.replace(f"<!--topic-{number}-->", links.strip())
    docs_marker = 'id="docs"'
    insert = sections.rfind("<section", 0, sections.index(docs_marker))
    return text.replace("<!--handbook-->", sections[:insert] + startup(lang, root) + "\n" + sections[insert:])
