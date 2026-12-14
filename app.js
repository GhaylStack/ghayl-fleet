/* The Ghayl Fleet site uses local assets and no third-party services. */
(() => {
  "use strict";

  const english = {
    themeLight: "Switch to light theme", themeDark: "Switch to dark theme",
    menuOpen: "Open navigation", menuClose: "Close navigation",
    copied: "Commands copied", copyFailed: "Select the commands and copy them manually."
  };
  const arabic = {
    themeLight: "التبديل إلى السمة الفاتحة", themeDark: "التبديل إلى السمة الداكنة",
    menuOpen: "فتح القائمة", menuClose: "إغلاق القائمة",
    copied: "نُسخت الأوامر", copyFailed: "حدّد الأوامر وانسخها يدويًا."
  };

  const audiences = {
    ar: {
      owner: { title: "مركباتك ومواعيدها، بوضوح.", description: "احتفظ بسجل المركبة والصيانة والوقود، وابدأ بإجراءات بسيطة دون إلزامك بدورة موافقات طويلة.", tags: ["سجل المركبة", "الصيانة", "الوقود"] },
      team: { title: "فريق يعرف مهمته ومركبته.", description: "نسّق المهام والسائقين والمواعيد، وراجع التوافر والحالة الفنية قبل التخصيص، مع سياسة موافقة تلائم فريقك.", tags: ["المهام", "التخصيص", "التوافر"] },
      organization: { title: "نطاق واضح لكل مسؤولية.", description: "نظّم العمل عبر الوحدات والأدوار، وراجع الصلاحيات والموافقات والسجلات بما يناسب هيكلك التنظيمي.", tags: ["الأدوار", "الموافقات", "النطاق التنظيمي"] }
    },
    en: {
      owner: { title: "Your vehicles and their care, clearly organized.", description: "Keep vehicle, maintenance, and fuel records together. Start with simple actions and an approval policy that fits your work.", tags: ["Vehicle records", "Maintenance", "Fuel"] },
      team: { title: "A team that knows its task and vehicle.", description: "Coordinate tasks, drivers, and timing. Review availability and technical status before assignment, with approvals that fit your team.", tags: ["Tasks", "Assignments", "Availability"] },
      organization: { title: "A clear scope for every responsibility.", description: "Organize work across units and roles. Review permissions, approvals, and records to fit your organizational structure.", tags: ["Roles", "Approvals", "Organizational scope"] }
    }
  };

  function readPreference(key) {
    try { return localStorage.getItem(key); } catch { return null; }
  }
  function savePreference(key, value) {
    try { localStorage.setItem(key, value); } catch { /* Preferences are optional. */ }
  }

  const queryLanguage = new URLSearchParams(window.location.search).get("lang");
  const language = document.documentElement.lang;
  const alternate = document.querySelector("[data-language-toggle]");
  function linkSection() {
    alternate.hash = location.hash;
  }
  linkSection();
  window.addEventListener("hashchange", linkSection);
  if (["ar", "en"].includes(queryLanguage) && queryLanguage !== language) {
    location.replace(alternate.href);
    return;
  }
  // The website and handbook share a preference with the rest of GhaylStack.
  // Keep a previously chosen product preference until the first shared change.
  const themeButton = document.querySelector('[data-theme-toggle]');
  const systemTheme = window.matchMedia('(prefers-color-scheme: dark)');
  const legacyThemeKey = 'ghayl-fleet-site-theme';
  function savedTheme() {
    try {
      for (const key of ['theme', legacyThemeKey]) {
        const value = localStorage.getItem(key);
        if (value === 'dark' || value === 'light') return value;
      }
    } catch { /* Storage is optional, including on local file previews. */ }
    return null;
  }
  let selectedTheme = savedTheme();
  function syncTheme() {
    const root = document.documentElement;
    const dark = selectedTheme ? selectedTheme === 'dark' : systemTheme.matches;
    const name = dark ? 'dark' : 'light';
    const ar = root.lang === 'ar';
    root.dataset.theme = name;
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', dark ? '#071827' : '#f5f9fb');
    if (themeButton) {
      const action = dark
        ? (ar ? 'التبديل إلى السمة الفاتحة' : 'Switch to light theme')
        : (ar ? 'التبديل إلى السمة الداكنة' : 'Switch to dark theme');
      themeButton.setAttribute('aria-label', action);
      themeButton.title = action;
      themeButton.hidden = false;
    }
    // Keep open dialogs and non-script image links in sync with the chosen view.
    for (const image of document.querySelectorAll('img[src*="assets/tour/"]')) {
      const path = image.getAttribute('src');
      const next = path.replace(/-(dark|light)\.png$/, '-' + name + '.png');
      if (path !== next) image.setAttribute('src', next);
      const link = image.closest('a');
      if (link?.getAttribute('href')?.endsWith('.png')) link.setAttribute('href', next);
    }
  }
  themeButton?.addEventListener('click', () => {
    selectedTheme = document.documentElement.dataset.theme === 'dark' ? 'light' : 'dark';
    try { localStorage.setItem('theme', selectedTheme); } catch { /* Remains usable in memory. */ }
    syncTheme();
  });
  systemTheme.addEventListener?.('change', () => { if (!selectedTheme) syncTheme(); });
  window.addEventListener?.('storage', event => {
    if (event.key === 'theme' || event.key === legacyThemeKey || event.key === null) {
      selectedTheme = savedTheme();
      syncTheme();
    }
  });
  window.addEventListener?.('pageshow', event => {
    if (event.persisted) { selectedTheme = savedTheme() || selectedTheme; syncTheme(); }
  });
  syncTheme();
  let audience = "owner";
  let toastTimeout;
  const menuButton = document.querySelector("[data-menu-toggle]");
  const navigation = document.querySelector(".main-nav");
  const copyFor = (key) => (language === "ar" ? arabic : english)[key] || key;

  // One fictional trip. Keep the same recorded cost while varying the
  // completed distance. Calculate in baisa so half-units round up exactly.
  const trip = document.querySelector("[data-trip]");
  if (trip) {
    const reading = trip.querySelector("#trip-reading");
    const road = trip.querySelector("#route");
    const map = trip.querySelector(".trip-map");
    const length = road.getTotalLength();
    const start = Number(reading.min);
    const range = Number(reading.max) - start;
    // Keep positions tied to distance rather than treating a curved road as a straight line.
    const points = Array.from({length: range + 1}, (_, i) => road.getPointAtLength(length * i / range));
    const ar = language === "ar";
    const numbers = new Intl.NumberFormat(language, { numberingSystem: "latn" });
    const updateTrip = () => {
      const distance = reading.valueAsNumber - start;
      const progress = length * distance / range;
      const point = points[distance];
      const before = points[Math.max(0, distance - 1)];
      const after = points[Math.min(range, distance + 1)];
      const bearing = Math.atan2(after.y - before.y, after.x - before.x) * 180 / Math.PI;
      const position = trip.querySelector("[data-marker]");
      position.setAttribute("transform", "translate(" + point.x + " " + point.y + ")");
      position.querySelector("[data-heading]").setAttribute("transform", "rotate(" + bearing + ")");
      position.removeAttribute("visibility");
      trip.querySelector("[data-progress]").setAttribute("stroke-dasharray", progress + " " + length);
      trip.querySelector("[data-distance]").textContent = numbers.format(distance);
      trip.querySelector("[data-rate]").textContent = distance
        ? "OMR " + (Math.round(6250 / distance) / 1000).toFixed(3) : "—";
      const value = numbers.format(reading.valueAsNumber);
      trip.querySelector("[data-reading]").textContent = value;
      reading.setAttribute("aria-valuetext", value + (ar ? " كم" : " km"));
      trip.querySelector("[data-trip-note]").textContent = distance
        ? (ar ? "التكلفة المسجّلة مقسومة على مسافة الرحلة المكتملة." : "Recorded cost divided by the completed trip distance.")
        : (ar ? "لا تظهر تكلفة الكيلومتر دون مسافة مسجّلة." : "Cost per km is unavailable without recorded distance.");
    };
    const yard = document.querySelector("#fleet-example");
    if (yard) {
      const boxes = [...yard.querySelectorAll("input")];
      const costs = [6250, 2500, 3750];
      const paints = ["var(--van)", "var(--car)", "var(--pickup)"];
      const refresh = () => {
        const km = [reading.valueAsNumber - Number(reading.min), 50, 0];
        yard.querySelector("[data-yard-km]").textContent = numbers.format(km[0]);
        const selected = boxes.map((box, i) => box.checked ? costs[i] : 0);
        const total = selected.reduce((a, b) => a + b, 0);
        const distance = km.reduce((sum, value, i) => sum + (boxes[i].checked ? value : 0), 0);
        const money = n => "OMR " + (n / 1000).toFixed(3);
        let end = 0;
        const segments = selected.map((amount, i) => {
          const start = end;
          end += amount * 100 / (total || 1);
          return paints[i] + " " + start + "% " + end + "%";
        });
        yard.querySelector(".yard-dial").style.background = total ? "conic-gradient(" + segments.join(",") + ")" : "#446076";
        yard.querySelector("[data-yard-rate]").textContent = distance ? money(Math.round(total / distance)) : "—";
        yard.querySelector("[data-yard-math]").textContent = money(total) + " ÷ " + numbers.format(distance) + (ar ? " كم" : " km");
        const share = total ? Math.round(selected[2] * 100 / total) : 0;
        yard.querySelector("[data-yard-note]").textContent = !total ?
          (ar ? "اختر مركبة لمراجعة التكلفة." : "Select a vehicle to review its costs.") : !distance ?
          (ar ? "لا تتوفر تكلفة الكيلومتر دون مسافة مسجّلة." : "No recorded distance. Cost per kilometre is unavailable.") : !share ?
          (ar ? "استبعدت فاتورة الصيانة من المثال." : "The service bill is excluded from this example.") :
          (ar ? "تمثّل المركبة المتوقفة " + share + "% من التكاليف ولا تضيف مسافة." :
            "The parked pickup accounts for " + share + "% of costs and adds no distance.");
      };
      boxes.forEach(box => {
        box.hidden = false;
        box.addEventListener("change", refresh);
      });
      yard.querySelector(".yard-tools").hidden = false;
      yard.querySelector("[data-yard-reset]").addEventListener("click", () => {
        boxes.forEach(box => { box.checked = true; });
        reading.value = reading.defaultValue;
        updateTrip();
        refresh();
      });
      reading.addEventListener("input", refresh);
      refresh();
    }
    updateTrip();
    reading.addEventListener("input", updateTrip);
    trip.querySelector(".trip-adjust").hidden = false;
    // The native range is the single input for the map, the keyboard and the fleet report.
    if (window.PointerEvent) {
      const plot = trip.querySelector(".trip-plot");
      let drag = null;
      function setFromPointer(event) {
        const transform = map.getScreenCTM();
        if (!transform) return;
        const x = new DOMPoint(event.clientX, event.clientY).matrixTransform(transform.inverse()).x;
        // This illustrative road always travels left to right. Snap to its nearest kilometre.
        const km = points.reduce((closest, p, i) =>
          Math.abs(p.x - x) < Math.abs(points[closest].x - x) ? i : closest, 0);
        if (reading.valueAsNumber === start + km) return;
        reading.valueAsNumber = start + km;
        reading.dispatchEvent(new Event("input", {bubbles: true}));
      }
      plot.addEventListener("pointerdown", event => {
        if (!event.isPrimary || event.button !== 0 || drag) return;
        plot.setPointerCapture(event.pointerId);
        drag = {id: event.pointerId, x: event.clientX};
        plot.classList.add("steering");
      });
      plot.addEventListener("pointermove", event => {
        if (event.pointerId !== drag?.id) return;
        if (event.pointerType === "touch" && Math.abs(event.clientX - drag.x) < 7) return;
        setFromPointer(event);
      });
      plot.addEventListener("pointerup", event => {
        if (event.pointerId === drag?.id) setFromPointer(event);
      });
      plot.addEventListener("lostpointercapture", event => {
        if (event.pointerId !== drag?.id) return;
        drag = null;
        plot.classList.remove("steering");
      });
      plot.classList.add("drivable");
      plot.querySelector(".route-hint").hidden = false;
    }
    if ("IntersectionObserver" in window) {
      const arrival = new IntersectionObserver(entries => {
        for (const {target, isIntersecting} of entries) {
          target.classList.toggle("trip-visible", isIntersecting);
          if (isIntersecting && target !== map) arrival.unobserve(target);
        }
      }, {threshold: 0.08});
      map.querySelector("[data-trail]").removeAttribute("visibility");
      arrival.observe(map);
      document.querySelectorAll(".yard-board, .workflow-steps li, .preview-panel").forEach(node => arrival.observe(node));
    }
  }

  function updateAudience() {
    const selected = audiences[language][audience];
    document.querySelectorAll("[data-audience]").forEach((button) => {
      button.setAttribute("aria-pressed", String(button.dataset.audience === audience));
    });
    const title = document.querySelector("[data-audience-title]");
    const description = document.querySelector("[data-audience-description]");
    const tags = document.querySelector("[data-audience-tags]");
    if (title) title.textContent = selected.title;
    if (description) description.textContent = selected.description;
    if (tags) {
      tags.replaceChildren(...selected.tags.map((label) => {
        const tag = document.createElement("span");
        tag.textContent = label;
        return tag;
      }));
    }
  }

  function setMenu(open) {
    if (!navigation || !menuButton) return;
    navigation.dataset.open = String(open);
    menuButton.setAttribute("aria-expanded", String(open));
    menuButton.setAttribute("aria-label", copyFor(open ? "menuClose" : "menuOpen"));
  }

  menuButton?.addEventListener("click", () => setMenu(navigation?.dataset.open !== "true"));
  navigation?.querySelectorAll("a").forEach((link) => link.addEventListener("click", () => setMenu(false)));
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && navigation?.dataset.open === "true") {
      setMenu(false);
      menuButton?.focus();
    }
  });
  document.addEventListener("click", (event) => {
    if (navigation?.dataset.open === "true" && event.target instanceof Node &&
      !navigation.contains(event.target) && !menuButton?.contains(event.target)) setMenu(false);
  });

  const handbookSearch = document.querySelector(".handbook-search");
  if (handbookSearch) document.addEventListener("keydown", event => {
    if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === "k") {
      event.preventDefault();
      location.assign(handbookSearch.href);
    }
  });

  const platforms = document.querySelector("[data-system]");
  if (platforms) {
    const buttons = platforms.querySelectorAll("button");
    function showCommands(selected) {
      for (const button of buttons) {
        button.setAttribute("aria-pressed", String(button === selected));
        document.getElementById(button.getAttribute("aria-controls")).hidden = button !== selected;
      }
    }
    buttons.forEach(button => button.addEventListener("click", () => showCommands(button)));
    showCommands(buttons[0]);
    platforms.hidden = false;
  }

  const sectionLinks = Array.from(document.querySelectorAll('.main-nav a[href^="#"]'));
  if (sectionLinks.length && "IntersectionObserver" in window) {
    const observer = new IntersectionObserver(entries => {
      for (const entry of entries) {
        const link = sectionLinks.find(item => item.hash === "#" + entry.target.id);
        if (entry.isIntersecting) link.setAttribute("aria-current", "location");
        else link.removeAttribute("aria-current");
      }
    }, { rootMargin: "-20% 0px -60%" });
    sectionLinks.forEach(link => observer.observe(document.getElementById(link.hash.slice(1))));
  }

  const motion = document.querySelector("[data-motion]");
  if (motion) {
    const reduced = window.matchMedia("(prefers-reduced-motion: reduce)");
    let paused = false;
    function updateMotion() {
      motion.hidden = reduced.matches;
      const stopped = paused || reduced.matches;
      document.body.classList.toggle("still", stopped);
      motion.textContent = language === "ar"
        ? (stopped ? "تشغيل الحركات" : "إيقاف الحركات")
        : (stopped ? "Resume motion" : "Pause motion");
    }
    motion.addEventListener("click", () => {
      paused = !paused;
      updateMotion();
    });
    reduced.addEventListener("change", updateMotion);
    updateMotion();
  }

  const tabs = Array.from(document.querySelectorAll("[data-preview-tab]"));
  function selectTab(selectedTab, focus = false) {
    tabs.forEach((tab) => {
      const selected = tab === selectedTab;
      tab.setAttribute("aria-selected", String(selected));
      tab.tabIndex = selected ? 0 : -1;
      const panel = document.getElementById(tab.getAttribute("aria-controls"));
      if (panel) panel.hidden = !selected;
    });
    if (focus) selectedTab.focus();
  }
  tabs.forEach((tab, index) => {
    tab.addEventListener("click", () => selectTab(tab));
    tab.addEventListener("keydown", (event) => {
      let next;
      if (event.key === "Home") next = 0;
      else if (event.key === "End") next = tabs.length - 1;
      else if (event.key === "ArrowRight") next = (index + (language === "ar" ? -1 : 1) + tabs.length) % tabs.length;
      else if (event.key === "ArrowLeft") next = (index + (language === "ar" ? 1 : -1) + tabs.length) % tabs.length;
      if (next !== undefined) {
        event.preventDefault();
        selectTab(tabs[next], true);
      }
    });
  });
  document.querySelectorAll("[data-audience]").forEach((button) => {
    button.addEventListener("click", () => {
      audience = button.dataset.audience;
      updateAudience();
    });
  });

  const tour = document.querySelector("[data-tour-controls]");
  if (tour) {
    const choices = Array.from(tour.querySelectorAll("button"));
    function selectPair(selected) {
      for (const choice of choices) {
        choice.setAttribute("aria-pressed", String(choice === selected));
        document.getElementById(choice.getAttribute("aria-controls")).hidden = choice !== selected;
      }
    }
    choices.forEach(choice => choice.addEventListener("click", () => selectPair(choice)));
    selectPair(choices[0]);
    tour.hidden = false;
    const zoom = document.getElementById("zoom");
    if (zoom?.showModal) {
      document.querySelectorAll("[data-enlarge]").forEach(link => link.addEventListener("click", event => {
        if (event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        const image = link.querySelector("img").cloneNode();
        image.loading = "eager";
        document.getElementById("zoom-label").textContent = image.alt;
        zoom.querySelector("img")?.remove();
        zoom.append(image);
        zoom.showModal();
      }));
      zoom.addEventListener("click", event => {
        if (event.target === zoom) zoom.close();
      });
    }
  }

  function showToast(message) {
    const toast = document.querySelector("[data-toast]");
    if (!toast) return;
    window.clearTimeout(toastTimeout);
    toast.textContent = message;
    toast.hidden = false;
    toastTimeout = window.setTimeout(() => { toast.hidden = true; }, 6000);
  }
  document.querySelectorAll("[data-copy]").forEach((button) => {
    button.addEventListener("click", async () => {
      const code = document.getElementById(button.dataset.copy);
      if (!code) return;
      try {
        if (!navigator.clipboard?.writeText) throw new Error("Clipboard unavailable");
        await navigator.clipboard.writeText(code.textContent);
        showToast(copyFor("copied"));
      } catch {
        const range = document.createRange();
        range.selectNodeContents(code);
        const selection = window.getSelection();
        selection?.removeAllRanges();
        selection?.addRange(range);
        showToast(copyFor("copyFailed"));
      }
    });
  });

  // Search the rendered guide so results always match this translation.
  const search = document.querySelector('.docs-nav [role="search"]');
  if (search) {
    const input = search.querySelector("input");
    const results = search.querySelector("ul");
    const status = search.querySelector('[role="status"]');
    const normalize = text => text.toLowerCase().normalize("NFKD")
      .replace(/[\p{M}ـ]/gu, "").replace(/ى/g, "ي");
    const sections = Array.from(document.querySelectorAll(".doc-section"), section => ({
      id: section.id,
      title: section.querySelector("h2").textContent,
      text: normalize(Array.from(section.children, child => child.textContent).join(" "))
    }));
    function findTopics() {
      const query = normalize(input.value.trim());
      const terms = query.split(/\s+/);
      const matches = query ? sections.filter(s => terms.every(term => s.text.includes(term))) : [];
      results.replaceChildren(...matches.map(section => {
        const item = document.createElement("li");
        const link = document.createElement("a");
        link.href = "#" + section.id;
        link.textContent = section.title;
        item.append(link);
        return item;
      }));
      status.textContent = query ? (language === "ar" ? "عدد النتائج " : "Matching sections ") + matches.length : "";
    }
    input.addEventListener("input", findTopics);
    input.addEventListener("keydown", event => {
      if (event.key === "Escape") {
        input.value = "";
        findTopics();
      } else if (event.key === "Enter" && results.firstElementChild) {
        event.preventDefault();
        results.querySelector("a").click();
      }
    });
    results.addEventListener("click", event => {
      const link = event.target.closest("a");
      if (!link) return;
      const target = document.getElementById(link.hash.slice(1));
      target.tabIndex = -1;
      target.focus({ preventScroll: true });
    });
    search.hidden = false;
    findTopics();
  }
  updateAudience();
})();

// All roles and official links are available in the source even without JavaScript.
;(() => {
  const section = document.getElementById("technology");
  if (!section) return;
  section.querySelector(".tech-hint").hidden = false;
  const rtl = document.documentElement.dir === "rtl";

  for (const group of section.querySelectorAll(".tech-group")) {
    const list = group.querySelector(".tech-list");
    const entries = Array.from(list.querySelectorAll(".tech-item"));
    const info = document.createElement("div");
    info.className = "tech-info";
    info.id = group.getAttribute("aria-labelledby") + "-details";
    info.setAttribute("aria-live", "polite");
    info.setAttribute("aria-atomic", "true");

    function select(index) {
      buttons.forEach((button, i) => button.setAttribute("aria-pressed", String(index === i)));
      const entry = entries[index];
      info.replaceChildren(entry.querySelector("p").cloneNode(true), entry.querySelector("a").cloneNode(true));
    }

    const buttons = entries.map((entry, index) => {
      const button = document.createElement("button");
      button.type = "button";
      button.className = "tech-mark";
      button.setAttribute("aria-controls", info.id);
      button.append(entry.querySelector(".tech-name"));
      button.addEventListener("click", () => select(index));
      button.addEventListener("keydown", event => {
        let next;
        if (event.key === "Home") next = 0;
        if (event.key === "End") next = entries.length - 1;
        if (event.key === "ArrowRight") next = index + (rtl ? -1 : 1);
        if (event.key === "ArrowLeft") next = index + (rtl ? 1 : -1);
        if (next === undefined) return;
        event.preventDefault();
        const target = (next + entries.length) % entries.length;
        buttons[target].focus();
        select(target);
      });
      return button;
    });
    select(0);
    list.classList.add("tech-choices");
    list.replaceChildren(...buttons);
    list.after(info);
  }
})();
