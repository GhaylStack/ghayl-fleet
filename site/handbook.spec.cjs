// Offline regression suite for build_public.py output. Never contact the published site.
const {test, expect} = require(require.resolve("playwright/test", {paths: [__dirname + "/../clients/dashboard"]}));
const fs = require("node:fs");
const path = require("node:path");
const root = path.resolve(process.env.FLEET_SITE_OUTPUT);
const prefix = "/ghayl-fleet/";
const fixture = "https://fleet.invalid" + prefix;
test.use({ reducedMotion: "reduce", serviceWorkers: "block" });
test.beforeEach(async ({page}) => {
  await page.route("**/*", route => {
    const url = new URL(route.request().url());
    if (!url.href.startsWith(fixture)) return route.abort();
    const name = url.pathname.slice(prefix.length) + (url.pathname.endsWith("/") ? "index.html" : "");
    const file = path.resolve(root, name);
    if (!file.startsWith(root + path.sep) || !fs.existsSync(file)) return route.fulfill({status:404});
    return route.fulfill({path:file});
  });
});

for (const lang of ["ar","en"]) {
  const home = fixture + (lang === "ar" ? "index.html" : "index.en.html");
  const docs = fixture + "docs/" + lang + "/";
  const other = lang === "ar" ? "en" : "ar";
  test(lang + " fleet selection follows trip distance and resets both examples", async ({page}, info) => {
    await page.setViewportSize({width:lang === "ar" ? 320 : 1280, height:1500});
    await page.goto(home);
    const yard = page.locator("#fleet-example");
    const vehicles = yard.getByRole("checkbox");
    const rate = yard.locator("[data-yard-rate]");
    const note = yard.locator("[data-yard-note]");
    await expect(vehicles).toHaveCount(3);
    await expect(rate).toHaveText("OMR 0.167");
    await expect(note).toContainText("30%");
    await expect(yard.locator("[data-yard-math]")).toHaveText(/12.500.*75/);
    await expect(note).toHaveCSS("color", "rgb(228, 243, 250)");
    await yard.screenshot({path:info.outputPath("yard.png")});
    await vehicles.nth(2).press("Space");
    await expect(rate).toHaveText("OMR 0.117");
    await vehicles.nth(1).uncheck();
    await expect(rate).toHaveText("OMR 0.250");
    await page.getByRole("slider").press("Home");
    await expect(rate).toHaveText("—");
    await expect(note).toContainText(lang === "ar" ? "دون مسافة" : "unavailable");
    await vehicles.first().uncheck();
    await expect(note).toContainText(lang === "ar" ? "اختر مركبة" : "Select a vehicle");
    await yard.locator("[data-yard-reset]").click();
    await expect(rate).toHaveText("OMR 0.167");
    await expect(page.locator("[data-distance]")).toHaveText("25");
    await expect(yard.locator("input:checked")).toHaveCount(3);
  });
  test(lang + " sample cost follows the odometer and handles zero distance", async ({page}) => {
    await page.setViewportSize({width:lang === "ar" ? 320 : 1350, height:900});
    await page.goto(home);
    const slider = page.getByRole("slider");
    const rate = page.locator("[data-rate]");
    const distance = page.locator("[data-distance]");
    const marker = page.locator("[data-marker]");
    await expect(rate).toHaveText("OMR 0.250");
    await expect(distance).toHaveText("25");
    const initial = await marker.getAttribute("transform");
    await slider.press("Home");
    await expect(distance).toHaveText("0");
    await expect(rate).toHaveText("—");
    await expect(marker).not.toHaveAttribute("transform", initial);
    await expect(page.locator("[data-trip-note]")).toContainText(lang === "ar" ? "دون مسافة" : "unavailable");
    await slider.press("End");
    await expect(distance).toHaveText("100");
    await expect(rate).toHaveText("OMR 0.063");
    await slider.press("ArrowLeft");
    await expect(distance).toHaveText("99");
    await expect(slider).toHaveAttribute("aria-valuetext", /1,099/);
  });
  test(lang + " follows a drag on the road and updates the fleet rate", async ({page}) => {
    await page.setViewportSize({width:lang === "ar" ? 360 : 1280, height:900});
    await page.goto(home);
    await expect(page.locator(".hero .button-primary")).toHaveAttribute("href", "https://ghaylstack.github.io/fleet-demo/?lang=" + lang);
    await expect(page.locator(".hero .button-quiet")).toHaveAttribute("href", "docs/" + lang + "/quickstart/");
    const road = page.locator(".trip-map");
    await road.scrollIntoViewIfNeeded();
    const box = await road.boundingBox();
    const y = box.y + box.height / 2;
    const van = page.locator("[data-heading]");
    const first = await van.getAttribute("transform");
    await page.mouse.move(box.x + 5, y);
    await page.mouse.down();
    await page.mouse.move(box.x + box.width - 1, y, {steps:12});
    await expect(page.getByRole("slider")).toHaveValue("1100");
    await expect(van).not.toHaveAttribute("transform", first);
    await expect(page.locator("[data-yard-rate]")).toHaveText("OMR 0.083");
    await page.mouse.move(box.x + 2, y, {steps:8});
    await page.mouse.up();
    await expect(page.locator(".steering")).toHaveCount(0);
    await expect(page.locator("[data-yard-rate]")).toHaveText("OMR 0.250");
    await expect(page.locator("[data-rate]")).toHaveText("—");
    await page.locator("[data-yard-reset]").click();
    await expect(van).toHaveAttribute("transform", first);
    await expect(page.locator("[data-yard-rate]")).toHaveText("OMR 0.167");
    await expect(page.locator("[data-trail]")).toHaveCSS("animation-name", "none");
    await page.emulateMedia({reducedMotion: "no-preference"});
    await road.scrollIntoViewIfNeeded();
    await expect(page.locator("[data-trail]")).toHaveCSS("animation-name", "road-glint");
    await page.locator("[data-motion]").click();
    await expect(page.locator("[data-trail]")).toHaveCSS("animation-name", "none");
  });
  for (const width of [320, 360, 390, 768, 990, 1440]) {
    test(lang + " layout at " + width, async ({page}, info) => {
      const errors = [];
      page.on("pageerror", e => errors.push(e.message));
      page.on("response", r => { if (r.status() >= 400) errors.push(r.url()); });
      await page.setViewportSize({width, height:900});
      await page.emulateMedia({reducedMotion:"reduce", colorScheme:width === 390 || width === 990 ? "light" : "dark"});
      const index = JSON.parse(fs.readFileSync(path.join(root, "docs/search-" + lang + ".json")));
      const topics = [768, 990].includes(width) ? ["quickstart","reports"] : index.map(x=>x.url.split("/").at(-2));
      for (const slug of ["home","directory",...topics]) {
        await page.goto(slug === "home" ? home : slug === "directory" ? docs : docs + slug + "/");
        await page.evaluate(() => document.fonts.ready);
        await expect(page.locator("h1")).toBeVisible();
        if (slug === "home") {
          await expect(page.locator(".main-nav a")).toHaveCount(7);
          await expect(page.locator(".hero .status-dot")).toBeVisible();
          await expect(page.locator(".hero .button")).toHaveCount(2);
          await expect(page.locator(".hero .source-link")).toHaveAttribute("href", /\/releases\/download\/v1\.1\.0\/ghayl-fleet-v1\.1\.0\.zip$/);
          await expect(page.locator(".tech-strip img")).toHaveCount(8);
          await expect(page.locator(".verify-zip")).toHaveAttribute("href", "docs/" + lang + "/releases/");
          const actions = await page.locator(".hero .button-row").boundingBox();
          const resources = await page.locator(".hero .fleet-links").boundingBox();
          expect(resources.y).toBeGreaterThanOrEqual(actions.y + actions.height);
          if (width < 620) expect(resources.y).toBeLessThan((await page.locator(".trip-cost").boundingBox()).y);
        }
        const overflow = await page.evaluate(() => document.documentElement.scrollWidth - innerWidth);
        expect.soft(overflow,slug).toBeLessThanOrEqual(1);
        if (["home","directory","reports","quickstart"].includes(slug) && [360,390,1440].includes(width))
          await page.screenshot({path:info.outputPath(slug + ".png")});
      }
      expect(errors).toEqual([]);
    });
  }
  test(lang + " search, language, navigation and theme", async ({page}) => {
    await page.setViewportSize({width:360,height:800});
    await page.emulateMedia({reducedMotion:"reduce", colorScheme:"dark"});
    await page.goto(home);
    await page.locator("[data-theme-toggle]").click();
    await page.keyboard.press("Control+k");
    await expect(page.locator("#search-input")).toBeFocused();
    await page.locator("#search-input").fill(lang === "ar" ? "بِطَاقَات الوَقُود" : "fuel cards");
    await expect(page.locator(".search-result").first()).toHaveAttribute("href",prefix+"docs/"+lang+"/fuel-cards/");
    await page.keyboard.press("Enter");
    await expect(page).toHaveURL(docs+"fuel-cards/");
    await expect(page.locator("html")).toHaveAttribute("data-theme","light");
    await page.locator("#docs-menu-toggle").click();
    await expect(page.locator(".docs-sidebar")).toBeVisible();
    await page.keyboard.press("Escape");
    await expect(page.locator("#docs-menu-toggle")).toBeFocused();
    await page.goto(docs+"fuel-cards/#part-2");
    await page.locator(".language-switch").click();
    await expect(page).toHaveURL(fixture+"docs/"+other+"/fuel-cards/#part-2");
    await page.keyboard.press("Control+k");
    await page.locator("#search-input").fill("xyzzymissing");
    await expect(page.locator(".search-result")).toHaveCount(0);
    await page.keyboard.press("Escape");
    await expect(page.locator("dialog")).not.toBeVisible();
  });
  test(lang + " startup commands, gallery, technology and motion", async ({page}, info) => {
    const errors = [];
    page.on("pageerror", e => errors.push(e.message));
    await page.setViewportSize({width:lang === "ar" ? 390 : 1440, height:850});
    await page.emulateMedia({reducedMotion:"reduce", colorScheme:"light"});
    await page.goto(home);
    await expect(page.locator("[data-motion]")).toBeHidden();
    await expect(page.locator("#cmd-win")).toContainText("run-local.cmd");
    await page.locator('[aria-controls="start-linux"]').click();
    await expect(page.locator("#cmd-linux")).toBeVisible();
    await expect(page.locator("#cmd-linux")).toContainText("sh setup.sh --non-interactive");
    await expect(page.locator("#cmd-win")).toBeHidden();
    await page.locator("#start").scrollIntoViewIfNeeded();
    await page.screenshot({path:info.outputPath("start.png")});
    await page.locator("[data-tour-controls] button").last().click();
    await page.locator("#tour [data-enlarge]:visible").first().click();
    await expect(page.locator("#zoom img")).toBeVisible();
    await page.keyboard.press("Escape");
    await page.locator('.main-nav a[href="#technology"]').click();
    const group = page.locator(".tech-group").first();
    const marks = group.locator("button.tech-mark");
    await expect(page.locator("button.tech-mark")).toHaveCount(8);
    await marks.first().press(lang === "ar" ? "ArrowLeft" : "ArrowRight");
    await expect(marks.nth(1)).toHaveAttribute("aria-pressed","true");
    await expect(group.locator(".tech-info a")).toHaveAttribute("href","https://www.postgresql.org/docs/");
    await page.screenshot({path:info.outputPath("tech.png")});
    await page.emulateMedia({reducedMotion:"no-preference"});
    await page.locator("[data-motion]").click();
    await expect(page.locator("body")).toHaveClass(/still/);
    await page.emulateMedia({reducedMotion:"reduce"});
    await page.goto(docs + "?q=Fleet");
    await expect(page.locator("#search-input")).toHaveValue("Fleet");
    await page.keyboard.press("Escape");
    await expect(page).toHaveURL(docs);
    await page.goto(fixture + (lang === "ar" ? "docs.html" : "docs.en.html"));
    await expect(page.locator(".docs-intro a").first()).toHaveAttribute("href","docs/"+lang+"/");
    expect(errors).toEqual([]);
  });
  test.describe("static " + lang, () => {
  test.use({javaScriptEnabled:false});
  test(lang + " trip example is readable without JavaScript", async ({page}) => {
    await page.goto(home);
    await expect(page.locator(".trip-adjust")).toBeHidden();
    await expect(page.locator("[data-yard-rate]")).toHaveText("OMR 0.167");
    await expect(page.locator("[data-yard-reset]")).toBeHidden();
    await expect(page.locator("[data-trip-note]")).toContainText("1,025");
    await expect(page.locator("[data-rate]")).toHaveText("OMR 0.250");
  });
  test(lang + " guide works without JavaScript", async ({page}) => {
    await page.setViewportSize({width:390,height:820});
    await page.goto(docs+"quickstart/");
    await expect(page.locator("pre").first()).toBeVisible();
    await expect(page.locator(".paging a").first()).toBeVisible();
  });
  });
}
