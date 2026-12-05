/* Ghayl Fleet's private preview uses local assets and no third-party services. */
(() => {
  "use strict";

  const english = {
    skip: "Skip to content",
    navLabel: "Main navigation",
    navProduct: "Product",
    navWorkflow: "How it works",
    navDocs: "Getting started",
    themeLight: "Switch to light theme",
    themeDark: "Switch to dark theme",
    menuOpen: "Open navigation",
    menuClose: "Close navigation",
    privatePreview: "Private preview · Validation in progress",
    heroLineOne: "Every vehicle.",
    heroLineTwo: "Every task.",
    heroLineThree: "One clear view.",
    heroDescription: "Bring your vehicles, people, tasks, and maintenance into one workspace. Start with what you need today, and shape the workflow as your team grows.",
    exploreWorkspace: "Explore the workspace",
    readSetup: "Read the setup guide",
    principlesLabel: "Product principles",
    pointLanguages: "Arabic & English",
    pointControl: "Run in your environment",
    pointFlexible: "Your working rules",
    previewLabel: "Interactive tour",
    illustrationLabel: "Interface illustration · Sample data",
    sampleWorkspace: "Horizon team",
    sampleToday: "Your working day at a glance",
    sampleTitle: "Everything in place.",
    sampleData: "Example",
    previewTabsLabel: "Workspace tour",
    tabDispatch: "Tasks",
    tabCare: "Maintenance",
    tabCosts: "Follow-up",
    dispatchSummary: "The right task. An available vehicle.",
    planned: "Planned",
    sampleVan: "Service vehicle 08",
    sampleTripOne: "Site visit · Service team",
    sampleOrigin: "Office",
    sampleDestination: "Work site",
    sampleDriver: "Salem · Available driver",
    dispatchNote: "Technical readiness and availability belong together when assigning a vehicle.",
    careSummary: "Regular care. A clear record.",
    dueSoon: "Due soon",
    sampleService: "Scheduled maintenance",
    sampleServiceRule: "Date, distance, or engine hours",
    careStepOne: "Record the issue",
    careStepTwo: "Open a work order",
    careStepThree: "Review work and parts",
    careNote: "Each action belongs to its vehicle and the related work order.",
    followSummary: "Know what needs attention.",
    followAction: "Ready for follow-up",
    followOne: "Maintenance is approaching",
    followOneDetail: "Service vehicle 08",
    followTwo: "A task needs an assignment",
    followTwoDetail: "Site visit",
    followThree: "Stock movement recorded",
    followThreeDetail: "Linked to a work order",
    followNote: "Operational records inform the overview. This tour uses illustrative data.",
    sampleFooter: "From planning to follow-up",
    audienceEyebrow: "Built around the way you work",
    audienceTitle: "Start at your scale. Work your way.",
    audienceLabel: "Choose a working style",
    audienceOwner: "Individuals & small teams",
    audienceTeam: "Businesses & operations",
    audienceOrganization: "Organizations & branches",
    productEyebrow: "One operational workspace",
    productTitle: "Connected details.\nClearer decisions.",
    productDescription: "The modules being prepared for release organize daily work around each vehicle, with configurable permissions and working rules.",
    featureVehiclesTitle: "One record for every vehicle",
    featureVehiclesBody: "Identity, ownership, assignments, readings, and technical status. Understand how a vehicle is used and what has happened to it.",
    chipIdentity: "Identity",
    chipAssignments: "Assignments",
    chipHistory: "History",
    chipService: "Maintenance",
    featureTripsTitle: "Tasks and assignments",
    featureTripsBody: "Plan a trip, select a vehicle and driver, and follow its status. Conflicts and eligibility are checked before an assignment is accepted.",
    featureCareTitle: "Preventive care and warranties",
    featureCareBody: "Recurring rules create due work orders and advance after completion. Follow inspections and warranty coverage for vehicles and parts.",
    featureResourcesTitle: "Fuel, parts, and expenses",
    featureResourcesBody: "Record fill-ups, stock movements, and vehicle expenses. Connect parts to the maintenance that used them.",
    featureInsightTitle: "An understandable overview",
    featureInsightBody: "See recorded costs for each vehicle, cost per kilometre, activity, and upcoming dates. Open the records behind the totals.",
    featurePlatformTitle: "Rules that fit your team",
    featurePlatformBody: "Start with guided setup and mapped CSV imports. Configure approvals, roles, organizational structure, units, and currency on GhaylStack's foundation.",
    configurationLink: "Explore workspace configuration",
    workflowEyebrow: "A workflow with a clear outcome",
    workflowTitle: "From a simple request\nto a complete record.",
    workflowDescription: "The task, vehicle, driver, and changes stay connected. Each step has a clear status, and each team works within its access scope.",
    workflowLink: "Read the workflow guide",
    flowOneTitle: "Plan",
    flowOneBody: "Record the task, timing, and practical requirements.",
    flowTwoTitle: "Assign",
    flowTwoBody: "Review availability, eligibility, and the approval policy.",
    flowThreeTitle: "Run",
    flowThreeBody: "Record departure, return, and the required readings.",
    flowFourTitle: "Review",
    flowFourBody: "Complete the task and follow its history and notes.",
    foundationEyebrow: "Part of the Ghayl family",
    foundationTitle: "A shared foundation.\nA focused product.",
    foundationBody: "Fleet uses GhaylStack's identity, permissions, and organizational scopes. Vehicle and operational rules live in the Fleet application.",
    optionalIntegration: "Optional integration in preparation",
    aiTitle: "Information in context,\nwith Ghayl AI.",
    aiBody: "Planned direction: search guidance and summarize records with sources and access controls. These capabilities depend on a completed and validated integration.",
    statusLink: "See feature availability",
    launchEyebrow: "Start with clarity",
    launchTitle: "Your first step,\ndocumented.",
    launchBody: "Requirements, setup instructions, and release boundaries in one guide. The repository remains private while validation for a public release is completed.",
    launchAction: "Open the setup guide",
    footerLine: "Clarity for every journey. Care for every vehicle.",
    footerStatus: "Release status",
    footerPrivacy: "Privacy",
    fontLicense: "Font license",
    backHome: "Home",
    docsNavTitle: "The guide",
    docsNavigation: "Guide sections",
    docsQuickstart: "First run",
    docsConfiguration: "Workspace setup",
    docsWorkflows: "Workflows",
    docsData: "Data entry",
    docsStatus: "Feature availability",
    docsPrivacy: "Privacy and operations",
    docsVersion: "Private build under validation",
    docsEyebrow: "From source to workspace",
    docsTitle: "Ghayl Fleet guide",
    docsIntro: "Download the project and run it with Docker, then create a workspace and add your records. This guide describes the private application and the complete local installation path.",
    quickstartIntro: "Download the complete ZIP from the private repository and extract it. Run these commands from its top-level folder; Docker builds the application and its services.",
    reqDotnet: "SDK 11.0.100 or a version compatible with global.json",
    reqNode: "A Node.js version matching both clients' engines, with npm",
    reqDocker: "Docker Desktop with Linux containers, or Docker Engine with Compose",
    reqGit: "The complete private source ZIP and internet access for the first build",
    setupCommands: "From the repository root",
    copy: "Copy",
    copied: "Commands copied",
    copyFailed: "Copy is unavailable. Select the commands and copy them manually.",
    setupWindows: "On Windows, replace the first command with:",
    quickstartServices: "The installer generates independent passwords in deploy/docker/.env and preserves an existing file. Compose builds the containers, applies migrations, and prepares the administrator account. The first build can take several minutes.",
    firstRunTitle: "Your first successful run",
    firstRunBody: "Open Admin at localhost:8081. Use workspace root, email admin@root.com, and SEED_ADMIN_PASSWORD from your private .env file. Create a workspace, then open Dashboard at localhost:8082 with its identifier and administrator account and follow guided setup.",
    quickstartPorts: "Local addresses: Admin on 8081, Dashboard on 8082, and the API on 8080. Published ports bind to this computer by default.",
    configurationIntro: "Follow guided setup to choose your working style, currency, time zone, and policies. Individuals can use direct actions; teams and organizations configure roles, approvals, and access scopes.",
    configOwner: "Start with vehicles, maintenance, and fuel. Review approval settings to fit the person responsible for the vehicles.",
    configTeam: "Organize drivers, tasks, and schedules. Define who creates a task, assigns a vehicle, and completes the record.",
    configOrganization: "Use organizational structure, permission scopes, and delegations. Test what each user can see before adopting the setup.",
    regionalTitle: "Settings that affect every record",
    regionalOne: "Currency, distance and fuel units, and engine hours.",
    regionalTwo: "Approval policy, user roles, and organizational access scopes.",
    regionalThree: "How meter readings and maintenance dates are recorded.",
    regionalFour: "Ownership separately from temporary vehicle assignments.",
    tripWorkflowTitle: "Task lifecycle",
    tripWorkflowOne: "Create a task with its purpose, timing, destination, and requirements.",
    tripWorkflowTwo: "Apply the approval policy configured for the workspace.",
    tripWorkflowThree: "Assign a vehicle and driver after checking status, conflicts, and eligibility.",
    tripWorkflowFour: "Record the start, completion, and required readings.",
    tripWorkflowFive: "Review history, notes, and cancellation reasons when applicable.",
    careWorkflowTitle: "Maintenance and inspection lifecycle",
    careWorkflowBody: "Link inspection defects to work orders and record repairs, parts, and costs. Preventive rules create an order when a date, distance, or engine-hours threshold is due; completion advances the cycle from actual readings. Review vehicle and component warranties and technical readiness before use.",
    availabilityTitle: "Readiness and availability",
    availabilityBody: "A roadworthy vehicle may already be booked. An unbooked vehicle may be restricted because of a fault. Check both when assigning a vehicle, and do not rely on color alone.",
    dataIntro: "Start with a small sample. Map CSV columns to vehicle fields, then review the preview and errors before importing. Save the column mapping in this browser for your account and workspace to reuse it with another file.",
    dataOne: "Use a clear identifier for every vehicle. Review its code and registration before accepting the data.",
    dataTwo: "Check units, readings, and dates. A documented correction is better than a duplicate record.",
    dataThree: "Correct rejected rows and check duplicates before importing again.",
    dataFour: "A QR code is a shortcut to the vehicle record. Access still requires sign-in and the appropriate permissions.",
    dataElectric: "Electric vehicles can use vehicle records, tasks, and maintenance. The fuel log is for liquid fuel; charging sessions in kilowatt-hours are not currently supported.",
    statusIntro: "The repository is temporarily private. The release scope covers the modules below; final release acceptance depends on server, client, and workflow validation. This page does not certify that those checks have passed.",
    statusCapability: "Area",
    statusScope: "Scope",
    statusState: "Status",
    statusOperations: "Operations",
    statusOperationsScope: "Vehicles, drivers, tasks, assignments, and settings",
    validationPending: "Release validation in progress",
    statusMaintenance: "Maintenance",
    statusMaintenanceScope: "Inspections, work orders, recurring preventive rules, and vehicle/component warranties",
    statusResources: "Resources",
    statusResourcesScope: "Fuel, parts, inventory, expenses, and vehicle cost per recorded kilometre",
    statusAiScope: "Sourced search and summaries through a separate integration",
    integrationPending: "Integration in preparation",
    statusTelematics: "Automatic tracking and diagnostics",
    statusTelematicsScope: "Requires devices or a data provider and a validated integration",
    notConnected: "Not connected",
    statusMobile: "Native mobile app",
    statusMobileScope: "The inherited mobile foundation is experimental and needs separate validation",
    experimental: "Experimental",
    statusIllustration: "The homepage tour is an interface illustration with synthetic data. It does not connect to a database or show live operations.",
    sitePrivacyTitle: "This product website",
    sitePrivacyBody: "Fonts and assets are local. There are no visitor analytics, submission forms, or calls to AI providers. The browser stores only language and theme preferences when local storage is available.",
    applicationPrivacyTitle: "The operational application",
    applicationPrivacyBody: "Fleet uses a server, database, and file storage in its deployment environment. The operator must configure access, backups, and record retention. Core operations do not require the optional AI integration.",
    releaseGateTitle: "Before making the release public",
    releaseGateOne: "Confirm server and both clients build, and validate permissions, isolation, and assignment conflicts.",
    releaseGateTwo: "Exercise task, maintenance, stock, and export workflows against a real server.",
    releaseGateThree: "Verify production configuration, backup restoration, and secret handling.",
    releaseGateFour: "Match website claims and advertised features to the tested release."
  };

  const arabic = {
    themeDark: "التبديل إلى السمة الداكنة",
    menuClose: "إغلاق القائمة",
    copied: "نُسخت الأوامر",
    copyFailed: "النسخ غير متاح. حدّد الأوامر وانسخها يدويًا."
  };
  document.querySelectorAll("[data-i18n]").forEach((element) => {
    arabic[element.dataset.i18n] = Array.from(element.childNodes, (node) =>
      node.nodeName === "BR" ? "\n" : node.textContent
    ).join("");
  });
  document.querySelectorAll("[data-i18n-aria]").forEach((element) => {
    arabic[element.dataset.i18nAria] = element.getAttribute("aria-label");
  });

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

  const metadata = {
    ar: {
      home: { title: "غيل Fleet — كل مركبة. كل مهمة. رؤية واحدة.", description: "غيل Fleet: مساحة واحدة لتنظيم المركبات والمهام والصيانة والوقود، بهوية عربية وإنجليزية وقواعد تشغيل تناسب فريقك. معاينة خاصة قيد التحقق." },
      docs: { title: "دليل التشغيل — غيل Fleet", description: "دليل تشغيل غيل Fleet: المتطلبات، الإعداد، أساليب العمل، وحالة النسخة الخاصة." }
    },
    en: {
      home: { title: "Ghayl Fleet — Every vehicle. Every task. One clear view.", description: "Organize vehicles, tasks, maintenance, and fuel in one Arabic and English workspace. Configurable workflows, built on GhaylStack. Private preview under validation." },
      docs: { title: "Getting started — Ghayl Fleet", description: "Ghayl Fleet setup guide: requirements, configuration, workflows, and private release availability." }
    }
  };

  function readPreference(key) {
    try { return localStorage.getItem(key); } catch { return null; }
  }
  function savePreference(key, value) {
    try { localStorage.setItem(key, value); } catch { /* Preferences are optional. */ }
  }

  const queryLanguage = new URLSearchParams(window.location.search).get("lang");
  const savedLanguage = readPreference("ghayl-fleet-site-language");
  let language = ["ar", "en"].includes(queryLanguage) ? queryLanguage :
    ["ar", "en"].includes(savedLanguage) ? savedLanguage : "ar";
  let theme = readPreference("ghayl-fleet-site-theme") === "light" ? "light" : "dark";
  let audience = "owner";
  let toastTimeout;
  const languageButton = document.querySelector("[data-language-toggle]");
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

  function updateLanguage(updateUrl = false) {
    document.documentElement.lang = language;
    document.documentElement.dir = language === "ar" ? "rtl" : "ltr";
    document.querySelectorAll("[data-i18n]").forEach((element) => {
      element.textContent = copyFor(element.dataset.i18n);
    });
    document.querySelectorAll("[data-i18n-aria]").forEach((element) => {
      element.setAttribute("aria-label", copyFor(element.dataset.i18nAria));
    });
    if (languageButton) {
      languageButton.textContent = language === "ar" ? "EN" : "عربي";
      languageButton.lang = language === "ar" ? "en" : "ar";
      languageButton.setAttribute("aria-label", language === "ar" ? "Switch to English" : "التبديل إلى العربية");
    }
    document.querySelectorAll("[data-local-link]").forEach((link) => {
      link.dataset.originalHref ??= link.getAttribute("href");
      const original = link.dataset.originalHref;
      const [path, hash] = original.split("#");
      const base = path.split("?")[0];
      link.setAttribute("href", `${base}?lang=${language}${hash ? `#${hash}` : ""}`);
    });
    const pageMetadata = metadata[language][document.body.dataset.page || "home"];
    document.title = pageMetadata.title;
    document.querySelector('meta[name="description"]')?.setAttribute("content", pageMetadata.description);
    const driverInitial = document.querySelector(".person-icon");
    if (driverInitial) driverInitial.textContent = language === "ar" ? "س" : "S";
    updateAudience();
    applyTheme();
    setMenu(navigation?.dataset.open === "true");
    if (updateUrl) {
      const url = new URL(window.location.href);
      url.searchParams.set("lang", language);
      try { window.history.replaceState(null, "", url); } catch { /* A local file may not permit history edits. */ }
    }
  }

  function setMenu(open) {
    if (!navigation || !menuButton) return;
    navigation.dataset.open = String(open);
    menuButton.setAttribute("aria-expanded", String(open));
    menuButton.setAttribute("aria-label", copyFor(open ? "menuClose" : "menuOpen"));
  }

  languageButton?.addEventListener("click", () => {
    language = language === "ar" ? "en" : "ar";
    savePreference("ghayl-fleet-site-language", language);
    updateLanguage(true);
  });
  themeButton?.addEventListener("click", () => {
    theme = theme === "dark" ? "light" : "dark";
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

  updateLanguage();
})();
