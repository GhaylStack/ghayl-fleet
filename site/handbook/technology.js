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
