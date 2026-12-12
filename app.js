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
  const prefersLight = window.matchMedia("(prefers-color-scheme: light)");
  let explicitTheme = readPreference("ghayl-fleet-site-theme");
  let theme = explicitTheme === "light" || explicitTheme === "dark"
    ? explicitTheme : (prefersLight.matches ? "light" : "dark");
  prefersLight.addEventListener?.("change", () => {
    if (explicitTheme) return;
    theme = prefersLight.matches ? "light" : "dark";
    applyTheme();
  });
  let audience = "owner";
  let toastTimeout;
  const themeButton = document.querySelector("[data-theme-toggle]");
  const menuButton = document.querySelector("[data-menu-toggle]");
  const navigation = document.querySelector(".main-nav");
  const copyFor = (key) => (language === "ar" ? arabic : english)[key] || key;

  function applyTheme() {
    document.documentElement.dataset.theme = theme;
    themeButton?.setAttribute("aria-label", copyFor(theme === "dark" ? "themeLight" : "themeDark"));
    themeButton?.setAttribute("aria-pressed", String(theme === "light"));
    document.querySelector('meta[name="theme-color"]')?.setAttribute("content", theme === "dark" ? "#071827" : "#f5f9fb");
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

  themeButton?.addEventListener("click", () => {
    theme = theme === "dark" ? "light" : "dark";
    explicitTheme = theme;
    savePreference("ghayl-fleet-site-theme", theme);
    applyTheme();
  });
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
  applyTheme();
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
